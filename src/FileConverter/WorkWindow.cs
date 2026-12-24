using System.Windows;
using System.Windows.Controls;
using static FileConverter.ToolWindow;

namespace FileConverter;

internal sealed class WorkWindow : Window
{
    private readonly StackPanel _form = new();
    private readonly TextBox _log = new()
    {
        IsReadOnly = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 90,
        MaxHeight = 230,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Padding = new(10),
        Margin = new(4)
    };
    private readonly Dictionary<string, Func<string>> _values = [];
    private readonly List<string> _files;
    private readonly string? _folder;
    private readonly Verb _tool;
    private readonly Button _run;
    private readonly Button _undo;
    private List<OfficeWork.Change>? _plan;
    private bool _busy;
    private readonly JobOptions _defaults;
    private bool Editing => _tool.Id == "builder";

    public WorkWindow(Verb tool, List<string> files, string? folder, JobOptions? defaults = null)
    {
        _files = files;
        _folder = folder;
        _tool = tool;
        _defaults = defaults ?? (Extra.Custom(tool) ? Extra.Current.Recipes[tool.Id] : new());
        Title = tool.Label;
        Width = 580;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height * .92;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var root = new StackPanel { Margin = new(16) };
        var buttons = new WrapPanel();
        _run = ActionButton(Editing ? "작업 저장" : tool == Extra.Rename ? "미리보기" : "실행", async () => await Run());
        _undo = ActionButton("실행 취소", Undo);
        _undo.Visibility = Visibility.Collapsed;
        Clay.Apply(this, _run);
        root.Children.Add(new TextBlock { Text = Title, FontSize = 21, FontWeight = FontWeights.Bold, Margin = new(4, 2, 4, 8) });
        root.Children.Add(_form);
        buttons.Children.Add(_run);
        buttons.Children.Add(_undo);
        root.Children.Add(buttons);
        root.Children.Add(_log);
        Content = new ScrollViewer { Content = Clay.Card(root), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Closing += (_, e) => { if (_busy) e.Cancel = true; };
        Build(_defaults.Kind);
        if (!Editing) _log.Text = string.Join(Environment.NewLine, files);
    }

    private void Note(string text) => _form.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new(5, 5, 5, 10) });

    private void Field(string key, string label, object value, params string[] choices)
    {
        var line = new DockPanel { Margin = new(4) };
        line.Children.Add(new TextBlock { Text = label, Width = 200, VerticalAlignment = VerticalAlignment.Center });
        if (choices.Length > 0)
        {
            var select = new ComboBox { ItemsSource = choices, SelectedItem = value.ToString(), Padding = new(6) };
            _values[key] = () => select.SelectedItem as string ?? "";
            line.Children.Add(select);
            if (key == "kind") select.SelectionChanged += (_, _) =>
            {
                if (select.SelectedItem is string kind && kind != _defaults.Kind)
                {
                    _defaults.Name = Get("name");
                    _defaults.Kind = kind;
                    Build(kind);
                }
            };
        }
        else if (value is bool flag)
        {
            var check = new CheckBox { IsChecked = flag, Content = "적용", VerticalAlignment = VerticalAlignment.Center };
            _values[key] = () => check.IsChecked == true ? "1" : "";
            line.Children.Add(check);
        }
        else
        {
            var box = new TextBox { Text = value.ToString(), Padding = new(6) };
            _values[key] = () => box.Text ?? "";
            line.Children.Add(box);
        }
        _form.Children.Add(line);
    }

    private void Build(string kind)
    {
        _form.Children.Clear();
        _values.Clear();
        var o = _defaults;
        bool recipe = Editing || Extra.Custom(_tool);
        if (Editing)
        {
            Field("name", "작업 이름", o.Name);
            Field("kind", "작업 유형", kind, "사진", "PDF", "문서 → PDF");
            Note("선택한 작업은 아래 순서로 실행됩니다. 숫자 0과 빈 칸은 해당 단계를 건너뜁니다.");
        }
        else if (recipe) Note(kind + "  ·  이번 실행에만 설정을 바꿀 수 있습니다.");
        string id = _tool.Id;
        bool photo = recipe && kind == "사진", pdf = recipe && kind == "PDF";
        if (photo) Field("mosaic", "얼굴 모자이크", o.Mosaic);
        if (photo || id == "mosaic") Note("자동 감지가 얼굴을 놓칠 수 있습니다. 공유하기 전 사본을 직접 확인하세요.");
        if (photo || id is "resize" or "collage")
            Field("width", id == "collage" ? "칸 크기(px)" : "최대 가로 크기(px)", photo ? o.Width : 1280);
        if (photo || id == "small")
        {
            Field("kb", "목표 크기(KB)", photo ? o.KB : 500);
            Note("용량 지정 시 화질과 크기를 조절해 JPG로 저장합니다. 투명 배경은 흰색으로 바뀝니다.");
        }
        if (photo || id == "sheet")
            Field("sheet", "A4 한 장당 사진 수", photo ? o.Sheet : 4, photo ? ["0", "2", "4", "6", "8"] : ["2", "4", "6", "8"]);
        if (id == "collage") Field("layout", "배치", "격자", "가로", "세로", "격자");
        if (id is "strip" or "resize" or "mosaic" || photo)
            Note("픽셀만 새로 저장해 GPS와 EXIF 정보를 제거합니다. 용량 지정이 없으면 PNG로 저장합니다.");
        if (pdf)
        {
            Field("blank", "빈 페이지 제거", o.Blank);
            Field("orient", "자동 방향 교정", o.Orient);
            Field("search", "검색용 글자 추가", o.Search);
        }
        if (pdf || id == "mark") Field("mark", "워터마크 문구", pdf ? o.Mark : "내부용");
        if (pdf || id is "blank" or "orient" or "search" or "mark")
            Note("PDF 사본을 만듭니다. 빈 쪽과 방향은 자동 판정하므로 원본과 비교하세요. 서명이나 양식에 영향을 줄 수 있습니다.");
        if (recipe && kind == "문서 → PDF") Field("mb", "PDF 목표 용량(MB)", o.MB);
        if (recipe || id == "rename") Field("prefix", "파일명 앞에 추가", o.Prefix);
        if (id == "rename")
        {
            Field("suffix", "뒤에 추가", "");
            Field("find", "찾을 내용", "");
            Field("replace", "바꿀 내용", "");
            Field("number", "연속 번호 붙이기", false);
            Field("date", "촬영일 또는 수정일", false);
            Note("원본 이름을 바꿉니다. 미리보기를 확인한 뒤 적용하세요. 이 창을 닫기 전까지 실행 취소할 수 있습니다.");
        }
        if (id == "list") Note("파일명·확장자·용량·수정일·전체 경로를 엑셀로 저장합니다. 경로에 개인정보가 포함될 수 있습니다.");
    }

    private string Get(string key) => _values.TryGetValue(key, out var read) ? read() : "";
    private int Number(string key, int max)
    {
        if (Get(key) == "") return 0;
        if (int.TryParse(Get(key), out int n) && n >= 0 && n <= max) return n;
        throw new ConversionException($"0~{max} 사이의 정수를 입력하세요.");
    }

    private JobOptions Options()
    {
        string id = _tool.Id;
        var o = new JobOptions
        {
            Name = Editing ? Get("name").Trim() : _tool.Label,
            Kind = _defaults.Kind,
            Width = Number("width", 16000),
            KB = Number("kb", 100000),
            MB = Number("mb", 10000),
            Sheet = Number("sheet", 8),
            Layout = Get("layout"),
            Prefix = Get("prefix"),
            Suffix = Get("suffix"),
            Find = Get("find"),
            Replace = Get("replace"),
            Date = Get("date") == "1",
            Number = Get("number") == "1",
            Blank = id == "blank" || Get("blank") == "1",
            Orient = id == "orient" || Get("orient") == "1",
            Search = id == "search" || Get("search") == "1",
            Mosaic = id == "mosaic" || Get("mosaic") == "1",
            Mark = Get("mark").Trim()
        };
        if (Editing && o.Name.Length is < 1 or > 24) throw new ConversionException("작업 이름은 1~24자로 입력하세요.");
        if (o.Prefix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ConversionException("잘못된 파일명입니다.");
        if ((id == "resize" && o.Width == 0) || (id == "collage" && o.Width < 64) || (id == "small" && o.KB == 0))
            throw new ConversionException("크기와 용량을 확인하세요. 합치기 칸 크기는 64px 이상입니다.");
        if (id == "mark" && o.Mark == "") throw new ConversionException("워터마크 문구를 입력하세요.");
        if (o.Kind == "PDF" && !o.Blank && !o.Search && !o.Orient && o.Mark == "") throw new ConversionException("PDF 작업을 선택하세요.");
        return o;
    }

    private void Undo()
    {
        try
        {
            OfficeWork.Move(_plan!.Select(c => c.Reverse()).ToList());
            _log.Text = "원래 이름으로 복원했습니다.";
            _undo.Visibility = Visibility.Collapsed;
            _run.IsEnabled = _form.IsEnabled = true;
            _run.Content = "미리보기";
            _plan = null;
        }
        catch (Exception e) { _log.Text = e.Message; }
    }

    private async Task Run()
    {
        try
        {
            var o = Options();
            if (Editing)
            {
                var prefs = Preferences.Load();
                var id = prefs.Recipes.FirstOrDefault(x => x.Value.Name == o.Name).Key;
                if (id != null && MessageBox.Show(this, "같은 이름의 작업을 바꿀까요?", Title, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                prefs.Recipes[id ?? "recipe-" + Guid.NewGuid().ToString("N")] = o;
                prefs.Save();
                DialogResult = true;
                return;
            }
            if (_tool == Extra.Rename)
            {
                var plan = OfficeWork.Plan(_files, o);
                if (_plan == null || !_plan.SequenceEqual(plan))
                {
                    _plan = plan;
                    _log.Text = string.Join(Environment.NewLine, plan.Select(c => $"{c.Before}  →  {Path.GetFileName(c.After)}"));
                    _run.Content = "변경 적용";
                    return;
                }
                OfficeWork.Move(plan);
                _log.Text = $"{plan.Count}개 변경 완료";
                _run.IsEnabled = _form.IsEnabled = false;
                _undo.Visibility = Visibility.Visible;
                return;
            }
            _busy = true;
            _run.IsEnabled = _form.IsEnabled = false;
            _log.Text = "처리 중…";
            _log.Text = await Execute(_tool, _files, _folder, o);
        }
        catch (Exception e) { _log.Text = e.Message; }
        finally
        {
            if (_busy) _run.IsEnabled = _form.IsEnabled = true;
            _busy = false;
        }
    }

    internal static Task<string> Execute(Verb tool, List<string> files, string? folder, JobOptions o)
    {
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                if (tool == Extra.Excel) completion.SetResult(OfficeWork.Excel(files, folder));
                else if (Extra.Pdfs.Contains(tool) || o.Kind != "사진")
                {
                    var results = new List<string>();
                    using var office = new OfficeHost();
                    var converter = new Converter(office);
                    foreach (var f in files)
                    {
                        try
                        {
                            results.Add(o.Kind == "문서 → PDF" ? ConvertPdf(converter, f, folder, o) : ScanWork.Process(f, folder, o));
                        }
                        catch (Exception e) { results.Add($"{Path.GetFileName(f)} · 실패 · {e.Message}"); }
                    }
                    completion.SetResult(string.Join(Environment.NewLine, results));
                }
                else if (o.Sheet != 0 || tool.Id == "collage")
                    completion.SetResult(PhotoWork.Run(files, folder, o, tool.Id == "collage"));
                else
                {
                    var results = new List<string>();
                    foreach (var file in files)
                    {
                        try { results.Add(PhotoWork.Run([file], folder, o, false)); }
                        catch (Exception e) { results.Add($"{Path.GetFileName(file)} · 실패 · {e.Message}"); }
                    }
                    completion.SetResult(string.Join(Environment.NewLine, results));
                }
            }
            catch (Exception e) { completion.SetException(e); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return completion.Task;
    }

    private static string ConvertPdf(Converter converter, string file, string? folder, JobOptions o)
    {
        var output = PhotoWork.Output(file, folder, o.Prefix, ".pdf");
        string temp = Path.Combine(Path.GetDirectoryName(output)!, ".fc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var source = Path.GetExtension(file).Equals(".pdf", StringComparison.OrdinalIgnoreCase)
                ? file : converter.Convert(Verbs.Pdf, file, temp).Single();
            if (o.MB > 0 && new FileInfo(source).Length > o.MB * 1000000L)
            {
                var result = Qpdf.CompressTo(source, temp, o.MB * 1000000L);
                var compressed = Directory.GetFiles(temp, "*.pdf").SingleOrDefault(p => p != source);
                if (compressed == null) return Path.GetFileName(file) + " · " + result;
                source = compressed;
            }
            File.Copy(source, output);
            return output;
        }
        finally
        {
            foreach (var f in Directory.EnumerateFiles(temp)) File.Delete(f);
            Directory.Delete(temp);
        }
    }
}
