using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FileConverter;

/// <summary>새 버전 안내와 업데이트 진행을 보여주는 작은 창.</summary>
internal sealed class UpdateWindow : Window
{
    private readonly Updater.Release _release;
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new(0, 8, 0, 18) };
    private readonly Button _update = new() { Content = "지금 업데이트", Padding = new(16, 7, 16, 7), IsDefault = true };
    private readonly Button _later = new() { Content = "나중에", Padding = new(16, 7, 16, 7), Margin = new(8, 0, 0, 0), IsCancel = true };

    /// <summary>업데이트를 시작해 새 프로그램이 실행되면 호출된다. 호출한 쪽은 종료해야 한다.</summary>
    public event Action? Installed;

    public UpdateWindow(Updater.Release release)
    {
        _release = release;
        Title = "파일 변환기 업데이트";
        Width = 440;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        FontFamily = new FontFamily("Malgun Gothic");

        _message.Text = $"지금 버전은 {Updater.Current}입니다. 업데이트해도 설정과 변환한 파일은 그대로 남습니다.";
        var notes = new TextBlock { Margin = new(0, 0, 0, 16) };
        var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("바뀐 내용 보기"));
        link.Click += (_, _) => Process.Start(new ProcessStartInfo(release.PageUrl) { UseShellExecute = true });
        notes.Inlines.Add(link);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(_update);
        buttons.Children.Add(_later);

        var panel = new StackPanel { Margin = new(24, 20, 24, 20) };
        panel.Children.Add(new TextBlock { Text = $"새 버전 {release.Version}이 나왔습니다", FontSize = 17, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(_message);
        panel.Children.Add(notes);
        panel.Children.Add(buttons);
        Content = panel;

        _later.Click += (_, _) => Close();
        _update.Click += async (_, _) => await InstallAsync();
    }

    private async Task InstallAsync()
    {
        _update.IsEnabled = _later.IsEnabled = false;
        try
        {
            await Updater.InstallAsync(_release, new Progress<string>(text => _message.Text = text));
            Installed?.Invoke();
            Close();
        }
        catch (Exception e)
        {
            _message.Text = "업데이트하지 못했습니다. " + e.Message;
            _message.Foreground = Brushes.Firebrick;
            _later.Content = "닫기";
            _later.IsEnabled = true;
        }
    }
}
