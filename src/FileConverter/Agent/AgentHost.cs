using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace FileConverter.Agent;

/// <summary>
/// Shift+끌기 변환을 위해 백그라운드에 상주하는 프로그램 (FileConverter.exe agent).
/// 알림 영역(트레이)에 아이콘을 두고, 설정에 따라 윈도우 시작 시 자동 실행되며 새 버전을 확인한다.
/// </summary>
internal static class AgentHost
{
    private const string MutexName = @"Local\FileConverter.Agent";
    private const string ExitEventName = @"Local\FileConverter.Agent.Exit";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "FileConverter";
    private static readonly TimeSpan FirstUpdateCheck = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(12);

    /// <param name="waitForPrevious">업데이트 직후처럼 이전 상주 프로그램이 끝나는 중이면 잠시 기다린다.</param>
    public static int Run(string exePath, bool waitForPrevious = false)
    {
        Updater.CleanUpOldVersion();
        using var mutex = new Mutex(true, MutexName, out var isFirst);
        if (!isFirst && !(waitForPrevious && WaitFor(mutex))) return 0; // 이미 실행 중

        using var exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        if (Environment.GetEnvironmentVariable("FILECONVERTER_TRACE") == "1") DropLocator.Trace = Tracer = Log;
        var overlay = new DropOverlay();
        overlay.Initialize();
        using var hook = new MouseHook(overlay);
        ConvertMenu? menu = null;

        hook.MouseDown += pt => app.Dispatcher.BeginInvoke(() => menu?.CloseIfOutside(pt));
        overlay.FilesDropped += (files, pt) =>
        {
            menu?.Close();
            Extra.Current = Preferences.Load();
            var verbs = Verbs.ForFiles(files);
            if (verbs.Count == 0) return;
            var folder = DropLocator.FolderAt(pt);
            menu = new ConvertMenu(verbs, files, folder, pt);
            // 여러 종류를 함께 끌어왔으면 고른 형식을 지원하는 파일만 변환한다 (나머지는 오류 대신 건너뜀).
            menu.Chosen += (verb, group) => ToolWindow.Open(verb, Verbs.Matching(files, verb, group), folder).Show();
            menu.Closed += (_, _) => menu = null;
            menu.Show();
        };
        hook.Start();

        var updates = new UpdateChecker(app);
        using var tray = CreateTrayIcon(exePath, app, updates);
        updates.Start();
        ThreadPool.RegisterWaitForSingleObject(exitEvent, (_, _) => app.Dispatcher.BeginInvoke(() => app.Shutdown()),
            null, Timeout.Infinite, executeOnlyOnce: true);

        return app.Run();
    }

    private static bool WaitFor(Mutex mutex)
    {
        try { return mutex.WaitOne(TimeSpan.FromSeconds(15)); }
        catch (AbandonedMutexException) { return true; } // 이전 프로세스가 정리 없이 끝남 → 넘겨받음
    }

