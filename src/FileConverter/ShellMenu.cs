using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FileConverter;

/// <summary>
/// 탐색기에 확장자별 변환·PDF·이미지 하위 메뉴를 등록한다.
/// "Extended" 값을 주면 Shift를 누른 채 우클릭할 때만 나타난다.
/// HKCU(현재 사용자)에만 쓰므로 관리자 권한이 필요 없고, 무설치판에서도 그대로 쓸 수 있다.
/// </summary>
public static partial class ShellMenu
{
    private const string MenuKey = "FileConverter";
    private const string ClassesRoot = @"Software\Classes\SystemFileAssociations";

    public static void Register(string exePath)
    {
        Unregister();
        foreach (var ext in Verbs.AllExtensions)
        {
            if (!OfficeHost.IsInstalled(Verbs.EngineFor(ext))) continue;
            var verbs = Verbs.ForExtension(ext).Where(v => !Extra.Current.Hidden.Contains(v.Id)).OrderByDescending(v => Extra.Current.Stars.Contains(v.Id)).ToArray();
            if (verbs.Length == 0) continue;

            foreach (var group in verbs.GroupBy(v => Verbs.Group(v, ext)))
            {
                var key = group.Key switch
                {
                    "PDF 도구" => MenuKey + ".Pdf",
                    "이미지 도구" => MenuKey + ".Image",
                    "업무 도구" => MenuKey + ".Work",
                    "나만의 작업" => MenuKey + ".Custom",
                    _ => MenuKey,
                };
                var items = group.ToArray();
                using var menu = Registry.CurrentUser.CreateSubKey($@"{ClassesRoot}\{ext}\shell\{key}");
                menu.SetValue("MUIVerb", group.Key);
                menu.SetValue("Icon", $"\"{exePath}\",0");
                menu.SetValue("Extended", "");     // Shift+우클릭에서만 표시
                menu.SetValue("SubCommands", "");  // 아래 shell 키를 하위 메뉴로 사용
                menu.SetValue("MultiSelectModel", "Player"); // 15개 넘게 선택해도 메뉴가 사라지지 않게

                for (var i = 0; i < items.Length; i++)
                {
                    var verb = items[i];
                    using var item = menu.CreateSubKey($@"shell\{i:D2}_{verb.Id}");
                    item.SetValue("MUIVerb", verb.Label);
                    item.SetValue("MultiSelectModel", verb == Verbs.Edit || verb == Verbs.Extract ? "Single" : "Player");
                    using var command = item.CreateSubKey("command");
                    command.SetValue("", $"\"{exePath}\" convert {verb.Id} \"%1\"");
                }
            }
        }
        using var state = Registry.CurrentUser.CreateSubKey(Preferences.Key);
        state.SetValue("MenuExe", exePath);
        NotifyShell();
    }

    public static void Unregister()
    {
        foreach (var ext in Verbs.AllExtensions)
        foreach (var key in new[] { MenuKey, MenuKey + ".Pdf", MenuKey + ".Image", MenuKey + ".Work", MenuKey + ".Custom" })
            Registry.CurrentUser.DeleteSubKeyTree($@"{ClassesRoot}\{ext}\shell\{key}", throwOnMissingSubKey: false);
        using var state = Registry.CurrentUser.OpenSubKey(Preferences.Key, true);
        state?.DeleteValue("MenuExe", false);
        NotifyShell();
    }

    /// <summary>등록된 메뉴가 가리키는 실행 파일 경로 (등록 안 됐으면 null).</summary>
    public static string? RegisteredExePath()
    {
        using var state = Registry.CurrentUser.OpenSubKey(Preferences.Key);
        if (state?.GetValue("MenuExe") is string path) return path;
        using var key = Registry.CurrentUser.OpenSubKey($@"{ClassesRoot}\.pdf\shell\{MenuKey}\shell\00_png\command");
        var command = key?.GetValue("") as string;
        if (command == null) return null;
        var end = command.IndexOf('"', 1);
        return end > 1 ? command[1..end] : null;
    }

    /// <summary>탐색기에 연결 정보가 바뀌었다고 알려 메뉴를 바로 갱신하게 한다.</summary>
    private static void NotifyShell() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero);

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
