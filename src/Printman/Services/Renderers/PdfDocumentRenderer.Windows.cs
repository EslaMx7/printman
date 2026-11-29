using System.Drawing;
using System.Drawing.Drawing2D;
using Windows.Data.Pdf;
using Windows.Storage;
using Printman.Core.Abstractions;

namespace Printman.Services.Renderers;

public partial class PdfDocumentRenderer : IGdiDocumentRenderer
{
    public async Task<int> GetPageCountAsync(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        var storageFile = await StorageFile.GetFileFromPathAsync(fullPath);
        var pdfDoc = await PdfDocument.LoadFromFileAsync(storageFile);
        return (int)pdfDoc.PageCount;
    }

    public async Task RenderPageAsync(
        string filePath,
        int pageNumber,
        Graphics graphics,
        Rectangle printableArea,
        int dpi,
        bool fitToPage)
    {
        var fullPath = Path.GetFullPath(filePath);
        var storageFile = await StorageFile.GetFileFromPathAsync(fullPath);
        var pdfDoc = await PdfDocument.LoadFromFileAsync(storageFile);

        if (pageNumber < 1 || pageNumber > pdfDoc.PageCount)
        {
            throw new ArgumentOutOfRangeException(nameof(pageNumber),
                $"Requested page {pageNumber} is outside the document range (1 to {pdfDoc.PageCount}).");
        }

        using var page = pdfDoc.GetPage((uint)(pageNumber - 1));

        // Windows.Data.Pdf reports page.Size in DIPs (1/96 inch), not points.
        // High quality rendering: scale to target DPI (default 300 DPI)
        double scale = RenderScale(dpi);
        uint destWidth = (uint)Math.Max(1, Math.Round(page.Size.Width * scale));
        uint destHeight = (uint)Math.Max(1, Math.Round(page.Size.Height * scale));

        var renderOptions = new PdfPageRenderOptions
        {
            DestinationWidth = destWidth,
            DestinationHeight = destHeight
        };

        using var memStream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(memStream, renderOptions);

        using var managedStream = memStream.AsStream();
        using var bitmap = new Bitmap(managedStream);

        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.SmoothingMode = SmoothingMode.HighQuality;

        if (fitToPage)
        {
            float scaleX = (float)printableArea.Width / bitmap.Width;
            float scaleY = (float)printableArea.Height / bitmap.Height;
            float uniformScale = Math.Min(scaleX, scaleY);

            int drawWidth = (int)Math.Round(bitmap.Width * uniformScale);
            int drawHeight = (int)Math.Round(bitmap.Height * uniformScale);
            int drawX = printableArea.X + (printableArea.Width - drawWidth) / 2;
            int drawY = printableArea.Y + (printableArea.Height - drawHeight) / 2;

            graphics.DrawImage(bitmap, new Rectangle(drawX, drawY, drawWidth, drawHeight));
        }
        else
        {
            // Draw at the PDF's natural physical size (graphics units are 1/100 inch).
            // DrawImage(bitmap, x, y) would use the PNG's own resolution, which is not the PDF's.
            float naturalWidth = NaturalSizeHundredthsInch(page.Size.Width);
            float naturalHeight = NaturalSizeHundredthsInch(page.Size.Height);
            graphics.DrawImage(bitmap, printableArea.X, printableArea.Y, naturalWidth, naturalHeight);
        }
    }

    /// <summary>Windows.Data.Pdf page sizes are expressed in 1/96 inch units.</summary>
    private const double DipsPerInch = 96.0;

    /// <summary>Bitmap pixels per page DIP when rasterizing at <paramref name="dpi"/> (default 300).</summary>
    public static double RenderScale(int dpi) => (dpi > 0 ? dpi : 300) / DipsPerInch;

    /// <summary>Converts a page dimension in DIPs to GDI+ 1/100 inch units.</summary>
    public static float NaturalSizeHundredthsInch(double pageDips) => (float)(pageDips / DipsPerInch * 100.0);
}
