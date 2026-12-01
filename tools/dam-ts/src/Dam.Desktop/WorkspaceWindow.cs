using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Plmh.Core;

namespace Dam.Desktop;

internal sealed class WorkspaceWindow : Window
{
    private static readonly string CardTemplatePath = Path.Combine(AppContext.BaseDirectory, "Templates", "Plmh", "T000.jsonc");
    private static readonly string[] CreatureSizes = ["Tiny", "Small", "Medium", "Large", "Huge", "Gargantuan"];
    private static readonly string[] CreatureTypes =
    [
        "Aberration", "Beast", "Celestial", "Construct", "Dragon", "Elemental", "Fey",
        "Fiend", "Giant", "Humanoid", "Monstrosity", "Ooze", "Plant", "Undead"
    ];

    private readonly TextBlock workspace = Label("Choose a dnd-ts workspace", 13);
    private readonly TextBlock status = Label("", 13);
    private readonly ComboBox category = new() { ItemsSource = new[] { "Maps", "Creatures" }, SelectedIndex = 0 };
    private readonly TextBox search = new() { PlaceholderText = "Search library" };
    private readonly ListBox assets = new();
    private readonly Image preview = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock assetName = Label("", 24);
    private readonly TextBlock assetDetails = Label("", 14);
    private readonly ContentControl creatureFields = new();
    private readonly ListBox encounters = new();
    private readonly ComboBox adventures = new() { MinWidth = 280, PlaceholderText = "Select an adventure" };
    private readonly StackPanel encounterDetails = new() { Spacing = 10 };
    private readonly List<LibraryEntry> maps = [];
    private readonly List<LibraryEntry> creatures = [];
    private AdventureDocument? adventure;

    public WorkspaceWindow()
    {
        Title = "Desktop Adventure Manager";
        Width = 1120;
        Height = 740;
        MinWidth = 780;
        MinHeight = 520;
        // Avalonia can clear the item while recycling a list container.
        assets.ItemTemplate = new FuncDataTemplate<LibraryEntry>((entry, _) => entry is null ? null :
            new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                Children =
                {
                    new Image { Width = 58, Height = 42, Source = ReadBitmap(entry.ImagePath, thumbnail: true) },
                    new TextBlock { Text = entry.Name, VerticalAlignment = VerticalAlignment.Center }
                }
            });
        assets.SelectionChanged += (_, _) => ShowAsset();
        category.SelectionChanged += (_, _) => FilterAssets();
        search.TextChanged += (_, _) => FilterAssets();
        adventures.SelectionChanged += (_, _) => OpenAdventure();
        encounters.SelectionChanged += (_, _) => Run(ShowEncounter);

        var libraryPane = Columns(
            Rows("Auto,*", Horizontal(category, search), assets),
            Rows("Auto,*,Auto", Vertical(assetName, creatureFields), preview, assetDetails));
        var adventurePane = Rows("Auto,*",
            Horizontal(adventures, Action("Open adventure…", OpenAdventurePicker)),
            Columns(encounters, new ScrollViewer { Content = encounterDetails }));
        var tabs = new TabControl
        {
            SelectedIndex = 0,
            ItemsSource = new[]
            {
                new TabItem { Header = "Library", Content = libraryPane },
                new TabItem { Header = "Adventures", Content = adventurePane }
            }
        };

        Content = Rows("Auto,*,Auto",
            Horizontal(Label("Desktop Adventure Manager", 23), Action("Open workspace…", OpenWorkspace), workspace),
            tabs, status);
        Closed += (_, _) => (preview.Source as Bitmap)?.Dispose();

