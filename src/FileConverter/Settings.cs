using Microsoft.Win32;

namespace FileConverter;

/// <summary>사용자 설정 (HKCU\Software\FileConverter). 설치형·무설치형이 같은 곳을 쓴다.</summary>
internal static class Settings
{
    private const string KeyPath = @"Software\FileConverter";

    /// <summary>윈도우에 로그인할 때 Shift+끌기 변환 프로그램을 자동으로 실행할지.</summary>
    public static bool Autostart
    {
        get => Get(nameof(Autostart), true);
        set => Set(nameof(Autostart), value);
    }

    /// <summary>새 버전이 나왔는지 하루에 한 번 확인할지.</summary>
    public static bool AutoUpdate
    {
        get => Get(nameof(AutoUpdate), true);
        set => Set(nameof(AutoUpdate), value);
    }

    /// <summary>프로그램을 제거할 때 설정도 함께 지운다.</summary>
    public static void Clear() => Registry.CurrentUser.DeleteSubKeyTree(KeyPath, throwOnMissingSubKey: false);

    private static bool Get(string name, bool fallback)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(name) is int value ? value != 0 : fallback;
    }

    private static void Set(string name, bool value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        key.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord);
    }
}
