# Desktop Adventure Manager Tool Suite (dam-ts)

DAM is an Avalonia desktop app for browsing the D&D Tools library and assigning
maps to existing adventures. It opens the same workspace and adventure files as
[`adventure-ts`](../adventure-ts/README.md).

## Launch

Install the .NET 10 SDK on Windows or macOS. The first build restores Avalonia
and its dependencies from NuGet.

On Windows, double-click [run_dam.bat](../../bin/run_dam.bat) in the repository's
`bin` folder. The launcher starts from the repository root. You can also run
it from a terminal at the repository root.

```bat
bin\run_dam.bat
bin\run_dam.bat --help
bin\run_dam.bat --version
```

On macOS or Windows, you can also run these commands from the repository root.

```sh
dotnet run --project tools/dam-ts/src/Dam.Desktop
dotnet run --project tools/dam-ts/src/Dam.Desktop -- --help
dotnet run --project tools/dam-ts/src/Dam.Desktop -- --version
```

The app opens the current directory when it contains `library/` and
`adventures/`. Use **Open workspace…** to switch folders.

The interface follows the system light or dark appearance on Windows and
macOS. The Windows-style Fluent controls use the system accent color when
available.

## Browse and assign maps

1. In **Library**, choose **Maps** or **Creatures**, search by name, and
   select an entry to preview its image and metadata.
2. In **Adventures**, select a workspace adventure or open an
   `*.adventure.json` file. Select an encounter to see its maps and creatures.
3. Choose **Add map…**. Pick a library map to save a `location` reference, or
   choose a PNG, JPEG, BMP, or WebP and enter its full width in feet to save an inline
   `file` and `widthFeet`.

Adding a map saves the adventure immediately. Paths are relative to the
adventure file. The image stays where it is, and other adventure fields are
preserved. The app asks you to reopen the adventure if it detects an external
edit before saving.

## Edit a creature

The selected creature is previewed as a card using the default PLMH template,
including its parchment, frame, name, size, and type. The token corner stays
blank because token IDs are assigned in encounters.

The creature card grows with the preview pane while preserving its aspect
ratio. Horizontal foot markers and a labeled height axis use the PLMH
reference height for the creature's size
(8 feet for Medium). The portrait is scaled to its height override or its
size's default height. Portraits taller than the grid are clipped at the top.

In **Library**, select **Creatures** and choose a record. Edit its name,
size, type, and optional height above the card preview. The size dropdown
runs from Tiny through Gargantuan. Open **Type** to browse the 14 top-level
creature types and expand **Humanoid** to see its subtypes and variants.
Select any level and choose **Use selected type**. **Save creature** stores
the full selection in `type`, for example `humanoid / goblinoid / goblin`.
The Type field and card preview show the first and last names in the path,
such as **Humanoid / Goblin**. The selected size and
card preview show the size's first letter in brackets, such as `[S]` for Small.
An existing custom size or type stays selectable.
Enter height in feet-inches (`5-2`) or whole feet (`5`), or clear it to use
the portrait template's default unless the encounter supplies a height.
Scroll over the creature card to adjust **Height** by one inch per notch.
A blank field starts from the selected size's template default.
Click and drag vertically on the card to move the portrait. Drag up for a
positive offset or down for a negative offset. You can also type a signed
number of feet, such as `-0.5`, in **Y offset (ft)**. The field displays one
decimal place and rounds new offsets to the nearest tenth of a foot. Clear
the field to use zero. **Save creature** stores the offset as the numeric `y_offset` property
in the creature's library JSON. If the property is absent, the offset is 0 feet.
Adventure builds use the saved offset on portrait cards and overviews.

The card previews valid edits as you make them. **Save creature** is enabled
when there is a valid change to save.
While a field is invalid, the card shows the last valid preview. Save before
switching records to write the edits to the library JSON. Adventures that
reference the record pick up the new defaults on their next build.

Library import and export and creature assignment are future milestones.
Use `adventure-ts` for PDF builds and `.dndts` bundles.
