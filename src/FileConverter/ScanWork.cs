using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf.IO;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;
using WinPdf = Windows.Data.Pdf;
using PdfSharp.Pdf;

namespace FileConverter;

internal static class ScanWork
{
    private sealed class KoreanFont : IFontResolver
    {
        public byte[] GetFont(string faceName) => File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "malgun.ttf"));
        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) => new("Malgun");
    }

    internal static async Task<BitmapSource> Render(WinPdf.PdfDocument doc, int i, int edge)
    {
        using var page = doc.GetPage((uint)i);
        using var buffer = new InMemoryRandomAccessStream();
        double scale = edge / Math.Max(page.Size.Width, page.Size.Height);
        await page.RenderToStreamAsync(buffer, new WinPdf.PdfPageRenderOptions
        {
            DestinationWidth = (uint)Math.Max(1, page.Size.Width * scale),
            DestinationHeight = (uint)Math.Max(1, page.Size.Height * scale),
            BackgroundColor = new Windows.UI.Color { A = 255, R = 255, G = 255, B = 255 }
        });
        using var stream = buffer.AsStreamForRead();
        stream.Position = 0;
        var result = ImageTools.LoadFromStream(stream);
        result.Freeze();
        return result;
    }

    private static bool Blank(BitmapSource source)
    {
        var gray = new FormatConvertedBitmap(source, PixelFormats.Gray8, null, 0);
        var data = new byte[gray.PixelWidth * gray.PixelHeight];
        gray.CopyPixels(data, gray.PixelWidth, 0);
        return data.Count(p => p < 235) <= data.Length / 20000;
    }

    private static (int Angle, OcrResult Text, BitmapSource Frame) Read(BitmapSource frame, OcrEngine engine, bool orient)
    {
        (int, OcrResult, BitmapSource) best = default;
        double score = -1;
        foreach (int angle in orient ? new[] { 0, 90, 180, 270 } : new[] { 0 })
        {
            BitmapSource rotated = angle == 0 ? frame : new TransformedBitmap(frame, new RotateTransform(angle));
            using var bitmap = PhotoWork.Software(rotated);
            var text = engine.RecognizeAsync(bitmap).AsTask().GetAwaiter().GetResult();
            // 한글과 영문·숫자가 이어진 단어에 가중치를 주고 뒤집힌 글자의 잡음을 낮춘다.
            double quality = 0;
            foreach (var word in text.Lines.SelectMany(line => line.Words))
            {
                var value = word.Text;
                int hangul = value.Count(c => c >= '가' && c <= '힣');
                int latin = value.Count(char.IsAsciiLetterOrDigit);
                int noise = value.Count(c => !char.IsLetterOrDigit(c));
                quality += 3 * hangul + latin + (value.All(char.IsDigit) ? latin : 0) - 2 * noise;
                if (hangul == value.Length && hangul >= 2) quality += 2;
                if (latin > 2 && value.Skip(1).All(char.IsAsciiLetterLower)) quality += 2;
            }
            quality = Math.Max(0, quality);
            if (Math.Abs(text.TextAngle ?? 0) > 25) quality *= .15;
            if (angle != 0 && (quality < 5 || quality < score * 1.2)) continue;
            if (quality > score) { score = quality; best = (angle, text, rotated); }
        }
        return best;
    }

    private static void Draw(PdfPage page, string mark, OcrResult? text, BitmapSource? frame)
    {
        using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
        double w = gfx.PageSize.Width, h = gfx.PageSize.Height;
        var font = new XFont("Malgun", 12, XFontStyleEx.Regular, new XPdfFontOptions(PdfFontEncoding.Unicode));
        if (text != null && frame != null)
        {
            var invisible = new XSolidBrush(XColor.FromArgb(0, 0, 0, 0));
            foreach (var word in text.Lines.SelectMany(l => l.Words))
            {
                var rect = word.BoundingRect;
                double natural = gfx.MeasureString(word.Text, font).Width;
                if (natural <= 0 || rect.Width <= 0 || rect.Height <= 0) continue;
                var state = gfx.Save();
                gfx.TranslateTransform(rect.X * w / frame.PixelWidth, rect.Bottom * h / frame.PixelHeight);
                gfx.ScaleTransform(rect.Width * w / frame.PixelWidth / natural, rect.Height * h / frame.PixelHeight / 12);
                gfx.DrawString(word.Text, font, invisible, 0, 0);
                gfx.Restore(state);
            }
        }
        if (!string.IsNullOrWhiteSpace(mark))
        {
            gfx.TranslateTransform(w / 2, h / 2);
            gfx.RotateTransform(-32);
            var scale = Math.Min(5, w * .7 / gfx.MeasureString(mark, font).Width);
            gfx.ScaleTransform(scale);
            gfx.DrawString(mark, font, new XSolidBrush(XColor.FromArgb(65, 60, 73, 100)), new XPoint(0, 0), XStringFormats.Center);
        }
    }

    internal static string Process(string file, string? folder, JobOptions o)
    {
        var dest = PhotoWork.Output(file, folder, o.Prefix, ".pdf");
        using var doc = PdfReader.Open(file, PdfDocumentOpenMode.Modify);
        var engine = o.Search || o.Orient ? ImageTools.Engine() : null;
        WinPdf.PdfDocument? scan = null;
        if (engine != null || o.Blank)
        {
            var sf = StorageFile.GetFileFromPathAsync(file).AsTask().GetAwaiter().GetResult();
            scan = WinPdf.PdfDocument.LoadFromFileAsync(sf).AsTask().GetAwaiter().GetResult();
        }
        int words = 0;
        var removed = new List<int>();
        var rotated = new List<int>();
        for (int i = doc.PageCount - 1; i >= 0; i--)
        {
            var page = doc.Pages[i];
            var frame = scan == null ? null : Render(scan, i, engine == null ? 1100 : 2000).GetAwaiter().GetResult();
            if (o.Blank && frame != null && Blank(frame))
            {
                if (doc.PageCount == 1) throw new ConversionException("모든 페이지가 빈 쪽으로 감지되어 저장하지 않았습니다.");
                removed.Add(i + 1);
                doc.Pages.RemoveAt(i);
                continue;
            }
            OcrResult? text = null;
            if (engine != null && frame != null)
            {
                var read = Read(frame, engine, o.Orient);
                if (read.Angle != 0)
                {
                    page.Rotate = (page.Rotate + read.Angle) % 360;
                    rotated.Add(i + 1);
                }
                if (o.Search)
                {
                    text = read.Text;
                    frame = read.Frame;
                    words += text.Lines.Sum(l => l.Words.Count);
                }
            }
            if (text != null && text.Lines.Count > 0)
            {
                Draw(page, "", text, frame);
                // 방금 추가한 OCR 스트림만 PDF 비표시 텍스트 모드로 바꾼다.
                var content = page.Contents.Elements.GetObject(page.Contents.Elements.Count - 1) as PdfDictionary
                    ?? throw new ConversionException("검색용 텍스트 스트림을 읽지 못했습니다.");
                var raw = System.Text.Encoding.Latin1.GetString(content.Stream.UnfilteredValue);
                var hidden = raw.Replace("BT\n", "BT\n3 Tr\n").Replace("BT\r\n", "BT\r\n3 Tr\r\n");
                if (hidden == raw) throw new ConversionException("검색용 텍스트 계층을 만들지 못했습니다.");
                content.Elements.Remove("/Filter");
                content.Stream.Value = System.Text.Encoding.Latin1.GetBytes(hidden);
            }
            if (o.Mark.Length > 0) Draw(page, o.Mark, null, null);
        }
        if (o.Search && words == 0) throw new ConversionException("인식한 글자가 없습니다. Windows OCR 언어를 확인하세요.");
        if (words == 0 && removed.Count == 0 && rotated.Count == 0 && o.Mark.Length == 0)
            return $"{Path.GetFileName(file)} · 변경할 쪽이 없습니다.";
        using (var stream = new FileStream(dest, FileMode.CreateNew, FileAccess.Write)) doc.Save(stream);
        return dest + (removed.Count > 0 ? $" · 삭제 {string.Join(",", removed)}쪽" : "")
            + (rotated.Count > 0 ? $" · 회전 {string.Join(",", rotated)}쪽" : "")
            + (words > 0 ? $" · {words}개 단어 인식" : "");
    }

    internal static void Initialize() => GlobalFontSettings.FontResolver = new KoreanFont();
}
