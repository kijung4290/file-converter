using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ComIDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace FileConverter.Agent;

/// <summary>
/// Shift+끌기 중에 커서 밑을 따라다니는, 거의 투명한 작은 "받는 창".
/// 파일이 탐색기 대신 여기에 떨어지므로 원본은 이동하지 않고, 끌어온 파일 목록을 정확히 받을 수 있다.
/// 위치·표시는 훅 스레드에서 비동기 SetWindowPos로 바꿔 마우스 입력을 지연시키지 않는다.
/// </summary>
internal sealed class DropOverlay : Window
{
    private const int SizePx = 220; // 빠르게 움직여도 커서가 창 밖으로 벗어나지 않을 만큼

    private nint _hwnd;
    private volatile bool _shown;
    private volatile bool _suppressed; // 변환할 수 없는 파일이면 이번 끌기에서는 끼어들지 않는다
    private volatile bool _dropped;
    private readonly IDropTargetHelper? _dragImage = CreateDragImageHelper();

    /// <summary>파일을 놓았을 때 (UI 스레드). 놓은 화면 좌표(물리 픽셀)를 함께 넘긴다.</summary>
    public event Action<string[], Native.POINT>? FilesDropped;

    public DropOverlay()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        // 완전히 투명하면 마우스가 통과해 버려 놓기를 받을 수 없으므로 1/255만 불투명하게 한다.
        Background = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255));
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        AllowDrop = true;
        Left = -32000;
        Top = -32000;
        Width = SizePx;
        Height = SizePx;

        var badge = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(9, 3, 10, 4),
            Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.35 },
            Child = new TextBlock
            {
                Text = "⇄ 놓으면 변환",
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Malgun Gothic"),
            },
        };
        var canvas = new Canvas();
        canvas.Children.Add(badge);
        // 커서는 창 가운데에 있으므로 배지는 커서 오른쪽 아래에 둔다.
        canvas.SizeChanged += (_, e) =>
        {
            Canvas.SetLeft(badge, e.NewSize.Width / 2 + 22);
            Canvas.SetTop(badge, e.NewSize.Height / 2 + 22);
        };
        Content = canvas;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.MakeNoActivateToolWindow(_hwnd);
        };
        DragEnter += OnDragEnter;
        DragOver += OnDragOver;
        DragLeave += (_, _) => _dragImage?.DragLeave();
        Drop += OnDrop;
    }

    /// <summary>화면 밖에서 한 번 띄워 창을 만들어 두고 숨긴다. 이후로는 SetWindowPos로만 보이고 숨긴다.</summary>
    public void Initialize()
    {
        Show();
        Native.SetWindowPos(_hwnd, 0, 0, 0, 0, 0,
            Native.SWP_HIDEWINDOW | Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    }

    // ── 훅 스레드에서 호출 ─────────────────────────────────

    public void ResetForNewDrag()
    {
        _suppressed = false;
        _dropped = false;
    }

    public void FollowCursor(Native.POINT pt)
    {
        if (_suppressed || _hwnd == 0) return;
        _shown = true;
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, pt.X - SizePx / 2, pt.Y - SizePx / 2, SizePx, SizePx,
            Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_ASYNCWINDOWPOS);
    }

    /// <param name="force">이미 숨긴 것으로 알고 있어도 다시 숨긴다 (훅이 미리 보낸 "보이기" 요청이 뒤늦게 처리될 수 있음)</param>
    public void HideNow(bool force = false)
    {
        if ((!_shown && !force) || _hwnd == 0) return;
        _shown = false;
        Native.SetWindowPos(_hwnd, 0, 0, 0, 0, 0,
            Native.SWP_HIDEWINDOW | Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_ASYNCWINDOWPOS);
    }

    /// <summary>
    /// 마우스 버튼을 뗐을 때. 훅은 탐색기보다 먼저 이 사실을 알기 때문에 바로 숨기면 놓기를 못 받을 수 있다.
    /// 잠시 기다렸다가, 그동안 놓기가 없었으면(일반 끌기였으면) 숨긴다.
    /// </summary>
    public void EndDrag()
    {
        if (!_shown) return;
        Dispatcher.BeginInvoke(async () =>
        {
            await Task.Delay(400);
            if (!_dropped) HideNow();
        });
    }

    // ── 놓기 처리 (UI 스레드) ───────────────────────────────

    private static string[]? Files(DragEventArgs e) =>
        e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        var files = Files(e);
        AgentHost.Tracer?.Invoke($"DragEnter: 파일 {files?.Length ?? 0}개, 허용 {e.AllowedEffects}");
        if (files == null || Verbs.ForFiles(files).Count == 0)
        {
            // 변환할 수 없는 파일 → 바로 비켜서 원래 동작(이동)이 일어나게 한다.
            _suppressed = true;
            HideNow(force: true);
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        SetEffect(e);
        _dragImage?.DragEnter(_hwnd, (ComIDataObject)e.Data, CursorPoint(), (int)e.Effects);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (_suppressed)
        {
            HideNow(force: true);
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        SetEffect(e);
        _dragImage?.DragOver(CursorPoint(), (int)e.Effects);
    }

    /// <summary>
    /// 항상 "복사"로 응답한다. "이동"으로 응답하면 탐색기가 원본을 지울 수 있다.
    /// </summary>
    private static void SetEffect(DragEventArgs e)
    {
        e.Effects = e.AllowedEffects.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        var point = CursorPoint();
        AgentHost.Tracer?.Invoke($"Drop ({point.X},{point.Y})");
        _dragImage?.Drop((ComIDataObject)e.Data, point, (int)DragDropEffects.Copy);
        var files = Files(e);
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        _dropped = true;
        HideNow();
        // 탐색기는 Drop이 끝날 때까지 기다리므로 메뉴는 다음 차례에 띄운다.
        if (files != null) Dispatcher.BeginInvoke(() => FilesDropped?.Invoke(files, point));
    }

    private static Native.POINT CursorPoint()
    {
        Native.GetCursorPos(out var pt);
        return pt;
    }

    // ── 끌고 있는 파일의 미리보기 그림을 그대로 보여주기 위한 셸 도우미 ──

    private static IDropTargetHelper? CreateDragImageHelper()
    {
        try { return (IDropTargetHelper)new DragDropHelper(); }
        catch { return null; }
    }

    [ComImport, Guid("4657278A-411B-11D2-839A-00C04FD918D0")]
    private class DragDropHelper;

    [ComImport, Guid("4657278B-411B-11D2-839A-00C04FD918D0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDropTargetHelper
    {
        void DragEnter(nint hwndTarget, ComIDataObject dataObject, in Native.POINT pt, int effect);
        void DragLeave();
        void DragOver(in Native.POINT pt, int effect);
        void Drop(ComIDataObject dataObject, in Native.POINT pt, int effect);
        void Show([MarshalAs(UnmanagedType.Bool)] bool show);
    }
}
