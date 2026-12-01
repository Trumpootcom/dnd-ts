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
runs from Tiny through Gargantuan, and the type dropdown lists the 14
standard 5e creature types. An existing custom size or type stays selectable.
Enter height in feet-inches (`5-2`) or whole feet (`5`), or clear it to use
the portrait template's default unless the encounter supplies a height.
Scroll over the **Height** field to adjust it by one inch per notch. A blank
field starts from the selected size's template default.

The card previews valid edits as you make them. **Save creature** is enabled
when there is a valid change to save.
While a field is invalid, the card shows the last valid preview. Save before
switching records to write the edits to the library JSON. Adventures that
reference the record pick up the new defaults on their next build.

Library import and export and creature assignment are future milestones.
Use `adventure-ts` for PDF builds and `.dndts` bundles.
