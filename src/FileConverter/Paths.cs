using System.Runtime.InteropServices;

namespace FileConverter;

public static partial class Paths
{
    /// <summary>같은 이름의 파일이 있으면 "이름 (2).확장자" 식으로 비어 있는 이름을 찾는다. 원본을 덮어쓰지 않기 위함.</summary>
    public static string Unique(string dir, string name, string ext)
    {
        var path = Path.Combine(dir, name + ext);
        for (var n = 2; File.Exists(path) || Directory.Exists(path); n++)
            path = Path.Combine(dir, $"{name} ({n}){ext}");
        return path;
    }

    public static string UniqueDirectory(string parent, string name)
    {
        var path = Unique(parent, name, "");
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>탐색기와 같은 순서(파일1, 파일2, 파일10)로 정렬한다.</summary>
    public static List<string> NaturalSort(IEnumerable<string> paths) =>
        paths.OrderBy(p => Path.GetFileName(p), Comparer<string>.Create(StrCmpLogicalW)).ToList();

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int StrCmpLogicalW(string a, string b);
}
