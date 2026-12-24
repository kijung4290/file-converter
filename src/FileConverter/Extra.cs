using Microsoft.Win32;
using System.Text.Json;

namespace FileConverter;

internal record JobOptions
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "사진";
    public int Width { get; set; }
    public int KB { get; set; }
    public bool Mosaic { get; set; }
    public int Sheet { get; set; }
    public string Layout { get; set; } = "격자";
    public string Mark { get; set; } = "";
    public bool Blank { get; set; }
    public bool Orient { get; set; }
    public bool Search { get; set; }
    public string Prefix { get; set; } = "";
    public string Suffix { get; set; } = "";
    public string Find { get; set; } = "";
    public string Replace { get; set; } = "";
    public bool Number { get; set; }
    public bool Date { get; set; }
    public int MB { get; set; }
}

internal sealed class Preferences
{
    internal const string Key = @"Software\FileConverter";
    public HashSet<string> Stars { get; set; } = [];
    public HashSet<string> Hidden { get; set; } = [];
    public Dictionary<string, JobOptions> Recipes { get; set; } = new();

    public static Preferences Load()
    {
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        if (k?.GetValue("Tools") is not string s) return new();
        try { return JsonSerializer.Deserialize<Preferences>(s) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public void Save()
    {
        using var k = Registry.CurrentUser.CreateSubKey(Key);
        k.SetValue("Tools", JsonSerializer.Serialize(this));
        Extra.Current = this;
        var path = ShellMenu.RegisteredExePath();
        if (string.Equals(path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
            ShellMenu.Register(path!);
    }
}

internal static class Extra
{
    public static Preferences Current = Preferences.Load();
    public static readonly string[] Groups = ["파일 변환", "PDF 도구", "이미지 도구", "업무 도구", "나만의 작업"];
    public static readonly Verb[] Images = [new("resize", "가로 크기 변경"), new("small", "JPG 용량 압축"),
        new("mosaic", "얼굴 모자이크"), new("strip", "촬영 정보 삭제"), new("collage", "이미지 합치기", true)];
    public static readonly Verb[] Pdfs = [new("blank", "빈 페이지 제거"), new("orient", "자동 방향 교정"),
        new("search", "검색 가능한 PDF"), new("mark", "워터마크")];
    public static readonly Verb Sheet = new("sheet", "사진대지 PDF");
    public static readonly Verb Rename = new("rename", "파일명 일괄 변경");
    public static readonly Verb Excel = new("list", "파일 목록 엑셀 저장");
    public static readonly Verb[] Builtins = [.. Images, .. Pdfs, Sheet, Rename, Excel];
    public static IEnumerable<Verb> Recipes => Current.Recipes.Select(k => new Verb(k.Key, k.Value.Name));
    public static bool Custom(Verb v) => v.Id.StartsWith("recipe-");
    public static bool Handles(Verb v) => Builtins.Contains(v) || Custom(v);
    public static IEnumerable<Verb> For(string ext)
    {
        bool image = Verbs.ImageExts.Contains(ext);
        if (image) { foreach (var v in Images) yield return v; yield return Sheet; }
        if (ext == ".pdf") foreach (var v in Pdfs) yield return v;
        yield return Rename;
        yield return Excel;
        foreach (var v in Recipes)
        {
            var kind = Current.Recipes[v.Id].Kind;
            if (kind == "사진" ? image : kind == "PDF" ? ext == ".pdf" :
                ext == ".pdf" || Verbs.BaseFor(ext).Contains(Verbs.Pdf)) yield return v;
        }
    }
}