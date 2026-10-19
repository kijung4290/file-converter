using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;
using WinPdf = Windows.Data.Pdf;

namespace FileConverter;

public static class PdfTools
{
    public const int RenderDpi = 300;
    private const int MaxRenderPixels = 12000; // 아주 큰 도면용 PDF가 메모리를 다 쓰지 않도록 한 변의 최대 크기

    /// <summary>
    /// PDF 각 쪽을 이미지로 저장한다. 윈도우 내장 PDF 엔진(Windows.Data.Pdf)을 쓰므로 추가 설치가 필요 없다.
    /// </summary>
    /// <param name="baseName">결과 파일 이름의 바탕 (보통 원본 파일 이름)</param>
    /// <returns>만든 파일들</returns>
    public static List<string> RenderToImages(string pdfPath, string outputDir, string baseName, string format)
    {
        WinPdf.PdfDocument doc;
        try
        {
            var file = StorageFile.GetFileFromPathAsync(Path.GetFullPath(pdfPath)).AsTask().GetAwaiter().GetResult();
            doc = WinPdf.PdfDocument.LoadFromFileAsync(file).AsTask().GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is not ConversionException)
        {
            throw new ConversionException("PDF를 열 수 없습니다. (암호가 걸렸거나 손상된 파일일 수 있습니다)");
        }

        var pageCount = (int)doc.PageCount;
        // 여러 쪽이면 원본 옆에 폴더를 만들어 그 안에 쪽 번호를 붙여 저장한다.
        var dir = pageCount == 1 ? outputDir : Paths.UniqueDirectory(outputDir, $"{baseName} ({format.ToUpperInvariant()})");
        var digits = Math.Max(2, pageCount.ToString().Length);
        var outputs = new List<string>();

        for (uint i = 0; i < pageCount; i++)
        {
            using var page = doc.GetPage(i);
            var scale = RenderDpi / 96.0; // page.Size는 1/96인치 단위
            var w = page.Size.Width * scale;
            var h = page.Size.Height * scale;
            var shrink = Math.Min(1.0, MaxRenderPixels / Math.Max(w, h));

            var options = new WinPdf.PdfPageRenderOptions
            {
                DestinationWidth = (uint)Math.Round(w * shrink),
                DestinationHeight = (uint)Math.Round(h * shrink),
                BackgroundColor = new Windows.UI.Color { A = 255, R = 255, G = 255, B = 255 },
            };

            using var png = new InMemoryRandomAccessStream();
            page.RenderToStreamAsync(png, options).AsTask().GetAwaiter().GetResult();

            var name = pageCount == 1 ? baseName : $"{baseName}-{(i + 1).ToString().PadLeft(digits, '0')}";
            var output = Paths.Unique(dir, name, "." + format);
            using var source = png.AsStreamForRead();
            source.Position = 0;
            if (format == "png")
            {
                using var file = File.Create(output);
                source.CopyTo(file);
            }
            else
            {
                ImageTools.SaveJpeg(ImageTools.LoadFromStream(source), output);
            }
            outputs.Add(output);
        }
        return outputs;
    }

    /// <summary>
    /// 이미지마다 한 쪽씩, 이미지 크기 그대로 PDF에 넣는다.
    /// JPG는 다시 압축하지 않고 원본 데이터를 그대로 넣고, 그 밖의 형식은 무손실(PNG 방식)로 넣는다.
    /// </summary>
    public static void ImagesToPdf(IEnumerable<string> inputs, string output)
    {
        using var pdf = new PdfDocument();
        foreach (var input in inputs)
        {
            var ext = Path.GetExtension(input).ToLowerInvariant();
            var orientation = ext is ".jpg" or ".jpeg" ? ImageTools.ReadOrientation(input) : 0;
            if (orientation is 1 or 3 or 6 or 8)
            {
                using var image = XImage.FromFile(input);
                AddImagePage(pdf, image, orientation);
            }
            else
            {
                // PNG·BMP·TIFF(여러 쪽)·GIF·WebP·HEIC: 윈도우로 읽어 무손실 PNG로 넣는다.
                foreach (var frame in ImageTools.LoadFrames(input))
                {
                    using var stream = ImageTools.ToPngStream(frame);
                    using var image = XImage.FromStream(stream);
                    AddImagePage(pdf, image, orientation: 1); // LoadFrames가 이미 회전을 반영함
                }
            }
        }
        pdf.Save(output);
    }

    private static void AddImagePage(PdfDocument pdf, XImage image, int orientation)
    {
        double w = image.PointWidth, h = image.PointHeight;
        var sideways = orientation is 5 or 6 or 7 or 8;
        var page = pdf.AddPage();
        page.Width = XUnit.FromPoint(sideways ? h : w);
        page.Height = XUnit.FromPoint(sideways ? w : h);

        using var gfx = XGraphics.FromPdfPage(page);
        switch (orientation)
        {
            case 3: gfx.TranslateTransform(w, h); gfx.RotateTransform(180); break;
            case 6: gfx.TranslateTransform(h, 0); gfx.RotateTransform(90); break;
            case 8: gfx.TranslateTransform(0, w); gfx.RotateTransform(-90); break;
        }
        gfx.DrawImage(image, 0, 0, w, h);
    }
}
