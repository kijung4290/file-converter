using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;
using static FileConverter.ToolWindow;

namespace FileConverter;

internal record PdfSheet(string Path, int Number, int Angle = 0)
{
    public override string ToString() => $"{Number}쪽  {(Angle == 0 ? "" : $"↻ {Angle}°  ")}{System.IO.Path.GetFileName(Path)}";
}

internal sealed class PdfWorkspace : Window
{
    private readonly List<PdfSheet> _sheets = [];
    private readonly Dictionary<string, PdfDocument> _documents = new();
    private readonly ListBox _list = new() { Margin = new(4), Width = 230 };
    private readonly Image _preview = new() { Margin = new(10), Stretch = Stretch.Uniform };
    private readonly TextBox _value = new() { Padding = new(8), Margin = new(4), MinWidth = 134 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new(6) };
    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal };
    private readonly Button _save;
    private readonly Verb _verb;
    private readonly List<string> _files;
    private readonly string? _folder;
    private int _revision;
    private bool _saving;

    public PdfWorkspace(Verb verb, List<string> files, string? folder)
    {
        _verb = verb;
        _files = files;
        _folder = folder;
        var target = verb == Verbs.Target;
        Title = verb.Label;
        Width = target ? 550 : 800;
        Height = Math.Min(target ? 420 : 690, SystemParameters.WorkArea.Height);
        MinWidth = target ? 490 : 730;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        _save = ActionButton(target ? "압축 시작" : "사본 저장", async () => await SaveAsync());
        Clay.Apply(this, _save);
        var root = new DockPanel { Margin = new(16) };
        Content = Clay.Card(root);
        void Top(UIElement element) { DockPanel.SetDock(element, Dock.Top); root.Children.Add(element); }
        Top(new TextBlock { Text = Title, FontSize = 22, FontWeight = FontWeights.Bold, Margin = new(5, 2, 0, 8) });
        Top(new TextBlock
        {
            Text = target ? $"PDF {files.Count}개  ·  파일별 목표 용량(MB)을 입력하세요. 이미지 화질이 낮아질 수 있습니다."
                : verb == Verbs.Edit ? "왼쪽 목록에서 쪽을 선택하고 순서나 방향을 바꾸세요. 추가한 PDF는 맨 뒤에 붙습니다."
                : "추출할 쪽을 쉼표와 범위로 입력하세요. 예) 1,3-5,8",
            Margin = new(5), TextWrapping = TextWrapping.Wrap
        });
        Top(_actions);
        if (verb == Verbs.Edit)
        {
            _actions.Children.Add(ActionButton("위로", () => Move(-1)));
            _actions.Children.Add(ActionButton("아래로", () => Move(1)));
            _actions.Children.Add(ActionButton("90° 회전", () =>
            {
                int i = _list.SelectedIndex;
                if (i < 0) return;
                _sheets[i] = _sheets[i] with { Angle = (_sheets[i].Angle + 90) % 360 };
                Refresh(i);
            }));
            _actions.Children.Add(ActionButton("삭제", () =>
            {
                int i = _list.SelectedIndex;
                if (i < 0 || _sheets.Count < 2) return;
                _sheets.RemoveAt(i);
                Refresh(Math.Min(i, _sheets.Count - 1));
            }));
            _actions.Children.Add(ActionButton("PDF 추가", async () =>
            {
                var dialog = new OpenFileDialog { Filter = "PDF|*.pdf" };
                if (dialog.ShowDialog(this) == true) await AddAsync(dialog.FileName);
            }));
            _actions.Children.Add(ActionButton("초기화", () =>
            {
                _sheets.Clear();
                Append(files[0]);
            }));
        }
        else
        {
            _value.Text = target ? "5" : "1";
            _actions.Children.Add(_value);
            if (target)
                foreach (var mb in new[] { "1", "5", "10" })
                    _actions.Children.Add(ActionButton(mb + " MB", () => _value.Text = mb));
        }

        var bottom = new DockPanel { Margin = new(0, 10, 0, 0) };
        DockPanel.SetDock(_save, Dock.Right);
        bottom.Children.Add(_save);
        bottom.Children.Add(new TextBlock { Text = "원본은 유지됩니다.", VerticalAlignment = VerticalAlignment.Center, Margin = new(6) });
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        var log = new ScrollViewer { Content = _status, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        if (target)
        {
            _status.Text = string.Join(Environment.NewLine, files.Select(f => Path.GetFileName(f)));
            root.Children.Add(log);
        }
        else
        {
            log.MaxHeight = 72;
            DockPanel.SetDock(log, Dock.Bottom);
            root.Children.Add(log);
            DockPanel.SetDock(_list, Dock.Left);
            root.Children.Add(_list);
            root.Children.Add(_preview);
            _list.SelectionChanged += async (_, _) => await PreviewAsync();
            _save.IsEnabled = _actions.IsEnabled = false;
            Loaded += async (_, _) =>
            {
                if (files.Count != 1) { _status.Text = "편집하거나 추출할 PDF를 한 개만 선택하세요."; return; }
                await AddAsync(files[0]);
            };
        }
        Closing += (_, e) => { if (_saving) e.Cancel = true; };
    }

    private async Task AddAsync(string path)
    {
        _save.IsEnabled = _actions.IsEnabled = false;
        try
        {
            if (!_documents.ContainsKey(path))
                _documents[path] = await PdfDocument.LoadFromFileAsync(await StorageFile.GetFileFromPathAsync(path));
            Append(path);
        }
        catch (Exception e) { _status.Text = $"PDF를 열지 못했습니다. {e.Message}"; }
        finally { _save.IsEnabled = _actions.IsEnabled = _sheets.Count > 0; }
    }

    private void Append(string path)
    {
        var start = _sheets.Count;
        for (int n = 1; n <= _documents[path].PageCount; n++) _sheets.Add(new(path, n));
        Refresh(start);
    }

    private void Move(int delta)
    {
        int i = _list.SelectedIndex, dest = i + delta;
        if (i < 0 || dest < 0 || dest >= _sheets.Count) return;
        (_sheets[i], _sheets[dest]) = (_sheets[dest], _sheets[i]);
        Refresh(dest);
    }

    private void Refresh(int index)
    {
        _list.ItemsSource = null;
        _list.ItemsSource = _sheets;
        _list.SelectedIndex = index;
        _list.ScrollIntoView(_list.SelectedItem);
        _status.Text = $"전체 {_sheets.Count}쪽";
    }

    private async Task PreviewAsync()
    {
        var revision = ++_revision;
        _preview.Source = null;
        if (_list.SelectedItem is not PdfSheet sheet) return;
        try
        {
            using var page = _documents[sheet.Path].GetPage((uint)sheet.Number - 1);
            using var buffer = new InMemoryRandomAccessStream();
            var size = page.Size;
            var scale = 900 / Math.Max(size.Width, size.Height);
            await page.RenderToStreamAsync(buffer, new PdfPageRenderOptions
            {
                DestinationWidth = (uint)Math.Max(1, size.Width * scale),
                DestinationHeight = (uint)Math.Max(1, size.Height * scale)
            });
            if (revision != _revision || !IsLoaded) return;
            using var stream = buffer.AsStreamForRead();
            stream.Position = 0;
            _preview.Source = ImageTools.LoadFromStream(stream);
            _preview.LayoutTransform = new RotateTransform(sheet.Angle);
        }
        catch (Exception e) { if (revision == _revision) _status.Text = "미리보기 오류 · " + e.Message; }
    }

    internal static List<PdfSheet> Parse(string text, List<PdfSheet> sheets)
    {
        var result = new List<PdfSheet>();
        var seen = new HashSet<int>();
        foreach (var part in text.Split(','))
        {
            var bounds = part.Split('-');
            if (bounds.Length > 2 || !int.TryParse(bounds[0], out int start) ||
                !int.TryParse(bounds[^1], out int end) || start < 1 || end < start || end > sheets.Count)
                throw new ConversionException($"1~{sheets.Count}쪽 안에서 입력하세요. 예) 1,3-5");
            for (int i = start; i <= end; i++)
            {
                if (!seen.Add(i)) throw new ConversionException($"{i}쪽이 중복되었습니다.");
                result.Add(sheets[i - 1]);
            }
        }
        return result;
    }

    private async Task SaveAsync()
    {
        _saving = true;
        _save.IsEnabled = _actions.IsEnabled = false;
        try
        {
            if (_verb == Verbs.Target)
            {
                if (!decimal.TryParse(_value.Text, out var mb) || mb < 0.01m || mb > 100000)
                    throw new ConversionException("0.01~100000 MB 사이의 숫자를 입력하세요.");
                _status.Text = "";
                foreach (var path in _files)
                {
                    _status.Text += Path.GetFileName(path) + "  ·  ";
                    try
                    {
                        var result = await Task.Run(() => Qpdf.CompressTo(path, _folder ?? Path.GetDirectoryName(path)!, (long)(mb * 1000000)));
                        _status.Text += result + Environment.NewLine;
                    }
                    catch (Exception ex) { _status.Text += ex.Message + Environment.NewLine; }
                }
            }
            else
            {
                var source = _files[0];
                var selected = _verb == Verbs.Edit ? _sheets.ToList() : Parse(_value.Text, _sheets);
                var suffix = _verb == Verbs.Edit ? " (편집)" : " (추출)";
                var output = Paths.Unique(_folder ?? Path.GetDirectoryName(source)!, Path.GetFileNameWithoutExtension(source) + suffix, ".pdf");
                _status.Text = "저장 중…";
                await Task.Run(() => Qpdf.SavePages(source, selected, output));
                _status.Text = $"{selected.Count}쪽 저장 완료 · {output}";
            }
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { _saving = false; _save.IsEnabled = _actions.IsEnabled = true; }
    }
}
