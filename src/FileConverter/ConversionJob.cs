namespace FileConverter;

public sealed record JobResult(List<string> Outputs, List<string> Errors);

/// <summary>선택한 파일들을 차례로 변환한다. 화면 창과 명령줄 실행이 함께 쓴다.</summary>
public static class ConversionJob
{
    /// <param name="progress">(완료한 개수, 전체 개수, 지금 처리 중인 파일 이름)</param>
    public static JobResult Run(Verb verb, IReadOnlyList<string> files, string? outputDir = null, Action<int, int, string>? progress = null)
    {
        var outputs = new List<string>();
        var errors = new List<string>();
        using var office = new OfficeHost();
        var converter = new Converter(office);

        if (verb.Batch)
        {
            progress?.Invoke(0, 1, $"{files.Count}개 파일");
            Try("", () => outputs.Add(converter.ConvertBatch(verb, files, outputDir)));
            progress?.Invoke(1, 1, "");
            return new(outputs, errors);
        }

        var sorted = Paths.NaturalSort(files);
        for (var i = 0; i < sorted.Count; i++)
        {
            var file = sorted[i];
            progress?.Invoke(i, sorted.Count, Path.GetFileName(file));
            Try(Path.GetFileName(file) + ": ", () => outputs.AddRange(converter.Convert(verb, file, outputDir)));
        }
        progress?.Invoke(sorted.Count, sorted.Count, "");
        return new(outputs, errors);

        void Try(string prefix, Action action)
        {
            try { action(); }
            catch (ConversionException e) { errors.Add(prefix + e.Message); }
            catch (Exception e) { errors.Add(prefix + $"변환 중 오류가 났습니다. ({e.GetType().Name}: {e.Message})"); }
        }
    }

    /// <summary>한글·Office 자동화는 STA 스레드에서만 동작하므로 전용 스레드를 만들어 실행한다.</summary>
    public static Task<JobResult> RunOnStaThread(Verb verb, IReadOnlyList<string> files, string? outputDir = null, Action<int, int, string>? progress = null)
    {
        var tcs = new TaskCompletionSource<JobResult>();
        var thread = new Thread(() =>
        {
            try { tcs.SetResult(Run(verb, files, outputDir, progress)); }
            catch (Exception e) { tcs.SetException(e); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return tcs.Task;
    }
}
