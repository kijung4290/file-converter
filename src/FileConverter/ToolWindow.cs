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
    private readonly WrapPanel _tabs = new();
    private readonly UniformGrid _tools = new() { Columns = 2 };
    private readonly TextBlock _hint = new() { Margin = new(6, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
    private string _active = "파일 변환";

    internal static Window Open(Verb verb, List<string> files, string? folder = null) =>
        Extra.Handles(verb) ? new WorkWindow(verb, files, folder) :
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
        Width = 745;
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
        var customize = ActionButton("즐겨찾기 · 메뉴", () =>
        {
            new ToolPreferences { Owner = this }.ShowDialog();
            RefreshTools();
        });
        DockPanel.SetDock(customize, Dock.Right);
        header.Children.Add(customize);
        header.Children.Add(new TextBlock { Text = Title, FontSize = 25, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
        root.Children.Add(header);

        var drop = new StackPanel { Margin = new(20, 16, 20, 12) };
        drop.Children.Add(new TextBlock { Text = "파일을 여기에 끌어놓으세요", FontSize = 18, FontWeight = FontWeights.Bold });
        drop.Children.Add(_summary);
        var buttons = new WrapPanel();
        buttons.Children.Add(pick);
        buttons.Children.Add(ActionButton("선택 해제", () => SetFiles([])));
        buttons.Children.Add(ActionButton("폴더 목록 → 엑셀", () =>
        {
            var dialog = new OpenFolderDialog { Title = "파일 목록을 만들 폴더 선택" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var paths = Directory.GetFiles(dialog.FolderName).ToList();
                if (paths.Count == 0) { _summary.Text = "폴더에 파일이 없습니다."; return; }
                Open(Extra.Excel,paths,dialog.FolderName).Show();
            }
            catch (Exception e) { _summary.Text = e.Message; }
        }));
        buttons.Children.Add(ActionButton("나만의 작업 만들기", () =>
        {
            if (new WorkWindow(new Verb("builder","나만의 작업 만들기"),[],null) { Owner = this }.ShowDialog() == true)
                _active = "나만의 작업";
            RefreshTools();
        }));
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
        _files.AddRange(chosen.Where(File.Exists));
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
            Filter = tool == Extra.Rename || tool == Extra.Excel || tool == null ? "모든 파일|*.*" : $"지원 파일|{string.Join(";", exts.Select(e => "*" + e))}",
            Multiselect = tool != Verbs.Edit && tool != Verbs.Extract
        };
        if (dialog.ShowDialog(this) != true) return;
        SetFiles(dialog.FileNames);
        if (tool != null && _files.Count > 0) Start(tool);
    }

    private void Start(Verb tool)
    {
        if (_files.Count == 0) { Pick(tool); return; }
        var files = tool == Extra.Rename || tool == Extra.Excel ? _files.ToList() : Verbs.Matching(_files, tool, _active);
        if (tool.Batch && files.Count < 2) { _hint.Text = "합치려면 파일을 두 개 이상 선택하세요."; return; }
        if (files.Count == 0) return;
        var window = Open(tool, files);
        if (tool == Extra.Rename) window.Closed += (_,_) => SetFiles(_files.ToList());
        window.Show();
    }

    private void RefreshTools()
    {
        _tabs.Children.Clear();
        _tools.Children.Clear();
        var groups = Extra.Groups;
        var verbs = _files.Count == 0 ? Verbs.All.ToList() : Verbs.ForFiles(_files);
        var ext = _files.Count == 0 ? Verbs.AllExtensions : _files.Select(f => Path.GetExtension(f).ToLowerInvariant()).Distinct();
        var byGroup = groups.ToDictionary(g => g, g => verbs.Where(v => ext.Any(e =>
            Verbs.ForExtension(e).Contains(v) && Verbs.Group(v, e) == g && OfficeHost.IsInstalled(Verbs.EngineFor(e)))).ToList());
        foreach (var common in new[] { Extra.Rename, Extra.Excel })
            if (!byGroup["업무 도구"].Contains(common)) byGroup["업무 도구"].Add(common);
        if (byGroup[_active].Count == 0) _active = groups.FirstOrDefault(g => byGroup[g].Count > 0) ?? groups[0];
        foreach (var group in groups)
        {
            var tab = ActionButton(group, () => { _active = group; RefreshTools(); });
            tab.IsEnabled = byGroup[group].Count > 0;
            if (_active == group) tab.Style = (Style)FindResource("Primary");
            _tabs.Children.Add(tab);
        }
        foreach (var v in byGroup[_active].OrderByDescending(v=>Extra.Current.Stars.Contains(v.Id)))
        {
            var count = v == Extra.Rename || v == Extra.Excel ? _files.Count : Verbs.Matching(_files, v, _active).Count;
            var label = (Extra.Current.Stars.Contains(v.Id) ? "★ " : "") + v.Label + (count < _files.Count ? $" ({count}개)" : "");
            var tool = ActionButton(label, () => Start(v));
            tool.Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap };
            tool.MinHeight = 44;
            tool.Background = new SolidColorBrush(Color.FromRgb(231, 239, 253));
            tool.Foreground = new SolidColorBrush(Color.FromRgb(30, 67, 127));
            _tools.Children.Add(tool);
        }
        _hint.Text = _active == "PDF 도구" ? "편집·추출은 PDF 한 개를 선택하세요. 합치기는 두 개부터 가능합니다."
            : _active == "업무 도구" ? "파일명 변경은 원본 이름에 적용됩니다. 미리보기를 확인하세요."
            : "원본은 그대로 두고 같은 폴더에 결과를 저장합니다.";
    }
}