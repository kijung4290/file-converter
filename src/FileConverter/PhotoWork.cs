using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.FaceAnalysis;
using Win = Windows.Graphics.Imaging;
using PdfSharp.Drawing;

namespace FileConverter;

internal static class PhotoWork
{
    internal static Win.SoftwareBitmap Software(BitmapSource source, bool gray = false)
    {
        var converted = new FormatConvertedBitmap(source, gray ? PixelFormats.Gray8 : PixelFormats.Bgra32, null, 0);
        int stride = source.PixelWidth * (gray ? 1 : 4);
        var bytes = new byte[stride * source.PixelHeight];
        converted.CopyPixels(bytes, stride, 0);
        return Win.SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(),
            gray ? Win.BitmapPixelFormat.Gray8 : Win.BitmapPixelFormat.Bgra8,
            source.PixelWidth, source.PixelHeight, Win.BitmapAlphaMode.Ignore);
    }

    internal static BitmapSource Resize(BitmapSource image, int width)
    {
        if (width <= 0 || width >= image.PixelWidth) return image;
        double scale = (double)width / image.PixelWidth;
        return new TransformedBitmap(image, new ScaleTransform(scale, scale));
    }

    // 픽셀만 복사하므로 원본 GPS·EXIF 정보가 새 파일에 남지 않는다.
    private static BitmapSource Clean(BitmapSource image)
    {
        var raw = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var bytes = new byte[checked(raw.PixelWidth * raw.PixelHeight * 4)];
        raw.CopyPixels(bytes, raw.PixelWidth * 4, 0);
        return BitmapSource.Create(raw.PixelWidth, raw.PixelHeight, 96, 96, PixelFormats.Bgra32, null, bytes, raw.PixelWidth * 4);
    }

    internal static BitmapSource Mosaic(BitmapSource image, out int count)
    {
        if (!FaceDetector.IsSupported) throw new ConversionException("이 Windows 환경은 얼굴 감지를 지원하지 않습니다.");
        var detector = FaceDetector.CreateAsync().AsTask().GetAwaiter().GetResult();
        using var bitmap = Software(Resize(image, 2400), true);
        var faces = detector.DetectFacesAsync(bitmap).AsTask().GetAwaiter().GetResult();
        count = faces.Count;
        var output = new WriteableBitmap(image);
        double scale = (double)image.PixelWidth / bitmap.PixelWidth;
        foreach (var face in faces)
        {
            var box = face.FaceBox;
            int left = Math.Max(0, (int)((box.X - box.Width * .2) * scale));
            int top = Math.Max(0, (int)((box.Y - box.Height * .3) * scale));
            int right = Math.Min(image.PixelWidth, (int)((box.X + box.Width * 1.2) * scale));
            int bottom = Math.Min(image.PixelHeight, (int)((box.Y + box.Height * 1.25) * scale));
            int step = Math.Max(6, (right - left) / 9);
            for (int y = top; y < bottom; y += step)
                for (int x = left; x < right; x += step)
                {
                    int w = Math.Min(step, right - x), h = Math.Min(step, bottom - y);
                    var block = new byte[w * h * 4];
                    var area = new Int32Rect(x, y, w, h);
                    image.CopyPixels(area, block, w * 4, 0);
                    for (int channel = 0; channel < 3; channel++)
                    {
                        long sum = 0;
                        for (int i = channel; i < block.Length; i += 4) sum += block[i];
                        for (int i = channel; i < block.Length; i += 4) block[i] = (byte)(sum / (w * h));
                    }
                    output.WritePixels(area, block, w * 4, 0);
                }
        }
        return output;
    }

    private static byte[] Compress(BitmapSource source, int kb)
    {
        var image = ImageTools.FlattenOnWhite(source);
        while (true)
        {
            foreach (int q in new[] { 95, 85, 75, 65, 50, 35 })
            {
                var encoder = new JpegBitmapEncoder { QualityLevel = q };
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                if (stream.Length <= kb * 1000L) return stream.ToArray();
            }
            if (image.PixelWidth <= 64) throw new ConversionException("목표 용량에 도달하지 못했습니다.");
            image = Resize(image, (int)(image.PixelWidth * .8));
        }
    }

    internal static BitmapSource Arrange(IReadOnlyList<BitmapSource> photos, int columns, int width, int height, int slots = 0)
    {
        int rows = (Math.Max(slots, photos.Count) + columns - 1) / columns;
        if ((long)width * height > 45000000 || width > 16000 || height > 16000)
            throw new ConversionException("결과 이미지가 너무 큽니다. 사진 수나 가로 크기를 줄이세요.");
        double cw = (double)width / columns, ch = (double)height / rows;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            for (int i = 0; i < photos.Count; i++)
            {
                var f = photos[i];
                double scale = Math.Min((cw - 12) / f.PixelWidth, (ch - 12) / f.PixelHeight);
                double w = f.PixelWidth * scale, h = f.PixelHeight * scale;
                dc.DrawImage(f, new Rect(i % columns * cw + (cw - w) / 2, i / columns * ch + (ch - h) / 2, w, h));
            }
        }
        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        return target;
    }

    internal static string Run(List<string> files, string? folder, JobOptions o, bool collage)
    {
        var results = new List<string>();
        var group = new List<BitmapSource>();
        using var pdf = new PdfSharp.Pdf.PdfDocument();
        void AddSheet()
        {
            var photo = Arrange(group, o.Sheet == 2 ? 1 : 2, 1654, 2338, o.Sheet);
            using var stream = ImageTools.ToPngStream(photo);
            using var image = XImage.FromStream(stream);
            var page = pdf.AddPage();
            page.Size = PdfSharp.PageSize.A4;
            using var gfx = XGraphics.FromPdfPage(page);
            gfx.DrawImage(image, 24, 24, page.Width.Point - 48, page.Height.Point - 48);
            group.Clear();
        }
        int totalFaces = 0;
        foreach (var file in Paths.NaturalSort(files))
            foreach (var frame in ImageTools.LoadFrames(file))
            {
                var image = Clean(frame);
                if (o.Mosaic)
                {
                    image = Mosaic(image, out var count);
                    if (count == 0) throw new ConversionException($"{Path.GetFileName(file)}에서 얼굴을 찾지 못했습니다. 직접 확인하세요.");
                    totalFaces += count;
                }
                image = Resize(image, o.Width);
                if (o.KB > 0)
                {
                    var data = Compress(image, o.KB);
                    if (o.Sheet == 0 && !collage)
                    {
                        var path = Output(file, folder, o.Prefix, ".jpg");
                        using var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                        f.Write(data);
                        results.Add(path);
                        continue;
                    }
                    using var stream = new MemoryStream(data);
                    image = ImageTools.LoadFromStream(stream);
                }
                if (collage || o.Sheet > 0)
                {
                    var thumb = Resize(image, collage ? Math.Min(o.Width, 1600) : 1654);
                    group.Add(Clean(thumb));
                    if (o.Sheet > 0 && group.Count == o.Sheet) AddSheet();
                }
                else
                {
                    var output = Output(file, folder, o.Prefix, ".png");
                    ImageTools.SavePng(image, output);
                    results.Add(output);
                }
            }
        if (collage)
        {
            int cols = o.Layout == "가로" ? group.Count : o.Layout == "세로" ? 1 : (int)Math.Ceiling(Math.Sqrt(group.Count));
            int rows = (group.Count + cols - 1) / cols;
            int size = Math.Min(o.Width, (int)Math.Sqrt(40000000d / rows / cols));
            var output = Output(files[0], folder, "합치기_", ".png");
            ImageTools.SavePng(Arrange(group, cols, size * cols, size * rows), output);
            results.Add(output);
        }
        if (o.Sheet > 0)
        {
            if (group.Count > 0) AddSheet();
            var output = Output(files[0], folder, o.Prefix + "사진대지_", ".pdf");
            pdf.Save(output);
            results.Add(output);
        }
        if (o.Mosaic) results.Insert(0, $"감지한 얼굴 {totalFaces}개 · 누락이 있을 수 있으니 공유 전 확인하세요.");
        return string.Join(Environment.NewLine, results);
    }

    internal static string Output(string file, string? folder, string prefix, string ext)
    {
        if (prefix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ConversionException("파일명에 사용할 수 없는 문자가 있습니다.");
        return Paths.Unique(folder ?? Path.GetDirectoryName(file)!, prefix + Path.GetFileNameWithoutExtension(file) + " (작업)", ext);
    }
}
