using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FileConverter.Agent;

/// <summary>
/// 전역 마우스 훅으로 "탐색기에서 Shift를 누른 채 끌기"를 감지해 받는 창(DropOverlay)을 커서 밑에 붙인다.
/// 훅 콜백이 늦으면 모든 마우스 입력이 함께 느려지므로, 전용 스레드에서 돌리고 무거운 일은 하지 않는다.
/// </summary>
internal sealed unsafe class MouseHook : IDisposable
{
    private static MouseHook? s_current;

    private readonly DropOverlay _overlay;
    private readonly Thread _thread;
    private readonly int _dragX = Native.GetSystemMetrics(Native.SM_CXDRAG);
    private readonly int _dragY = Native.GetSystemMetrics(Native.SM_CYDRAG);
    private readonly Dictionary<uint, bool> _explorerPids = [];
    private uint _threadId;
    private nint _hook;

    private bool _pressed, _dragging, _fromExplorer;
    private Native.POINT _down;

    /// <summary>아무 마우스 버튼이나 눌렸을 때 (훅 스레드에서 호출됨). 변환 메뉴 바깥 클릭 감지용.</summary>
    public event Action<Native.POINT>? MouseDown;

    public MouseHook(DropOverlay overlay)
    {
        _overlay = overlay;
        _thread = new Thread(Loop) { IsBackground = true, Name = "MouseHook" };
    }

    public void Start()
    {
        s_current = this;
        _thread.Start();
    }

    private void Loop()
    {
        _threadId = Native.GetCurrentThreadId();
        _hook = Native.SetWindowsHookExW(Native.WH_MOUSE_LL, &HookProc, Native.GetModuleHandleW(null), 0);
        while (Native.GetMessageW(out _, 0, 0, 0) > 0) { }
        Native.UnhookWindowsHookEx(_hook);
    }

    [UnmanagedCallersOnly]
    private static nint HookProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0 && s_current is { } hook)
        {
            try { hook.OnMouse((int)wParam, ((Native.MSLLHOOKSTRUCT*)lParam)->pt); }
            catch { /* 훅에서 예외가 나면 입력 전체가 막히므로 삼킨다 */ }
        }
        return Native.CallNextHookEx(0, code, wParam, lParam);
    }

    private void OnMouse(int message, Native.POINT pt)
    {
        switch (message)
        {
            case Native.WM_LBUTTONDOWN:
                _pressed = true;
                _dragging = false;
                _down = pt;
                _overlay.ResetForNewDrag();
                MouseDown?.Invoke(pt);
                break;

            case Native.WM_RBUTTONDOWN or Native.WM_MBUTTONDOWN:
                MouseDown?.Invoke(pt);
                break;

            case Native.WM_MOUSEMOVE when _pressed:
                if (!_dragging)
                {
                    if (Math.Abs(pt.X - _down.X) < _dragX && Math.Abs(pt.Y - _down.Y) < _dragY) return;
                    _dragging = true;
                    var source = Native.WindowFromPoint(_down);
                    _fromExplorer = IsExplorerItemView(source);
                    AgentHost.Tracer?.Invoke($"끌기 시작: {Native.ClassName(source)} 탐색기={_fromExplorer} shift={Native.IsShiftDown()}");
                }
                if (!_fromExplorer) return;
                // Shift를 떼면 받는 창을 치워서 원래의 Shift 이동이 그대로 동작하게 한다.
                if (Native.IsShiftDown()) _overlay.FollowCursor(pt);
                else _overlay.HideNow();
                break;

            case Native.WM_LBUTTONUP:
                _pressed = false;
                if (_dragging && _fromExplorer) _overlay.EndDrag();
                _dragging = false;
                break;
        }
    }

    /// <summary>탐색기의 파일 목록·바탕화면·폴더 트리에서 시작한 끌기인지 확인한다.</summary>
    private bool IsExplorerItemView(nint hwnd)
    {
        if (hwnd == 0) return false;
        if (Native.ClassName(hwnd) is not ("DirectUIHWND" or "SysListView32" or "SysTreeView32")) return false;
        Native.GetWindowThreadProcessId(hwnd, out var pid);
        if (!_explorerPids.TryGetValue(pid, out var isExplorer))
        {
            try
            {
                using var process = Process.GetProcessById((int)pid);
                isExplorer = process.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase);
            }
            catch { isExplorer = false; }
            _explorerPids[pid] = isExplorer;
        }
        return isExplorer;
    }

    public void Dispose()
    {
        if (_threadId != 0) Native.PostThreadMessageW(_threadId, Native.WM_QUIT, 0, 0);
        s_current = null;
    }
}
