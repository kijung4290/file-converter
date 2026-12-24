using Windows.Media.Ocr;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FileConverter;

/// <summary>
/// 윈도우 기본 이미지 엔진(WIC)으로 이미지를 읽고 쓴다.
/// WebP·HEIC는 윈도우에 해당 코덱(Microsoft Store 확장)이 있을 때만 읽을 수 있다.
/// </summary>
public static class ImageTools
{
    internal static OcrEngine Engine()
    {
        var languages = OcrEngine.AvailableRecognizerLanguages;
        var lang = languages.FirstOrDefault(l => l.LanguageTag.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
            ?? languages.FirstOrDefault(l => l.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            ?? languages.FirstOrDefault();
        if (lang == null || OcrEngine.TryCreateFromLanguage(lang) is not { } engine)
            throw new ConversionException("Windows 언어 설정에서 한국어 문자 인식(OCR)을 설치해 주세요.");

        return engine;
    }

    public static string ReadText(string input)
    {
        var engine = Engine();
        var pages = new List<string>();
        foreach (var frame in LoadFrames(input))
        {
            BitmapSource image = FlattenOnWhite(frame);
            double scale = (double)OcrEngine.MaxImageDimension / Math.Max(image.PixelWidth, image.PixelHeight);
            if (scale < 1) image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
            var pixels = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            using var bitmap = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(
                CopyPixels(pixels).AsBuffer(), Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
                pixels.PixelWidth, pixels.PixelHeight, Windows.Graphics.Imaging.BitmapAlphaMode.Ignore);
            var result = engine.RecognizeAsync(bitmap).AsTask().GetAwaiter().GetResult();
            pages.Add(string.Join(Environment.NewLine, result.Lines.Select(line => line.Text)));
        }
        if (pages.All(string.IsNullOrWhiteSpace))
            throw new ConversionException("글자를 찾지 못했습니다. 이미지 방향과 Windows OCR 언어를 확인해 주세요.");
        return string.Join(Environment.NewLine + Environment.NewLine, pages);
    }

    public const int JpegQuality = 95;

    /// <summary>이미지의 모든 쪽을 읽는다 (여러 쪽 TIFF 대응, GIF는 첫 장만). 사진 회전 정보를 반영한다.</summary>
    public static List<BitmapSource> LoadFrames(string path)
    {
        BitmapDecoder decoder;
        try
        {
            using var stream = File.OpenRead(path);
            decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        }
        catch (NotSupportedException)
        {
            throw new ConversionException("이 이미지 형식을 읽을 수 없습니다. (WebP·HEIC는 Microsoft Store의 이미지 확장 설치가 필요합니다)");
        }

        IEnumerable<BitmapFrame> frames = decoder is GifBitmapDecoder ? decoder.Frames.Take(1) : decoder.Frames;
        return frames.Select(f => ApplyOrientation(f, ReadOrientation(f))).ToList();
    }

    /// <summary>EXIF 회전값 (1 = 그대로, 3 = 180°, 6 = 시계방향 90°, 8 = 반시계방향 90°)</summary>
    public static int ReadOrientation(BitmapFrame frame)
    {
        try
        {
            if (frame.Metadata is BitmapMetadata meta && meta.GetQuery("System.Photo.Orientation") is ushort o)
                return o;
        }
        catch { /* 메타데이터가 없는 형식 */ }
        return 1;
    }

    public static int ReadOrientation(string path)
    {
        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        return ReadOrientation(decoder.Frames[0]);
    }

    private static BitmapSource ApplyOrientation(BitmapSource source, int orientation)
    {
        var (angle, flip) = orientation switch
        {
            2 => (0, true), 3 => (180, false), 4 => (180, true),
            5 => (90, true), 6 => (90, false), 7 => (270, true), 8 => (270, false),
            _ => (0, false),
        };
        if (angle == 0 && !flip) return source;

        var group = new TransformGroup();
        if (flip) group.Children.Add(new ScaleTransform(-1, 1));
        if (angle != 0) group.Children.Add(new RotateTransform(angle));
        var result = new TransformedBitmap(source, group);
        result.Freeze();
        return result;
    }

    public static void SavePng(BitmapSource image, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        Save(encoder, path);
    }

    public static void SaveJpeg(BitmapSource image, string path)
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = JpegQuality };
        encoder.Frames.Add(BitmapFrame.Create(FlattenOnWhite(image)));
        Save(encoder, path);
    }

    /// <summary>PDF에 넣을 수 있게 PNG(무손실)로 인코딩한 메모리 스트림을 만든다.</summary>
    public static MemoryStream ToPngStream(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        var ms = new MemoryStream();
        encoder.Save(ms);
        ms.Position = 0;
        return ms;
    }

    public static BitmapSource LoadFromStream(Stream stream)
    {
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        return decoder.Frames[0];
    }

    private static void Save(BitmapEncoder encoder, string path)
    {
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>JPG는 투명도를 지원하지 않으므로 투명한 부분을 흰색으로 채운다 (그냥 두면 검게 변한다).</summary>
    internal static BitmapSource FlattenOnWhite(BitmapSource image)
    {
        var f = image.Format;
        var hasAlpha = f == PixelFormats.Bgra32 || f == PixelFormats.Pbgra32 || f == PixelFormats.Prgba64
            || f == PixelFormats.Rgba64 || f == PixelFormats.Rgba128Float || f == PixelFormats.Prgba128Float
            || f == PixelFormats.Indexed8 || f == PixelFormats.Indexed4 || f == PixelFormats.Indexed2 || f == PixelFormats.Indexed1;
        if (!hasAlpha) return image;

        var rect = new Rect(0, 0, image.PixelWidth, image.PixelHeight);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, rect);
            dc.DrawImage(image, rect);
        }
        var target = new RenderTargetBitmap(image.PixelWidth, image.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        // 원본 해상도(DPI) 정보를 유지한다.
        return BitmapSource.Create(image.PixelWidth, image.PixelHeight, image.DpiX, image.DpiY,
            PixelFormats.Bgr32, null, CopyPixels(target), image.PixelWidth * 4);
    }

    private static byte[] CopyPixels(BitmapSource source)
    {
        var bytes = new byte[source.PixelWidth * source.PixelHeight * 4];
        source.CopyPixels(bytes, source.PixelWidth * 4, 0);
        return bytes;
    }
}
