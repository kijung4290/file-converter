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
            Text = "• Shift를 누른 채 파일을 끌어다 놓으면 변환할 형식이 펼쳐집니다. 결과는 놓은 폴더에 저장됩니다.\n" +
                   "• Shift + 마우스 오른쪽 클릭 → [파일 변환]으로 같은 폴더에 바로 변환할 수도 있습니다.\n" +
                   "원본 파일은 어느 쪽이든 그대로 남습니다.",
            TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 16), Foreground = Brushes.DimGray,
        });
        panel.Children.Add(_status);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 18) };
        buttons.Children.Add(_register);
        buttons.Children.Add(_unregister);
        panel.Children.Add(buttons);

        panel.Children.Add(new TextBlock { Text = "설정", FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 6) });
        var autostart = new CheckBox
        {
            Content = "윈도우 시작 시 자동 실행 (Shift+끌어다 놓기 변환을 쓰려면 켜 두세요)",
            IsChecked = Agent.AgentHost.IsAutostartEnabled(), Margin = new(0, 2, 0, 6),
        };
        // Click은 마우스·키보드에서만 오므로, 화면 읽기 프로그램 등으로 바꿔도 반영되게 Checked/Unchecked를 쓴다.
        RoutedEventHandler applyAutostart = (_, _) => { Agent.AgentHost.SetAutostart(autostart.IsChecked == true, _exePath); Refresh(); };
        autostart.Checked += applyAutostart;
        autostart.Unchecked += applyAutostart;
        var autoUpdate = new CheckBox { Content = "새 버전 자동 확인 (하루 두 번, 새 버전이 있으면 알려 줍니다)", IsChecked = Settings.AutoUpdate, Margin = new(0, 0, 0, 8) };
        RoutedEventHandler applyAutoUpdate = (_, _) => Settings.AutoUpdate = autoUpdate.IsChecked == true;
        autoUpdate.Checked += applyAutoUpdate;
        autoUpdate.Unchecked += applyAutoUpdate;
        panel.Children.Add(autostart);
        panel.Children.Add(autoUpdate);

        var updateRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 18) };
        var checkUpdate = new Button { Content = "지금 업데이트 확인", Padding = new(12, 5, 12, 5) };
        var version = new TextBlock { Text = $"현재 버전 {Updater.Current}", VerticalAlignment = VerticalAlignment.Center, Margin = new(12, 0, 0, 0), Foreground = Brushes.Gray };
        checkUpdate.Click += async (_, _) => await CheckUpdateAsync(checkUpdate, version);
        updateRow.Children.Add(checkUpdate);
        updateRow.Children.Add(version);
        panel.Children.Add(updateRow);

        panel.Children.Add(new TextBlock { Text = "변환 엔진", FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 6) });
        panel.Children.Add(new TextBlock { Text = EngineSummary(), LineHeight = 22 });

        if (HancomNeedsSecurityModule())
            panel.Children.Add(new TextBlock
            {
                Text = "※ 한글 보안 승인 모듈이 등록되지 않아 한글 파일을 변환할 때마다 \"접근 허용\" 창이 뜹니다. 없애는 방법은 README를 참고하세요.",
                TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Chocolate, Margin = new(0, 12, 0, 0),
            });

        Content = panel;

        _register.Click += (_, _) => { ShellMenu.Register(_exePath); Agent.AgentHost.Disable(); Agent.AgentHost.Enable(_exePath); Refresh(); };
        _unregister.Click += (_, _) => { ShellMenu.Unregister(); Agent.AgentHost.Disable(); Refresh(); };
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
            _status.Text = "● 탐색기 메뉴가 등록되어 있습니다.\n" + (Agent.AgentHost.IsRunning()
                ? "● Shift+끌어다 놓기 변환이 켜져 있습니다."
                : "● Shift+끌어다 놓기 변환이 꺼져 있습니다. [다시 등록]을 누르면 켜집니다.");
            _status.Foreground = Brushes.SeaGreen;
            _register.Content = "다시 등록";
        }
        _unregister.IsEnabled = registered != null;
    }

    private async Task CheckUpdateAsync(Button button, TextBlock version)
    {
        button.IsEnabled = false;
        version.Text = "확인하는 중…";
        try
        {
            var release = await Updater.CheckAsync();
            version.Text = release == null ? $"최신 버전({Updater.Current})입니다." : $"현재 버전 {Updater.Current} → 새 버전 {release.Version}";
            if (release != null)
            {
                var window = new UpdateWindow(release) { Owner = this };
                window.Installed += Close;
                window.Show();
            }
        }
        catch
        {
            version.Text = "확인하지 못했습니다. 인터넷 연결을 확인해 주세요.";
        }
        finally { button.IsEnabled = true; }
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
