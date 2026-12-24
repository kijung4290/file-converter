using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace FileConverter;

/// <summary>변환하는 동안 띄우는 작은 창. 모두 성공하면 잠시 뒤 저절로 닫히고, 실패가 있으면 내용을 보여준다.</summary>
public sealed class ProgressWindow : Window
{
    private readonly Verb _verb;
    private readonly List<string> _files;
    private readonly string? _outputDir;
    private readonly TextBlock _title = new() { FontSize = 15, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _detail = new() { Foreground = Brushes.DimGray, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(0, 6, 0, 10) };
    private readonly ProgressBar _bar = new() { Height = 6, IsIndeterminate = true };
    private readonly TextBox _errors = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 200, Margin = new(0, 12, 0, 0),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed,
        Foreground = Brushes.Firebrick, BorderBrush = Brushes.MistyRose,
    };
    private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 14, 0, 0), Visibility = Visibility.Collapsed };
    private readonly Button _openFolder;
    private string? _firstOutput;

    public ProgressWindow(Verb verb, List<string> files, string? outputDir = null)
    {
        _verb = verb;
        _files = files;
        _outputDir = outputDir;
        Title = "파일 변환기";
        Width = 440;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;

        _title.Text = $"{verb.Label} 중…";
        _openFolder = MakeButton("폴더 열기", OpenFolder);
        _buttons.Children.Add(_openFolder);
        _buttons.Children.Add(MakeButton("닫기", Close));

        Clay.Apply(this, _openFolder);
        _bar.Foreground = new SolidColorBrush(Color.FromRgb(42, 111, 224));
        var panel = new StackPanel { Margin = new(22, 20, 22, 20) };
        foreach (var child in new UIElement[] { _title, _detail, _bar, _errors, _buttons })
            panel.Children.Add(child);
        Content = Clay.Card(panel);

        Loaded += async (_, _) => await RunAsync();
    }

    private static Button MakeButton(string text, Action onClick)
    {
        var button = new Button { Content = text, Padding = new(14, 5, 14, 5), Margin = new(8, 0, 0, 0) };
        button.Click += (_, _) => onClick();
        return button;
    }

    private async Task RunAsync()
    {
        var result = await ConversionJob.RunOnStaThread(_verb, _files, _outputDir, (done, total, current) =>
            Dispatcher.BeginInvoke(() =>
            {
                _bar.IsIndeterminate = false;
                _bar.Maximum = total;
                _bar.Value = done;
                _detail.Text = current.Length > 0 ? $"({done + 1}/{total}) {current}" : "";
            }));

        _firstOutput = result.Outputs.FirstOrDefault();
        _bar.Value = _bar.Maximum;
        _buttons.Visibility = Visibility.Visible;
        _openFolder.IsEnabled = _firstOutput != null;

        if (result.Errors.Count == 0)
        {
            _title.Text = "변환을 마쳤습니다.";
            _detail.Text = result.Outputs.Count == 1
                ? Path.GetFileName(result.Outputs[0])
                : $"파일 {result.Outputs.Count}개를 만들었습니다.";
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            timer.Tick += (_, _) => { timer.Stop(); if (!IsMouseOver) Close(); };
            timer.Start();
        }
        else
        {
            _title.Text = result.Outputs.Count > 0 ? "일부 파일을 변환하지 못했습니다." : "변환하지 못했습니다.";
            _detail.Text = result.Outputs.Count > 0 ? $"성공 {result.Outputs.Count}개 · 실패 {result.Errors.Count}개" : "";
            _errors.Text = string.Join(Environment.NewLine, result.Errors);
            _errors.Visibility = Visibility.Visible;
            Activate();
        }
    }

    private void OpenFolder()
    {
        if (_firstOutput == null) return;
        Process.Start("explorer.exe", $"/select,\"{_firstOutput}\"");
        Close();
    }
}
