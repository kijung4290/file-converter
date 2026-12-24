using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace FileConverter.Agent;

/// <summary>
/// 파일을 놓은 자리에 펼쳐지는 변환 형식 목록.
/// 상주 프로그램은 포커스를 가져올 수 없으므로(윈도우 정책) 포커스 없이 동작하는 창으로 만들고,
/// 바깥을 누르면 닫는다(MouseHook이 알려 줌).
/// </summary>
internal sealed class ConvertMenu : Window
{
    private static readonly Brush HoverBrush = new SolidColorBrush(Color.FromRgb(220, 233, 254));
    private static readonly Brush AccentBrush = new SolidColorBrush(Color.FromRgb(32, 99, 199));
    private readonly Native.POINT _anchor;
    private nint _hwnd;

    public event Action<Verb>? Chosen;

    public ConvertMenu(IReadOnlyList<Verb> verbs, int fileCount, string? targetFolder, Native.POINT anchor)
    {
        _anchor = anchor;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = new FontFamily("Pretendard, Malgun Gothic");
        Left = -32000;
        Top = -32000;

        var list = new StackPanel { MinWidth = 210 };
        list.Children.Add(new TextBlock
        {
            Text = fileCount == 1 ? "변환할 형식" : $"파일 {fileCount}개 변환",
            FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(12, 8, 12, 2),
        });
        list.Children.Add(new TextBlock
        {
            Text = "저장: " + (targetFolder == null ? "원본과 같은 폴더" : FolderDisplayName(targetFolder)),
            Foreground = Brushes.DimGray, FontSize = 12, Margin = new Thickness(12, 0, 12, 6),
            TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260, ToolTip = targetFolder,
        });

        foreach (var verb in verbs)
            list.Children.Add(Item(Verbs.ShortLabel(verb), bold: !verb.Batch && verb != Verbs.SplitPdf, () => Choose(verb)));
        list.Children.Add(new Separator { Margin = new Thickness(8, 3, 8, 3) });
        list.Children.Add(Item("취소", bold: false, Close));

        Content = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 249, 251)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 223, 228)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(4),
            Margin = new Thickness(10), // 그림자 자리
            Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.22 },
            Child = list,
        };

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.MakeNoActivateToolWindow(_hwnd);
        };
        ContentRendered += (_, _) => PlaceAtAnchor();
    }

    private static string FolderDisplayName(string path) =>
        Path.GetFileName(Path.TrimEndingDirectorySeparator(path)) is { Length: > 0 } name ? name : path;

    private static Border Item(string text, bool bold, Action onClick)
    {
        var item = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 6, 12, 6),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = new TextBlock { Text = text, FontSize = 13, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal },
        };
        item.MouseEnter += (_, _) => { item.Background = HoverBrush; ((TextBlock)item.Child).Foreground = AccentBrush; };
        item.MouseLeave += (_, _) => { item.Background = Brushes.Transparent; ((TextBlock)item.Child).Foreground = Brushes.Black; };
        item.MouseLeftButtonUp += (_, _) => onClick();
        return item;
    }

    private void Choose(Verb verb)
    {
        Close();
        Chosen?.Invoke(verb);
    }

    /// <summary>커서 오른쪽 아래에 띄우되, 화면 밖으로 나가면 안쪽으로 당긴다 (물리 픽셀 기준).</summary>
    private void PlaceAtAnchor()
    {
        Native.GetWindowRect(_hwnd, out var rect);
        int w = rect.Right - rect.Left, h = rect.Bottom - rect.Top;
        var work = Native.WorkAreaAt(_anchor);
        var x = Math.Clamp(_anchor.X - 8, work.Left, Math.Max(work.Left, work.Right - w));
        var y = Math.Clamp(_anchor.Y - 8, work.Top, Math.Max(work.Top, work.Bottom - h));
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
    }

    /// <summary>메뉴 바깥을 누르면 닫는다 (UI 스레드에서 호출).</summary>
    public void CloseIfOutside(Native.POINT pt)
    {
        if (_hwnd == 0 || !IsLoaded) return;
        Native.GetWindowRect(_hwnd, out var r);
        if (pt.X < r.Left || pt.X >= r.Right || pt.Y < r.Top || pt.Y >= r.Bottom) Close();
    }
}
