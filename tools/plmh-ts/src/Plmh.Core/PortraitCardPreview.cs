using SkiaSharp;

namespace Plmh.Core;

public static partial class PortraitPdfExporter
{
    /// <summary>Renders a single library creature card as a PNG without an encounter token.</summary>
    public static void RenderLibraryCardPreview(PortraitTemplate template, string templatePath,
        PortraitFileName portrait, Stream destination) =>
        RenderLibraryCardPreview(template, templatePath, portrait, destination, out _);

    public static void RenderLibraryCardPreview(PortraitTemplate template, string templatePath,
        PortraitFileName portrait, Stream destination, out double feetPerCardHeight)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(templatePath))!;
        using var background = ReadImage(Path.GetFullPath(template.Background.Image, directory),
            template.Size.Width, template.Size.Height);
        using var frame = ReadImage(Path.GetFullPath(template.Frame.Image, directory),
            template.Size.Width, template.Size.Height);
        using var creature = ReadImage(portrait.Path, cropTransparentPadding: true);
        using var bitmap = new SKBitmap(template.Size.Width, template.Size.Height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawBitmap(background, 0, 0);

        var heightFeet = portrait.HeightInches / 12 ?? template.GetDefaultHeightFeet(portrait.Size);
        var referenceFeet = GetReferenceHeight(template, portrait.Size) / 12 ?? Math.Ceiling(heightFeet);
        var region = template.Regions.Portrait;
        var grid = SKRect.Create((float)(region.L + region.W * 0.10), (float)(region.T + region.H * 0.04),
            (float)(region.W * 0.80), (float)(region.H * 0.94));
        var pixelsPerFoot = grid.Height / referenceFeet;
        feetPerCardHeight = template.Size.Height / pixelsPerFoot;
        DrawHeightGrid(canvas, grid, referenceFeet, pixelsPerFoot);

        var imageHeight = (float)(heightFeet * pixelsPerFoot);
        var imageWidth = imageHeight * creature.Width / creature.Height;
        canvas.Save();
        canvas.ClipRect(SKRect.Create((float)region.L, grid.Top, (float)region.W, grid.Height));
        var imageBottom = grid.Bottom - (float)(portrait.YOffsetFeet * pixelsPerFoot);
        canvas.DrawBitmap(creature, SKRect.Create(grid.MidX - imageWidth / 2, imageBottom - imageHeight,
            imageWidth, imageHeight));
        canvas.Restore();
        canvas.DrawBitmap(frame, 0, 0);

        DrawLabel(portrait.Name, template.Regions.Name, bold: true);
        DrawLabel($"{PortraitFileName.AbbreviateSize(portrait.Size)} {portrait.Type}", template.Regions.SizeType, bold: false);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidDataException("Unable to encode the creature card preview.");
        png.SaveTo(destination);

        void DrawLabel(string value, TemplateRegion label, bool bold)
        {
            var placement = TextFieldLayout.Fit(value, label.ToPixelRegion(), 0, 0, 1, bold);
            var fontFamily = template.Font == EmbeddedFontResolver.LibreBaskervilleBold
                ? EmbeddedFontResolver.LibreBaskerville : template.Font;
            var resolver = new EmbeddedFontResolver();
            var face = resolver.ResolveTypeface(fontFamily,
                bold || template.Font == EmbeddedFontResolver.LibreBaskervilleBold, false);
            using var fontData = face is null || resolver.GetFont(face.FaceName) is not { } bytes
                ? null : SKData.CreateCopy(bytes);
            using var typeface = fontData is null
                ? SKTypeface.FromFamilyName(fontFamily, bold ? SKFontStyle.Bold : SKFontStyle.Normal)
                : SKTypeface.FromData(fontData);
            using var font = new SKFont(typeface, (float)placement.FontSize);
            using var paint = new SKPaint { Color = new SKColor(255, 244, 214), IsAntialias = true };
            var runs = PdfTextCanvas.GetSmallCapsRuns(PdfTextCanvas.Normalize(value), placement.FontSize);
            var widths = runs.Select(run =>
            {
                font.Size = (float)run.Size;
                return font.MeasureText(run.Text);
            }).ToArray();
            var width = widths.Sum();
            var scaleX = width > label.W ? (float)(label.W / width) : 1;
            var x = (float)(label.L + (label.W - width * scaleX) / 2);
            font.ScaleX = scaleX;
            for (var index = 0; index < runs.Count; index++)
            {
                font.Size = (float)runs[index].Size;
                canvas.DrawText(runs[index].Text, x, (float)placement.Baseline, SKTextAlign.Left, font, paint);
                x += widths[index] * scaleX;
            }
        }
    }

    private static void DrawHeightGrid(SKCanvas canvas, SKRect grid, double referenceFeet, double pixelsPerFoot)
    {
        using var paint = new SKPaint { Color = new SKColor(0, 0, 0, 153), StrokeWidth = 2, IsAntialias = true };
        using var font = new SKFont(SKTypeface.Default, 22);
        canvas.DrawLine(grid.Left, grid.Top, grid.Left, grid.Bottom, paint);

        // Coarsen subpixel grids and space labels on taller creature scales.
        var lineStep = Math.Max(1, Math.Ceiling(2 / pixelsPerFoot));
        var labelStep = lineStep * Math.Max(1, Math.Ceiling(27 / (pixelsPerFoot * lineStep)));
        for (var foot = 0d; foot <= referenceFeet; foot += lineStep)
        {
            var y = grid.Bottom - (float)(foot * pixelsPerFoot);
            canvas.DrawLine(grid.Left, y, grid.Right, y, paint);
            if (foot % labelStep == 0)
                canvas.DrawText(FormattableString.Invariant($"{foot:0} ft"), grid.Left - 8, y + 7,
                    SKTextAlign.Right, font, paint);
        }
    }
}
