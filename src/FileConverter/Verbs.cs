namespace FileConverter;

/// <summary>변환을 처리하는 외부 프로그램. 설치되어 있어야 해당 메뉴를 등록한다.</summary>
public enum Engine { Builtin, Hancom, Word, Excel, PowerPoint }

/// <param name="Id">명령줄과 레지스트리 키에 쓰는 이름</param>
/// <param name="Label">탐색기 메뉴에 보이는 이름</param>
/// <param name="Batch">true면 선택한 파일 전체를 하나의 결과로 만든다 (합치기)</param>
public sealed record Verb(string Id, string Label, bool Batch = false);

public static class Verbs
{
    public static readonly Verb Pdf = new("pdf", "PDF로 변환");
    public static readonly Verb Hwp = new("hwp", "HWP로 변환");
    public static readonly Verb Hwpx = new("hwpx", "HWPX로 변환");
    public static readonly Verb Docx = new("docx", "DOCX로 변환");
    public static readonly Verb Xlsx = new("xlsx", "XLSX로 변환");
    public static readonly Verb Pptx = new("pptx", "PPTX로 변환");
    public static readonly Verb Png = new("png", "PNG 이미지로 변환");
    public static readonly Verb Jpg = new("jpg", "JPG 이미지로 변환");
    public static readonly Verb MergePdf = new("merge-pdf", "PDF 하나로 합치기", Batch: true);
    public static readonly Verb SplitPdf = new("split-pdf", "PDF 쪽별로 나누기");
    public static readonly Verb ImagesToPdf = new("images-pdf", "이미지를 PDF 하나로 합치기", Batch: true);

    public static readonly Verb Compress = new("compress-pdf", "PDF 용량 줄이기 (이미지 압축)");
    public static readonly Verb Ocr = new("ocr", "문자 인식 → TXT");
    public static readonly Verb Right = new("rotate-right", "오른쪽 90° 회전");
    public static readonly Verb Left = new("rotate-left", "왼쪽 90° 회전");
    public static readonly Verb Half = new("rotate-180", "180° 회전");

    public static readonly Verb Edit = new("edit-pdf", "페이지 편집");
    public static readonly Verb Extract = new("extract-pdf", "특정 페이지 추출");
    public static readonly Verb Target = new("target-pdf", "목표 용량으로 압축");

    public static bool Interactive(Verb v) => Extra.Handles(v) || v == Edit || v == Extract || v == Target;

    public static string Group(Verb v, string ext)
    {
        if (Extra.Custom(v)) return "나만의 작업";
        if (Extra.Images.Contains(v)) return "이미지 도구";
        if (v == Extra.Sheet || v == Extra.Rename || v == Extra.Excel) return "업무 도구";
        if (v == Right || v == Left || v == Half)
            return ext == ".pdf" ? "PDF 도구" : "이미지 도구";
        if (v == Ocr || v == ImagesToPdf) return "이미지 도구";
        if (Interactive(v) || v == Compress || v == SplitPdf || v == MergePdf) return "PDF 도구";
        return "파일 변환";
    }

    public static List<string> Matching(IEnumerable<string> files, Verb verb, string group) =>
        files.Where(file =>
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            return Group(verb, ext) == group && ForExtension(ext).Contains(verb) && OfficeHost.IsInstalled(EngineFor(ext));
        }).ToList();

    public static Verb[] All => [.. Extra.Builtins, .. Extra.Recipes, Pdf, Hwp, Hwpx, Docx, Xlsx, Pptx, Png, Jpg, MergePdf, SplitPdf, ImagesToPdf, Edit, Extract, Target, Compress, Ocr, Right, Left, Half];

    public static Verb? Find(string id) => All.FirstOrDefault(v => v.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static readonly string[] HancomExts = [".hwp", ".hwpx"];
    public static readonly string[] WordExts = [".doc", ".docx", ".rtf", ".odt"];
    public static readonly string[] ExcelExts = [".xls", ".xlsx", ".ods"];
    public static readonly string[] PowerPointExts = [".ppt", ".pptx", ".odp"];
    public static readonly string[] ImageExts = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic"];

    public static Engine EngineFor(string ext) => ext switch
    {
        _ when HancomExts.Contains(ext) => Engine.Hancom,
        _ when WordExts.Contains(ext) => Engine.Word,
        _ when ExcelExts.Contains(ext) => Engine.Excel,
        _ when PowerPointExts.Contains(ext) => Engine.PowerPoint,
        _ => Engine.Builtin,
    };

    /// <summary>확장자별로 탐색기 메뉴에 보여줄 변환 목록 (메뉴 순서대로).</summary>
    public static Verb[] ForExtension(string ext) => BaseFor(ext) is { Length: > 0 } basic ? [.. basic, .. Extra.For(ext)] : [];

    internal static Verb[] BaseFor(string ext) => ext switch
    {
        ".hwp" => [Pdf, Hwpx, Png, Jpg],
        ".hwpx" => [Pdf, Hwp, Png, Jpg],
        ".doc" => [Pdf, Docx, Png, Jpg],
        ".docx" or ".rtf" or ".odt" => [Pdf, Png, Jpg],
        ".xls" => [Pdf, Xlsx],
        ".xlsx" or ".ods" => [Pdf],
        ".ppt" => [Pdf, Pptx, Png, Jpg],
        ".pptx" or ".odp" => [Pdf, Png, Jpg],
        ".pdf" => [Png, Jpg, Edit, Extract, MergePdf, SplitPdf, Target, Compress, Right, Left, Half],
        ".png" => [Pdf, ImagesToPdf, Jpg, Ocr, Right, Left, Half],
        ".jpg" or ".jpeg" => [Pdf, ImagesToPdf, Png, Ocr, Right, Left, Half],
        _ when ImageExts.Contains(ext) => [Pdf, ImagesToPdf, Png, Jpg, Ocr, Right, Left, Half],
        _ => [],
    };

    /// <summary>끌어다 놓기 메뉴에 보여줄 짧은 이름 (확장자 중심).</summary>
    public static string ShortLabel(Verb verb) => verb.Id switch
    {
        "merge-pdf" => "PDF 하나로 합치기",
        "split-pdf" => "PDF 쪽별로 나누기",
        "images-pdf" => "이미지를 PDF 하나로",
        "edit-pdf" or "extract-pdf" or "target-pdf" or "compress-pdf" or "ocr" or "rotate-right" or "rotate-left" or "rotate-180" => verb.Label,
        _ => Extra.Handles(verb) ? verb.Label : verb.Id.ToUpperInvariant(),
    };

    /// <summary>
    /// 여러 파일을 함께 끌어왔을 때 고를 수 있는 변환 목록.
    /// 하나라도 해당되는 파일이 있으면 보여주고, 합치기는 해당 파일이 2개 이상일 때만 보여준다.
    /// 변환에 필요한 프로그램(한글·Office)이 없는 파일은 뺀다.
    /// </summary>
    public static List<Verb> ForFiles(IEnumerable<string> files)
    {
        var exts = files.Select(f => Path.GetExtension(f).ToLowerInvariant())
            .Where(e => OfficeHost.IsInstalled(EngineFor(e)))
            .ToList();
        return All.Where(v =>
        {
            var count = exts.Count(e => ForExtension(e).Contains(v));
            if ((v == Edit || v == Extract) && count != 1) return false;
            return v.Batch ? count > 1 : count > 0;
        }).ToList();
    }

    public static IEnumerable<string> AllExtensions =>
        HancomExts.Concat(WordExts).Concat(ExcelExts).Concat(PowerPointExts).Concat(ImageExts).Append(".pdf");
}
