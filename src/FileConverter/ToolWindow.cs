using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace FileConverter;

internal sealed class ToolWindow : Window
{
    private readonly List<string> _files = [];
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, Margin = new(0, 6, 0, 12) };
    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal };
    private readonly UniformGrid _tools = new() { Columns = 2 };
    private readonly TextBlock _hint = new() { Margin = new(6, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
    private string _active = "파일 변환";

    internal static Window Open(Verb verb, List<string> files, string? folder = null) =>
        Verbs.Interactive(verb) ? new PdfWorkspace(verb, files, folder) : new ProgressWindow(verb, files, folder);

    internal static Button ActionButton(string label, Action click)
    {
        var b = new Button { Content = label, Padding = new(12, 7, 12, 7), Margin = new(4) };
        b.Click += (_, _) => click();
        return b;
    }

    public ToolWindow(string exe)
    {
        Title = "파일 변환기";
        Width = 630;
        MinWidth = 540;
        Height = Math.Min(650, SystemParameters.WorkArea.Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var pick = ActionButton("파일 선택", () => Pick());
        Clay.Apply(this, pick);
        var root = new StackPanel { Margin = new(8, 18, 8, 16) };
        var header = new DockPanel { Margin = new(20, 0, 16, 10) };
        var settings = ActionButton("설정", () => new HomeWindow(exe) { Owner = this }.ShowDialog());
        DockPanel.SetDock(settings, Dock.Right);
        header.Children.Add(settings);
        header.Children.Add(new TextBlock { Text = Title, FontSize = 25, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
        root.Children.Add(header);

        var drop = new StackPanel { Margin = new(20, 16, 20, 12) };
        drop.Children.Add(new TextBlock { Text = "파일을 여기에 끌어놓으세요", FontSize = 18, FontWeight = FontWeights.Bold });
        drop.Children.Add(_summary);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(pick);
        buttons.Children.Add(ActionButton("선택 해제", () => SetFiles([])));
        drop.Children.Add(buttons);
        root.Children.Add(Clay.Card(drop));

        var body = new StackPanel { Margin = new(12) };
        body.Children.Add(_tabs);
        body.Children.Add(_tools);
        body.Children.Add(_hint);
        root.Children.Add(Clay.Card(body));
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        AllowDrop = true;
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] files) SetFiles(files); };
        SetFiles([]);
    }

    private void SetFiles(IEnumerable<string> files)
    {
        var chosen = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _files.Clear();
        _files.AddRange(chosen.Where(f => File.Exists(f) && Verbs.ForFiles([f]).Count > 0));
        var skipped = chosen.Count - _files.Count;
        _summary.Text = _files.Count == 0 ? "도구를 먼저 선택해도 됩니다. 모든 작업은 이 PC에서 처리합니다."
            : $"{Path.GetFileName(_files[0])}" + (_files.Count > 1 ? $" 외 {_files.Count - 1}개" : "");
        if (skipped > 0) _summary.Text += $"   ·   지원하지 않는 항목 {skipped}개 제외";
        _summary.ToolTip = _files.Count == 0 ? null : string.Join(Environment.NewLine, _files.Take(20));
        RefreshTools();
    }

    private void Pick(Verb? tool = null)
    {
        var exts = Verbs.AllExtensions.Where(ext => OfficeHost.IsInstalled(Verbs.EngineFor(ext))
            && (tool == null || (Verbs.ForExtension(ext).Contains(tool) && Verbs.Group(tool, ext) == _active)));
        var dialog = new OpenFileDialog
        {
            Filter = $"지원 파일|{string.Join(";", exts.Select(e => "*" + e))}",
            Multiselect = tool != Verbs.Edit && tool != Verbs.Extract
        };
        if (dialog.ShowDialog(this) != true) return;
        SetFiles(dialog.FileNames);
        if (tool != null && _files.Count > 0) Start(tool);
    }

    private void Start(Verb tool)
    {
        if (_files.Count == 0) { Pick(tool); return; }
        var files = Verbs.Matching(_files, tool, _active);
        if (tool.Batch && files.Count < 2) { _hint.Text = "합치려면 파일을 두 개 이상 선택하세요."; return; }
        if (files.Count == 0) return;
        Open(tool, files).Show();
    }

    private void RefreshTools()
    {
        _tabs.Children.Clear();
        _tools.Children.Clear();
        var groups = new[] { "파일 변환", "PDF 도구", "이미지 도구" };
        var verbs = _files.Count == 0 ? Verbs.All.ToList() : Verbs.ForFiles(_files);
        var ext = _files.Count == 0 ? Verbs.AllExtensions : _files.Select(f => Path.GetExtension(f).ToLowerInvariant()).Distinct();
        var byGroup = groups.ToDictionary(g => g, g => verbs.Where(v => ext.Any(e =>
            Verbs.ForExtension(e).Contains(v) && Verbs.Group(v, e) == g && OfficeHost.IsInstalled(Verbs.EngineFor(e)))).ToList());
        if (byGroup[_active].Count == 0) _active = groups.FirstOrDefault(g => byGroup[g].Count > 0) ?? groups[0];
        foreach (var group in groups)
        {
            var tab = ActionButton(group, () => { _active = group; RefreshTools(); });
            tab.IsEnabled = byGroup[group].Count > 0;
            if (_active == group) tab.Style = (Style)FindResource("Primary");
            _tabs.Children.Add(tab);
        }
        foreach (var v in byGroup[_active])
        {
            var count = Verbs.Matching(_files, v, _active).Count;
            var label = v.Label + (count < _files.Count ? $" ({count}개)" : "");
            var tool = ActionButton(label, () => Start(v));
            tool.MinHeight = 44;
            tool.Background = new SolidColorBrush(Color.FromRgb(231, 239, 253));
            tool.Foreground = new SolidColorBrush(Color.FromRgb(30, 67, 127));
            _tools.Children.Add(tool);
        }
        _hint.Text = _active == "PDF 도구" ? "편집·추출은 PDF 한 개를 선택하세요. 합치기는 두 개부터 가능합니다."
            : "원본은 그대로 두고 같은 폴더에 결과를 저장합니다.";
    }
}