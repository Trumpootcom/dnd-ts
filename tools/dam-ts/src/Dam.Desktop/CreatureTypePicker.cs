using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Dam.Desktop;

internal sealed class CreatureTypePicker : Button
{
    protected override Type StyleKeyOverride => typeof(Button);

    public string Value { get; private set; }
    public event EventHandler? ValueChanged;

    public static string DisplayName(string type)
    {
        var first = type.IndexOf('/');
        var last = type.LastIndexOf('/');
        if (first == last)
            return type;
        var parentStart = type.LastIndexOf('/', last - 1) + 1;
        var leaf = NodeLabel(type[(last + 1)..].Trim(), type[parentStart..last].Trim());
        return $"{type[..first].TrimEnd()} / {leaf}";
    }

    private static string NodeLabel(string name, string? parentName) =>
        string.Equals(parentName, "Dragonborn", StringComparison.OrdinalIgnoreCase) &&
        !name.EndsWith(" Dragonborn", StringComparison.OrdinalIgnoreCase)
            ? $"{name} Dragonborn"
            : name;

    public CreatureTypePicker(string? current)
    {
        Value = current ?? "";
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var label = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        Content = label;
        UpdateLabel();

        var topLevel = new List<TreeViewItem>();
        TreeViewItem? currentItem = null;
        foreach (var type in new[]
        {
            "Aberration", "Beast", "Celestial", "Construct", "Dragon", "Elemental", "Fey",
            "Fiend", "Giant", "Humanoid", "Monstrosity", "Ooze", "Plant", "Undead"
        })
        {
            var item = AddType(type);
            if (type != "Humanoid")
                continue;

            AddHumanoid("Aarakocra");
            AddHumanoid("Aasimar", "Fallen Aasimar", "Protector Aasimar", "Scourge Aasimar");
            AddHumanoid("Bullywug");
            AddHumanoid("Dragonborn", "Amethyst", "Black", "Blue", "Brass", "Bronze", "Copper", "Crystal", "Emerald",
                "Gold", "Green", "Red", "Sapphire", "Silver", "Topaz", "White");
            AddHumanoid("Dwarf", "Duergar", "Hill Dwarf", "Mountain Dwarf");
            AddHumanoid("Elf", "Astral Elf", "Drow", "Eladrin", "High Elf", "Pallid Elf", "Sea Elf", "Shadar-kai", "Wood Elf");
            AddHumanoid("Firbolg");
            AddHumanoid("Genasi", "Air Genasi", "Earth Genasi", "Fire Genasi", "Water Genasi");
            AddHumanoid("Gith", "Githyanki", "Githzerai");
            AddHumanoid("Gnoll");
            AddHumanoid("Gnome", "Deep Gnome", "Forest Gnome", "Rock Gnome");
            AddHumanoid("Goblinoid", "Bugbear", "Goblin", "Hobgoblin");
            AddHumanoid("Goliath");
            AddHumanoid("Grung");
            AddHumanoid("Halfling", "Ghostwise Halfling", "Lightfoot Halfling", "Stout Halfling");
            AddHumanoid("Human", "Standard Human", "Variant Human");
            AddHumanoid("Kenku");
            AddHumanoid("Kobold");
            AddHumanoid("Kuo-toa");
            AddHumanoid("Leonin");
            AddHumanoid("Lizardfolk");
            AddHumanoid("Loxodon");
            AddHumanoid("Merfolk");
            AddHumanoid("Minotaur");
            AddHumanoid("Orc");
            AddHumanoid("Sahuagin");
            AddHumanoid("Shifter", "Beasthide", "Longtooth", "Swiftstride", "Wildhunt");
            AddHumanoid("Tabaxi");
            AddHumanoid("Tiefling");
            AddHumanoid("Triton");
            AddHumanoid("Yuan-ti");

            void AddHumanoid(string name, params string[] subtypes)
            {
                var humanoid = AddType(name, item);
                foreach (var subtype in subtypes)
                    AddType(subtype, humanoid);
                item.IsExpanded |= humanoid.IsExpanded || ReferenceEquals(currentItem, humanoid);
            }
        }

        if (currentItem is null && Value.Length > 0)
        {
            currentItem = new TreeViewItem { Header = Value, Tag = Value };
            topLevel.Add(currentItem);
        }

        var tree = new TreeView { ItemsSource = topLevel, Width = 310, Height = 320, AutoScrollToSelectedItem = true };
        var choose = new Button { Content = "Use selected type", IsEnabled = false };
        var flyout = new Flyout
        {
            Content = new StackPanel { Spacing = 8, Children = { tree, choose } }
        };
        Flyout = flyout;
        flyout.Opened += (_, _) => tree.SelectedItem = currentItem;
        tree.SelectionChanged += (_, _) => choose.IsEnabled = tree.SelectedItem is TreeViewItem;
        choose.Click += (_, _) =>
        {
            if (tree.SelectedItem is not TreeViewItem { Tag: string selected } item)
                return;
            currentItem = item;
            if (!string.Equals(Value, selected, StringComparison.OrdinalIgnoreCase))
            {
                Value = selected;
                UpdateLabel();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
            flyout.Hide();
        };

        TreeViewItem AddType(string name, TreeViewItem? parent = null)
        {
            var path = parent is null ? name.ToLowerInvariant() : $"{parent.Tag} / {name.ToLowerInvariant()}";
            var item = new TreeViewItem { Header = NodeLabel(name, parent?.Header as string), Tag = path };
            if (parent is null)
                topLevel.Add(item);
            else
                parent.Items.Add(item);
            if (string.Equals(Value, path, StringComparison.OrdinalIgnoreCase))
            {
                currentItem = item;
                if (parent is not null)
                    parent.IsExpanded = true;
            }
            return item;
        }

        void UpdateLabel()
        {
            label.Text = Value.Length == 0 ? "Select a type" :
                CultureInfo.InvariantCulture.TextInfo.ToTitleCase(DisplayName(Value));
        }
    }
}
