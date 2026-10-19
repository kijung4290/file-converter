using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace FileConverter;

/// <summary>
/// GitHub Releases에서 새 버전을 찾아 설치한다.
/// 내려받은 파일은 릴리스에 함께 올린 SHA256SUMS.txt와 대조해 확인한 뒤에만 실행한다.
/// </summary>
internal static class Updater
{
    public const string Repository = "kijung4290/file-converter";
    public static readonly string ReleasesPage = $"https://github.com/{Repository}/releases";

    public sealed record Release(Version Version, string PageUrl, Dictionary<string, string> Assets);

    public static Version Current => Normalize(Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0));

    /// <summary>설치 프로그램으로 설치했는지 (제거 프로그램이 옆에 있으면 설치형).</summary>
    public static bool IsInstalled => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"FileConverter/{Current}"); // GitHub API는 User-Agent가 필수
        return http;
    }

    /// <returns>지금보다 새 버전이 있으면 그 정보, 없으면 null</returns>
    public static async Task<Release?> CheckAsync(CancellationToken ct = default)
    {
        using var http = CreateClient();
        var json = await http.GetStringAsync($"https://api.github.com/repos/{Repository}/releases/latest", ct);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!Version.TryParse(root.GetProperty("tag_name").GetString()?.TrimStart('v'), out var latest)) return null;
        if (Normalize(latest) <= Current) return null;

        var assets = root.GetProperty("assets").EnumerateArray().ToDictionary(
            a => a.GetProperty("name").GetString()!,
            a => a.GetProperty("browser_download_url").GetString()!);
        return new Release(Normalize(latest), root.GetProperty("html_url").GetString() ?? ReleasesPage, assets);
    }

    /// <summary>
    /// 새 버전을 내려받아 설치한다. 성공하면 새 프로그램이 이어서 실행되므로, 호출한 쪽은 바로 종료해야 한다.
    /// </summary>
    public static async Task InstallAsync(Release release, IProgress<string> progress, CancellationToken ct = default)
    {
        var assetName = IsInstalled
            ? $"FileConverter-Setup-{release.Version}.exe"
            : $"FileConverter-Portable-{release.Version}.zip";
        if (!release.Assets.TryGetValue(assetName, out var assetUrl) || !release.Assets.TryGetValue("SHA256SUMS.txt", out var sumsUrl))
            throw new ConversionException("릴리스에 필요한 파일이 없습니다. 홈페이지에서 직접 받아 주세요.");

        var work = Path.Combine(Path.GetTempPath(), $"FileConverter-update-{Guid.NewGuid():N}");
        Directory.CreateDirectory(work);
        var downloaded = Path.Combine(work, assetName);

        using (var http = CreateClient())
        {
            progress.Report("새 버전을 내려받는 중…");
            await using (var source = await http.GetStreamAsync(assetUrl, ct))
            await using (var target = File.Create(downloaded))
                await source.CopyToAsync(target, ct);

            progress.Report("파일을 확인하는 중…");
            var sums = await http.GetStringAsync(sumsUrl, ct);
            var expected = sums.Split('\n')
                .Select(line => line.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries))
                .FirstOrDefault(parts => parts.Length == 2 && parts[1].Trim().TrimStart('*') == assetName)?[0];
            await using var file = File.OpenRead(downloaded);
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(file, ct));
            if (expected == null || !actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new ConversionException("내려받은 파일이 공개된 파일과 다릅니다. 업데이트를 중단했습니다.");
        }

        if (IsInstalled)
        {
            progress.Report("설치 프로그램을 실행합니다…");
            // 설치 프로그램이 실행 중인 파일 변환기를 닫고 교체한 뒤, --register로 다시 실행한다.
            Process.Start(new ProcessStartInfo(downloaded, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute = true });
        }
        else
        {
            progress.Report("파일을 교체하는 중…");
            var extracted = Path.Combine(work, "files");
            ZipFile.ExtractToDirectory(downloaded, extracted);
            ReplacePortableFiles(extracted);
            // 이전 버전의 상주 프로그램을 끄고 새 버전으로 다시 띄운다 (--wait: 이전 것이 완전히 끝날 때까지 기다림).
            Agent.AgentHost.StopRunning();
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "agent --wait") { UseShellExecute = false });
        }
    }

    /// <summary>
    /// 실행 중인 exe는 덮어쓸 수 없지만 이름은 바꿀 수 있다. 지금 exe를 .old로 비켜 두고 새 파일을 복사한다.
    /// .old 파일은 다음 실행 때 지운다(CleanUpOldVersion).
    /// </summary>
    private static void ReplacePortableFiles(string extracted)
    {
        var exe = Environment.ProcessPath!;
        var old = exe + ".old";
        if (File.Exists(old)) File.Delete(old);
        File.Move(exe, old);
        try
        {
            foreach (var source in Directory.EnumerateFiles(extracted, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(AppContext.BaseDirectory, Path.GetRelativePath(extracted, source));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target, overwrite: true);
            }
        }
        catch
        {
            if (!File.Exists(exe)) File.Move(old, exe); // 실패하면 원래대로 되돌린다
            throw;
        }
    }

    public static void CleanUpOldVersion()
    {
        try { File.Delete(Environment.ProcessPath + ".old"); }
        catch { /* 이전 버전이 아직 종료 중이면 다음에 지운다 */ }
    }
}
