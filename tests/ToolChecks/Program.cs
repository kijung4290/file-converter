using FileConverter;
using System.IO;
using System.IO.Compression;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfSharp.Pdf.IO;

internal static class Program
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    [STAThread]
    static void Main()
    {
        ScanWork.Initialize();
        var folder = Path.GetFullPath(Path.Combine("tmp", "tool-checks", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(folder);
        var original = Path.Combine(folder, "사진.png");
        var pixels = Enumerable.Repeat((byte)255, 640 * 480 * 4).ToArray();
        Array.Fill(pixels, (byte)0, 0, 640 * 40 * 4);
        ImageTools.SavePng(BitmapSource.Create(640, 480, 96, 96, PixelFormats.Bgr32, null, pixels, 640 * 4), original);
        var small = PhotoWork.Run([original], folder, new() { Width = 320, KB = 20 }, false);
        Check(new FileInfo(small).Length <= 20000 && ImageTools.LoadFrames(small)[0].PixelWidth == 320, "크기·용량");
        var sheet = PhotoWork.Run([original, small, original], folder, new() { Sheet = 2 }, false);
        using (var pdf = PdfReader.Open(sheet, PdfDocumentOpenMode.Import))
            Check(pdf.PageCount == 2, "사진대지 쪽 수");
        var mark = ScanWork.Process(sheet, folder, new() { Mark = "확인용" });
        Check(File.Exists(mark), "워터마크");
        var changes = OfficeWork.Plan([original], new() { Prefix = "확인_", Number = true });
        OfficeWork.Move(changes);
        Check(File.Exists(changes[0].After), "이름 변경");
        OfficeWork.Move(changes.Select(c => c.Reverse()).ToList());
        Check(File.Exists(original), "실행 취소");
        var collision = false;
        File.Copy(original, changes[0].After);
        try { OfficeWork.Plan([original], new() { Prefix = "확인_", Number = true }); }
        catch (ConversionException) { collision = true; }
        Check(collision, "중복 이름 차단");
        using var book = ZipFile.OpenRead(OfficeWork.Excel([original, small], folder));
        Check(book.GetEntry("xl/worksheets/sheet1.xml") != null, "엑셀 목록");
        Extra.Current = new Preferences();
        Extra.Current.Recipes["recipe-test"] = new() { Name = "테스트" };
        var recipe = Verbs.Find("recipe-test")!;
        Check(Verbs.Matching([original, sheet], recipe, "나만의 작업").SequenceEqual([original]), "작업별 파일 분류");
        Console.WriteLine($"검사 완료 · {folder}");
    }
}