        var directory = Directory.GetCurrentDirectory();
        if (Directory.Exists(Path.Combine(directory, "library")) &&
            Directory.Exists(Path.Combine(directory, "adventures")))
            Run(() => LoadWorkspace(directory));
        else
            ShowEncounter();
    }

    private async Task OpenWorkspace()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Open dnd-ts workspace"
        });
        if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
            LoadWorkspace(path);
    }

    private void LoadWorkspace(string path)
    {
        var library = Path.Combine(path, "library");
        var adventureFolder = Path.Combine(path, "adventures");
        if (!Directory.Exists(library) || !Directory.Exists(adventureFolder))
            throw new InvalidDataException("Choose a workspace containing library/ and adventures/.");

        var skipped = new List<string>();
        var loadedMaps = ReadEntries(Path.Combine(library, "locations"), true, skipped);
        var loadedCreatures = ReadEntries(Path.Combine(library, "creatures"), false, skipped);
        var files = Directory.GetFiles(adventureFolder, "*.adventure.json")
            .Order(StringComparer.OrdinalIgnoreCase).Select(file => new AdventureChoice(file)).ToArray();
        maps.Clear();
        maps.AddRange(loadedMaps);
        creatures.Clear();
        creatures.AddRange(loadedCreatures);
        workspace.Text = path;
        adventures.ItemsSource = files;
        adventures.SelectedIndex = files.Length > 0 ? 0 : -1;
        if (files.Length == 0)
            SetAdventure(null);
        FilterAssets();
        if (skipped.Count > 0)
            status.Text = $"Skipped {skipped.Count} unreadable library entries. {skipped[0]}";
    }

    private static LibraryEntry[] ReadEntries(string directory, bool map, List<string> skipped)
    {
        if (!Directory.Exists(directory))
            return [];
        var entries = new List<LibraryEntry>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.json"))
        {
            try { entries.Add(LibraryEntry.Read(path, map)); }
            catch (Exception error) when (IsFileError(error))
            {
                skipped.Add($"{Path.GetFileName(path)} — {error.Message}");
            }
        }
        return entries.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private void FilterAssets(LibraryEntry? selected = null)
    {
        var query = search.Text?.Trim() ?? "";
        var entries = category.SelectedIndex == 0 ? maps : creatures;
        assets.ItemsSource = entries.Where(entry => entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (selected is null)
            assets.SelectedIndex = assets.ItemCount > 0 ? 0 : -1;
        else
            assets.SelectedItem = selected;
        ShowAsset();
    }

    private void ShowAsset()
    {
        var entry = assets.SelectedItem as LibraryEntry;
        var isCreature = category.SelectedIndex == 1 && entry is not null;
        creatureFields.Content = null;
        creatureFields.IsVisible = isCreature;
        assetName.IsVisible = !isCreature;
        assetDetails.IsVisible = !isCreature;
        var previous = preview.Source as Bitmap;
        preview.Source = null;
        previous?.Dispose();
        preview.IsVisible = entry is not null;
        preview.MaxHeight = category.SelectedIndex == 1 ? double.PositiveInfinity : 330;
        assetName.Text = entry?.Name ?? "No matching assets";
        assetDetails.Text = entry?.Details ?? "";
        if (entry is null)
            return;
        try
        {
            if (isCreature)
            {
                var creature = new CreatureDocument(entry.MetadataPath);
                var metadata = creature.Metadata;
                creatureFields.Content = CreateCreatureFields(entry, creature, metadata);
                preview.Source = ReadCreatureCard(entry, metadata);
            }
            else
            {
                preview.Source = ReadBitmap(entry.ImagePath);
            }
            if (preview.Source is null)
                assetDetails.Text += " · Image unavailable";
        }
        catch (Exception error) when (IsFileError(error))
        {
            preview.Source = ReadBitmap(entry.ImagePath);
            status.Text = $"Preview unavailable. {error.Message}";
        }
    }

    private static Bitmap ReadCreatureCard(LibraryEntry entry, JsonObject json)
    {
        var portrait = PortraitFileName.FromMetadata(entry.ImagePath, "", "", (string?)json["name"] ?? entry.Name,
            (string?)json["size"] ?? "", (string?)json["type"] ?? "", (string?)json["height"]);
        using var image = new MemoryStream();
        PortraitPdfExporter.RenderLibraryCardPreview(ReadCardTemplate(), CardTemplatePath, portrait, image);
        image.Position = 0;
        return new Bitmap(image);
    }

    private static PortraitTemplate ReadCardTemplate()
    {
        using var file = File.OpenRead(CardTemplatePath);
        return PortraitTemplate.Read(file);
    }

    private Control CreateCreatureFields(LibraryEntry entry, CreatureDocument creature, JsonObject metadata)
    {
        var name = new TextBox { Text = (string?)metadata["name"] ?? entry.Name };
        var size = Choices(CreatureSizes, (string?)metadata["size"]);
        var type = Choices(CreatureTypes, (string?)metadata["type"]);
        var height = new TextBox { Text = (string?)metadata["height"], PlaceholderText = "Feet-inches, e.g. 5-2" };
        var save = new Button { Content = "Save creature", IsEnabled = false, VerticalAlignment = VerticalAlignment.Bottom };
        var original = ReadFields();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        var wheelDelta = 0d;
        save.Click += (_, _) => Run(() =>
        {
            var draft = ReadFields();
            var updated = creature.Save(draft.Name, draft.Size, draft.Type, draft.Height);
            creatures[creatures.IndexOf(entry)] = updated;
            creatures.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name));
            if (!updated.Name.Contains(search.Text?.Trim() ?? "", StringComparison.OrdinalIgnoreCase))
                search.Text = "";
            FilterAssets(updated);
            status.Text = $"Saved {updated.Name}.";
        });

        var fields = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 10,
            RowSpacing = 6
        };
        var nameField = Field("Name", name);
        Grid.SetColumnSpan(nameField, 2);
        fields.Children.Add(nameField);
        Add(Field("Size", size), 1, 0);
        Add(Field("Type", type), 1, 1);
        Add(Field("Height", height), 2, 0);
        Add(save, 2, 1);
        fields.Unloaded += (_, _) => timer.Stop();
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!ReferenceEquals(creatureFields.Content, fields))
                return;

            var draft = ReadFields();
            var json = creature.CreateDraft(draft.Name, draft.Size, draft.Type, draft.Height);
            try
            {
                var card = ReadCreatureCard(entry, json);
                var previous = preview.Source as Bitmap;
                preview.Source = card;
                previous?.Dispose();
            }
            catch (Exception error) when (IsFileError(error))
            {
                status.Text = $"Card preview unavailable. {error.Message}";
            }
        };
        name.TextChanged += (_, _) => UpdateDraft();
        size.SelectionChanged += (_, _) => UpdateDraft();
        type.SelectionChanged += (_, _) => UpdateDraft();
        height.TextChanged += (_, _) => UpdateDraft();
        height.AddHandler(InputElement.PointerWheelChangedEvent, (_, args) =>
        {
            if (args.Delta.Y == 0)
                return;
            args.Handled = true;
            wheelDelta += args.Delta.Y;
            var steps = (int)wheelDelta;
            if (steps == 0)
                return;
            wheelDelta -= steps;

            Run(() =>
            {
                var draft = ReadFields();
                long inches;
                if (draft.Height.Length == 0)
                {
                    var defaults = ReadCardTemplate().DefaultHeightFeet;
                    var feet = defaults.FirstOrDefault(pair =>
                        pair.Key.Equals(draft.Size, StringComparison.OrdinalIgnoreCase)).Value;
                    inches = (long)Math.Round((feet > 0 ? feet : defaults.GetValueOrDefault("medium", 6)) * 12);
                }
                else if (!CreatureDocument.TryReadHeight(draft.Height, out inches))
                {
                    return;
                }

                inches = Math.Clamp(inches + steps, 1, int.MaxValue * 12L + 11);
                height.Text = FormattableString.Invariant($"{inches / 12}-{inches % 12}");
            });
        }, RoutingStrategies.Tunnel);
        return fields;

        (string Name, string Size, string Type, string Height) ReadFields() =>
            (name.Text?.Trim() ?? "", Value(size, CreatureSizes),
                Value(type, CreatureTypes), height.Text?.Trim() ?? "");

        void UpdateDraft()
        {
            var draft = ReadFields();
            var changed = draft != original;
            var error = CreatureDocument.Validate(draft.Name, draft.Size, draft.Type, draft.Height);
            save.IsEnabled = changed && error is null;
            status.Text = changed ? error ?? "" : "";
            timer.Stop();
            if (error is null)
                timer.Start();
        }

        void Add(Control field, int row, int column)
        {
            Grid.SetRow(field, row);
            Grid.SetColumn(field, column);
            fields.Children.Add(field);
        }

        static StackPanel Field(string text, Control input) =>
            new() { Spacing = 4, Children = { Label(text, 13), input } };

        static ComboBox Choices(string[] options, string? current)
        {
            var selected = options.FirstOrDefault(option => option.Equals(current, StringComparison.OrdinalIgnoreCase));
            if (selected is null && !string.IsNullOrWhiteSpace(current))
            {
                selected = current;
                options = [.. options, current];
            }
            return new ComboBox { ItemsSource = options, SelectedItem = selected, HorizontalAlignment = HorizontalAlignment.Stretch };
        }

        static string Value(ComboBox choice, string[] standardOptions) =>
            choice.SelectedItem is string value
                ? standardOptions.Contains(value) ? value.ToLowerInvariant() : value
                : "";
    }

    private void OpenAdventure() => Run(() =>
    {
        SetAdventure(null);
        if (adventures.SelectedItem is AdventureChoice selection)
            SetAdventure(new AdventureDocument(selection.Path));
    });

    private async Task OpenAdventurePicker()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open adventure",
            FileTypeFilter = [new FilePickerFileType("Adventure JSON") { Patterns = ["*.adventure.json"] }]
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path)
            return;
        adventures.SelectedIndex = -1;
        SetAdventure(new AdventureDocument(path));
    }

    private void SetAdventure(AdventureDocument? document)
    {
        adventure = document;
        encounters.ItemsSource = document?.Encounters.Select(entry => new EncounterChoice(entry)).ToArray();
        encounters.SelectedIndex = encounters.ItemCount > 0 ? 0 : -1;
        ShowEncounter();
    }

    private void ShowEncounter()
    {
        encounterDetails.Children.Clear();
        if (adventure is null || encounters.SelectedItem is not EncounterChoice selection)
        {
            encounterDetails.Children.Add(Label(adventure is null ? "Open an adventure to view its encounters." : "No encounters.", 17));
            return;
        }
        var selectedAdventure = adventure;
        encounterDetails.Children.Add(Label(selectedAdventure.Title, 14));
        encounterDetails.Children.Add(Label(selection.ToString(), 24));
        encounterDetails.Children.Add(Horizontal(Label("Maps", 17),
            Action("Add map…", () => AddMap(selectedAdventure, selection.Entry))));
        ShowItems("maps", true);
        encounterDetails.Children.Add(Label("Creatures", 17));
        ShowItems("portraits", false);

        void ShowItems(string key, bool map)
        {
            foreach (var item in selection.Entry[key]?.AsArray() ?? [])
                encounterDetails.Children.Add(Label(selectedAdventure.Describe(AdventureDocument.RequireObject(item), map), 14));
        }
    }

    private async Task AddMap(AdventureDocument document, JsonObject encounter)
    {
        var dialog = new Window
        {
            Title = "Add map", Width = 700, Height = 500,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var list = new ListBox
        {
            ItemsSource = maps,
            ItemTemplate = new FuncDataTemplate<LibraryEntry>((entry, _) => entry is null ? null : Label(entry.Name, 14))
        };
        var filter = new TextBox { PlaceholderText = "Search library maps" };
        filter.TextChanged += (_, _) =>
        {
            var query = filter.Text?.Trim() ?? "";
            list.ItemsSource = maps.Where(entry => entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            list.SelectedIndex = list.ItemCount > 0 ? 0 : -1;
        };
        var image = new Image { Height = 270, Stretch = Stretch.Uniform };
        var details = Label("", 14);
        var assign = new Button { Content = "Add selected map", IsEnabled = false };
        list.SelectionChanged += (_, _) =>
        {
            var entry = list.SelectedItem as LibraryEntry;
            var previous = image.Source as Bitmap;
            image.Source = entry is null ? null : ReadBitmap(entry.ImagePath);
            previous?.Dispose();
            details.Text = entry?.Details;
            assign.IsEnabled = image.Source is not null;
        };
        assign.Click += (_, _) =>
        {
            if (list.SelectedItem is LibraryEntry entry)
                dialog.Close(new MapChoice(entry.ImagePath, entry.MetadataPath, null));
        };
        var choose = new Button { Content = "Choose image…" };
        choose.Click += async (_, _) =>
        {
            try
            {
                var files = await dialog.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Choose a map image",
                    FileTypeFilter = [new FilePickerFileType("Map images") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp"] }]
                });
                if (files.FirstOrDefault()?.TryGetLocalPath() is not { } file)
                    return;
                using var selected = ReadBitmap(file, thumbnail: true);
                if (selected is null)
                {
                    details.Text = "Choose a readable map image.";
                    return;
                }
                if (await EnterWidth(dialog, file) is { } width)
                    dialog.Close(new MapChoice(file, null, width));
            }
            catch (Exception error) when (IsFileError(error)) { details.Text = error.Message; }
        };
        dialog.Content = Rows("*,Auto",
            Columns(Rows("Auto,*", filter, list), Vertical(image, details)), Horizontal(choose, assign));
        dialog.Closed += (_, _) => (image.Source as Bitmap)?.Dispose();
        list.SelectedIndex = maps.Count > 0 ? 0 : -1;
        if (await dialog.ShowDialog<MapChoice?>(this) is not { } choice)
            return;
        document.AddMapAndSave(encounter, choice.Image, choice.Location, choice.Width);
        ShowEncounter();
        status.Text = $"Saved {document.Title}.";
    }

    private static Task<double?> EnterWidth(Window owner, string file)
    {
        var dialog = new Window
        {
            Title = "Map width", Width = 400, Height = 205,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false
        };
        var width = new TextBox { PlaceholderText = "Full width in feet" };
        var message = Label("", 13);
        var add = new Button { Content = "Add map", IsDefault = true };
        add.Click += (_, _) =>
        {
            if (double.TryParse(width.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) &&
                double.IsFinite(value) && value > 0)
                dialog.Close(value);
            else
                message.Text = "Enter a positive width in feet.";
        };
        dialog.Content = new Border
        {
            Padding = new Thickness(16),
            Child = Vertical(Label(Path.GetFileName(file), 17), width, add, message)
        };
        return dialog.ShowDialog<double?>(owner);
    }

    private Button Action(string label, Func<Task> action)
    {
        var button = new Button { Content = label };
        button.Click += async (_, _) =>
        {
            status.Text = "";
            try { await action(); }
            catch (Exception error) when (IsFileError(error)) { status.Text = error.Message; }
        };
        return button;
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception error) when (IsFileError(error)) { status.Text = error.Message; }
    }

    private static bool IsFileError(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException
        or JsonException or ArgumentException or InvalidOperationException or NotSupportedException or FormatException;

    private static Bitmap? ReadBitmap(string path, bool thumbnail = false)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Bitmap.DecodeToWidth(stream, thumbnail ? 116 : 960);
        }
        catch (Exception error) when (IsFileError(error)) { return null; }
    }

    private static TextBlock Label(string text, double size) =>
        new() { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    private static StackPanel Horizontal(params Control[] controls)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        panel.Children.AddRange(controls);
        return panel;
    }

    private static StackPanel Vertical(params Control[] controls)
    {
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.AddRange(controls);
        return panel;
    }

    private static Grid Rows(string heights, params Control[] controls)
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions(heights), RowSpacing = 14, Margin = new Thickness(16) };
        for (var row = 0; row < controls.Length; row++)
        {
            Grid.SetRow(controls[row], row);
            grid.Children.Add(controls[row]);
        }
        return grid;
    }

    private static Grid Columns(Control left, Control right)
    {
        Grid.SetColumn(right, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("2*,3*"), ColumnSpacing = 20, Children = { left, right } };
    }

    private sealed record AdventureChoice(string Path)
    {
        public override string ToString() => System.IO.Path.GetFileName(Path).Replace(".adventure.json", "");
    }

    private sealed record EncounterChoice(JsonObject Entry)
    {
        public override string ToString() => AdventureDocument.EncounterLabel(Entry);
    }

    private sealed record MapChoice(string Image, string? Location, double? Width);
}
