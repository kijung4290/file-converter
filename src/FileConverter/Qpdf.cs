using System.Diagnostics;
using System.Text;

namespace FileConverter;

/// <summary>
/// QPDF(Apache-2.0)로 PDF 쪽을 다시 압축하지 않고 그대로 옮긴다.
/// 첨부파일·양식·암호화 등 까다로운 PDF도 잘 처리해서 합치기·나누기에 쓴다.
/// </summary>
public static class Qpdf
{
    private static string ExePath => Path.Combine(AppContext.BaseDirectory, "qpdf", "qpdf.exe");

    public static void Merge(IEnumerable<string> inputs, string output)
    {
        // 파일마다 쪽 범위(1-z = 전체)를 꼭 붙인다. 생략하면 QPDF가 다음 파일 경로를 쪽 범위로 오해할 수 있다.
        var pages = new List<string>();
        foreach (var input in inputs)
        {
            if (!File.Exists(input))
                throw new ConversionException($"파일을 찾을 수 없습니다: {Path.GetFileName(input)}");
            pages.Add(input);
            pages.Add("1-z");
        }
        Run(["--empty", "--pages", .. pages, "--", output]);
    }

    /// <summary>한 쪽씩 나눠 outputDir 안에 "이름-01.pdf" 식으로 저장한다.</summary>
    public static List<string> Split(string input, string outputDir, string baseName)
    {
        // QPDF는 쪽 수 자릿수만큼만 0을 붙이므로(이름-1.pdf) 다른 변환과 같게 두 자리 이상으로 맞춘다.
        Run([input, "--split-pages", Path.Combine(outputDir, baseName + ".pdf")]);
        var files = Directory.GetFiles(outputDir, baseName + "-*.pdf");
        var digits = Math.Max(2, files.Length.ToString().Length);
        var outputs = new List<string>();
        foreach (var file in files)
        {
            var number = Path.GetFileNameWithoutExtension(file)[(baseName.Length + 1)..];
            var renamed = Path.Combine(outputDir, $"{baseName}-{int.Parse(number).ToString().PadLeft(digits, '0')}.pdf");
            if (renamed != file) File.Move(file, renamed);
            outputs.Add(renamed);
        }
        return Paths.NaturalSort(outputs);
    }

    // 각도가 0이면 압축, 나머지는 기존 쪽 방향에 더해 회전한다.
    public static void Rewrite(string input, string output, int angle)
    {
        var temp = Path.Combine(Path.GetDirectoryName(output)!, $".{Guid.NewGuid():N}.pdf");
        try
        {
            if (angle == 0)
            {
                Run([input, "--object-streams=generate", "--recompress-flate", "--compression-level=9",
                    "--optimize-images", "--jpeg-quality=78", temp]);
                if (new FileInfo(temp).Length >= new FileInfo(input).Length)
                    throw new ConversionException("더 작게 압축할 수 없어 새 파일을 만들지 않았습니다.");
            }
            else Run([input, $"--rotate=+{angle}:1-z", temp]);
            File.Move(temp, output);
        }
        finally { File.Delete(temp); }
    }

    private static void Run(IEnumerable<string> args)
    {
        if (!File.Exists(ExePath))
            throw new ConversionException("qpdf 폴더가 없습니다. 프로그램을 다시 설치하거나 압축을 다시 풀어 주세요.");

        var info = new ProcessStartInfo(ExePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardErrorEncoding = Encoding.UTF8,
            StandardOutputEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add("--warning-exit-0"); // 경고(손상 복구 등)만 있으면 성공으로 본다
        foreach (var arg in args) info.ArgumentList.Add(arg);

        using var process = Process.Start(info)!;
        var stderr = process.StandardError.ReadToEndAsync();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            var message = stderr.Result.Trim();
            throw new ConversionException(message.Contains("password", StringComparison.OrdinalIgnoreCase)
                ? "암호가 걸린 PDF는 처리할 수 없습니다."
                : $"PDF를 처리하지 못했습니다. ({message})");
        }
    }
}
