using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace FileConverter;

/// <summary>프로그램을 직접 실행했을 때 뜨는 창. 탐색기 메뉴를 등록·해제한다 (무설치판에서 주로 사용).</summary>
public sealed class HomeWindow : Window
{
    private readonly string _exePath;
    private readonly TextBlock _status = new() { Margin = new(0, 0, 0, 12), TextWrapping = TextWrapping.Wrap };
    private readonly Button _register = new() { Padding = new(16, 7, 16, 7) };
    private readonly Button _unregister = new() { Content = "메뉴 해제", Padding = new(16, 7, 16, 7), Margin = new(8, 0, 0, 0) };

    public HomeWindow(string exePath)
    {
        _exePath = exePath;
        Title = "파일 변환기";
        Width = 540;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Malgun Gothic");

        var panel = new StackPanel { Margin = new(24) };
        panel.Children.Add(new TextBlock { Text = "파일 변환기", FontSize = 20, FontWeight = FontWeights.Bold });
        panel.Children.Add(new TextBlock
        {
            Text = "파일을 Shift + 마우스 오른쪽 클릭 → [파일 변환]에서 원하는 형식을 고르세요.\n결과 파일은 원본과 같은 폴더에 만들어지고, 원본은 그대로 남습니다.",
            TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 16), Foreground = Brushes.DimGray,
        });
        panel.Children.Add(_status);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 18) };
        buttons.Children.Add(_register);
        buttons.Children.Add(_unregister);
        panel.Children.Add(buttons);

        panel.Children.Add(new TextBlock { Text = "변환 엔진", FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 6) });
        panel.Children.Add(new TextBlock { Text = EngineSummary(), LineHeight = 22 });

        if (HancomNeedsSecurityModule())
            panel.Children.Add(new TextBlock
            {
                Text = "※ 한글 보안 승인 모듈이 등록되지 않아 한글 파일을 변환할 때마다 \"접근 허용\" 창이 뜹니다. 없애는 방법은 README를 참고하세요.",
                TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Chocolate, Margin = new(0, 12, 0, 0),
            });

        Content = panel;

        _register.Click += (_, _) => { ShellMenu.Register(_exePath); Refresh(); };
        _unregister.Click += (_, _) => { ShellMenu.Unregister(); Refresh(); };
        Refresh();
    }

    private void Refresh()
    {
        var registered = ShellMenu.RegisteredExePath();
        if (registered == null)
        {
            _status.Text = "● 탐색기 메뉴가 등록되어 있지 않습니다.";
            _status.Foreground = Brushes.Gray;
            _register.Content = "탐색기 메뉴 등록";
        }
        else if (!string.Equals(registered, _exePath, StringComparison.OrdinalIgnoreCase))
        {
            _status.Text = $"● 메뉴가 다른 위치의 프로그램으로 등록되어 있습니다.\n   {registered}\n   이 프로그램을 쓰려면 다시 등록하세요.";
            _status.Foreground = Brushes.Chocolate;
            _register.Content = "이 위치로 다시 등록";
        }
        else
        {
            _status.Text = "● 탐색기 메뉴가 등록되어 있습니다.";
            _status.Foreground = Brushes.SeaGreen;
            _register.Content = "다시 등록";
        }
        _unregister.IsEnabled = registered != null;
    }

    private static string EngineSummary()
    {
        string Line(Engine e, string name, string formats) =>
            $"{(OfficeHost.IsInstalled(e) ? "✔" : "✖")}  {name} — {formats}";
        return string.Join("\n",
            Line(Engine.Builtin, "내장", "PDF→이미지·합치기·나누기, 이미지↔PDF/PNG/JPG"),
            Line(Engine.Hancom, "한글", "HWP·HWPX → PDF·이미지, HWP↔HWPX"),
            Line(Engine.Word, "Word", "DOC·DOCX·RTF·ODT → PDF·이미지, DOC→DOCX"),
            Line(Engine.Excel, "Excel", "XLS·XLSX·ODS → PDF, XLS→XLSX"),
            Line(Engine.PowerPoint, "PowerPoint", "PPT·PPTX·ODP → PDF·이미지, PPT→PPTX"));
    }

    private static bool HancomNeedsSecurityModule()
    {
        if (!OfficeHost.IsInstalled(Engine.Hancom)) return false;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\HNC\HwpAutomation\Modules");
        return key == null || key.ValueCount == 0;
    }
}
