using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace FileConverter.Agent;

/// <summary>
/// 화면의 한 지점이 어느 폴더인지 알아낸다.
/// 폴더 아이콘 위 → 그 폴더, 탐색기 창의 빈 곳 → 그 창이 보여주는 폴더, 바탕화면 → 바탕화면 폴더.
/// </summary>
internal static class DropLocator
{
    /// <summary>진단용: 설정하면 판단 과정을 알려 준다 (FileConverter.exe locate X Y).</summary>
    public static Action<string>? Trace;

    public static string? FolderAt(Native.POINT pt)
    {
        var hit = Native.WindowFromPoint(pt);
        if (hit == 0) return null;
        var root = Native.GetAncestor(hit, Native.GA_ROOT);
        Trace?.Invoke($"hit={hit} {Native.ClassName(hit)} root={root} {Native.ClassName(root)}");

        try
        {
            switch (Native.ClassName(root))
            {
                case "Progman" or "WorkerW":
                    var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    var common = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                    return FolderItemAt(pt, desktop, common) ?? desktop;

                case "CabinetWClass":
                    var current = ExplorerFolder(root, hit);
                    return current == null ? null : FolderItemAt(pt, current) ?? current;
            }
        }
        catch (Exception e) { AgentHost.Log($"폴더 찾기 실패 ({pt.X},{pt.Y}): {e}"); }
        return null;
    }

    /// <summary>탐색기 창이 지금 보여주는 폴더. 윈도우 11 탭이 여러 개면 놓은 지점이 속한 탭을 고른다.</summary>
    private static string? ExplorerFolder(nint root, nint hit)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        dynamic windows = shell.Windows();
        string? visible = null;
        for (var i = 0; i < (int)windows.Count; i++)
        {
            try
            {
                if (windows.Item(i) is not object item) continue;
                dynamic window = item;
                if ((nint)Convert.ToInt64(window.HWND) != root) continue;
                string path = window.Document.Folder.Self.Path;
                Trace?.Invoke($"창 {root}: {path}");
                if (!Directory.Exists(path)) continue; // "내 PC" 같은 가상 폴더

                nint tab = TabWindow(window);
                Trace?.Invoke($"탭 {tab} visible={Native.IsWindowVisible(tab)} child={Native.IsChild(tab, hit)}");
                if (tab != 0 && (tab == hit || Native.IsChild(tab, hit))) return path;
                if (tab == 0 || Native.IsWindowVisible(tab)) visible ??= path;
            }
            catch (Exception e) { AgentHost.Log($"탐색기 창 확인 실패: {e.GetType().Name}: {e.Message}"); }
        }
        return visible;
    }

    /// <summary>탐색기 탭 하나의 창 핸들 (ShellTabWindowClass).</summary>
    private static nint TabWindow(object window)
    {
        try
        {
            var service = (IServiceProvider)window;
            var sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); // SID_STopLevelBrowser
            var iid = typeof(IShellBrowser).GUID;
            if (service.QueryService(ref sid, ref iid, out var browser) != 0) return 0;
            return ((IShellBrowser)browser).GetWindow(out var hwnd) == 0 ? hwnd : 0;
        }
        catch { return 0; }
    }

    /// <summary>놓은 지점에 폴더 아이콘이 있으면 그 폴더 경로.</summary>
    private static string? FolderItemAt(Native.POINT pt, params string[] parents)
    {
        var element = AutomationElement.FromPoint(new System.Windows.Point(pt.X, pt.Y));
        for (var depth = 0; element != null && depth < 5; depth++)
        {
            var type = element.Current.ControlType;
            if (type == ControlType.ListItem || type == ControlType.DataItem)
            {
                var name = element.Current.Name;
                if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                return parents.Select(p => Path.Combine(p, name)).FirstOrDefault(Directory.Exists);
            }
            if (type == ControlType.List || type == ControlType.Pane || type == ControlType.Window) return null;
            element = TreeWalker.ControlViewWalker.GetParent(element);
        }
        return null;
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        [PreserveSig] int QueryService(ref Guid service, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    /// <summary>IShellBrowser의 첫 메서드(IOleWindow.GetWindow)만 쓴다.</summary>
    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        [PreserveSig] int GetWindow(out nint hwnd);
    }
}
