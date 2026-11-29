namespace Printman.Tests.Services;

[TestClass]
public class PdfDocumentRendererUnitsTests
{
    [TestMethod]
    public void NaturalSize_A4WidthInDips_Is826HundredthsInch()
    {
        // A4 = 595 pt = 793.7 DIP = 8.27 in
        var hundredths = Printman.Services.Renderers.PdfDocumentRenderer.NaturalSizeHundredthsInch(793.7);
        Assert.AreEqual(826.8f, hundredths, 0.1f);
    }

    [TestMethod]
    public void RenderScale_300Dpi_IsPixelsPerDip()
    {
        Assert.AreEqual(300 / 96.0, Printman.Services.Renderers.PdfDocumentRenderer.RenderScale(300), 1e-9);
        Assert.AreEqual(300 / 96.0, Printman.Services.Renderers.PdfDocumentRenderer.RenderScale(0), 1e-9);
    }
}