    private static Forms.NotifyIcon CreateTrayIcon(string exePath, Application app, UpdateChecker updates)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("도구 모음 열기", null, (_, _) => Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = false }));
        menu.Items.Add("설정 열기", null, (_, _) => Process.Start(new ProcessStartInfo(exePath, "settings") { UseShellExecute = false }));
        menu.Items.Add("업데이트 확인", null, (_, _) => app.Dispatcher.BeginInvoke(() => updates.CheckNow(userRequested: true)));
        var autostart = new Forms.ToolStripMenuItem("윈도우 시작 시 자동 실행") { CheckOnClick = true };
        autostart.Click += (_, _) => SetAutostart(autostart.Checked, exePath);
        menu.Opening += (_, _) => autostart.Checked = IsAutostartEnabled();
        menu.Items.Add(autostart);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("종료", null, (_, _) => app.Shutdown());
        return new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath),
            Text = "파일 변환기 — Shift를 누른 채 파일을 끌어다 놓으면 변환",
            ContextMenuStrip = menu,
            Visible = true,
        };
    }

    /// <summary>시작 1분 뒤, 이후 12시간마다 새 버전을 확인한다. 새 버전이 있으면 안내 창을 한 번 띄운다.</summary>
    private sealed class UpdateChecker(Application app)
    {
        private readonly DispatcherTimer _timer = new() { Interval = FirstUpdateCheck };
        private Version? _announced;
        private UpdateWindow? _window;

        public void Start()
        {
            _timer.Tick += (_, _) =>
            {
                _timer.Interval = UpdateCheckInterval;
                if (Settings.AutoUpdate) CheckNow(userRequested: false);
            };
            _timer.Start();
        }

        public async void CheckNow(bool userRequested)
        {
            if (_window != null) { _window.Activate(); return; }
            Updater.Release? release;
            try { release = await Updater.CheckAsync(); }
            catch (Exception e)
            {
                Log($"업데이트 확인 실패: {e.Message}");
                if (userRequested) MessageBox.Show("업데이트를 확인하지 못했습니다. 인터넷 연결을 확인해 주세요.", "파일 변환기");
                return;
            }
            if (release == null)
            {
                if (userRequested) MessageBox.Show($"최신 버전({Updater.Current})을 쓰고 있습니다.", "파일 변환기");
                return;
            }
            if (!userRequested && release.Version == _announced) return; // 자동 확인은 같은 버전을 한 번만 알린다
            _announced = release.Version;
            _window = new UpdateWindow(release);
            _window.Installed += () => app.Shutdown();
            _window.Closed += (_, _) => _window = null;
            _window.Show();
        }
    }

    /// <summary>FILECONVERTER_TRACE=1 로 실행하면 끌기 감지 과정을 기록한다 (문제 진단용).</summary>
    public static Action<string>? Tracer;

    /// <summary>상주 프로그램은 화면에 오류를 띄울 곳이 없으므로 %TEMP%\FileConverter-agent.log 에 남긴다.</summary>
    public static void Log(string message)
    {
        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "FileConverter-agent.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}"); }
        catch { /* 기록 실패는 무시 */ }
    }

    // ── 등록·해제 (설치 프로그램과 설정 창에서 사용) ──────────────

    public static bool IsRunning() => Mutex.TryOpenExisting(MutexName, out var m) && Dispose(m);

    private static bool Dispose(IDisposable d) { d.Dispose(); return true; }

    public static bool IsAutostartEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunValue) != null;
    }

    /// <summary>윈도우 시작 시 자동 실행을 켜거나 끈다. 선택은 설정에 저장되어 업데이트 후에도 유지된다.</summary>
    public static void SetAutostart(bool enabled, string exePath)
    {
        Settings.Autostart = enabled;
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(RunValue, $"\"{exePath}\" agent");
        else key.DeleteValue(RunValue, throwOnMissingValue: false);
    }

    /// <summary>설정에 따라 자동 실행을 등록하고, 지금 바로 실행한다.</summary>
    public static void Enable(string exePath)
    {
        SetAutostart(Settings.Autostart, exePath);
        if (!IsRunning())
            Process.Start(new ProcessStartInfo(exePath, "agent") { UseShellExecute = false });
    }

    /// <summary>자동 실행 등록을 지우고, 실행 중인 상주 프로그램을 종료한다 (설정 값은 그대로 둔다).</summary>
    public static void Disable()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
            key?.DeleteValue(RunValue, throwOnMissingValue: false);
        StopRunning();
    }

    /// <summary>실행 중인 상주 프로그램에 종료 신호를 보내고 잠시 기다린다.</summary>
    public static void StopRunning()
    {
        if (!EventWaitHandle.TryOpenExisting(ExitEventName, out var exitEvent)) return;
        using (exitEvent) exitEvent.Set();
        // 제거 프로그램이 파일을 지울 수 있도록 끝날 때까지 잠시 기다린다.
        for (var i = 0; i < 30 && IsRunning(); i++) Thread.Sleep(100);
    }
}
