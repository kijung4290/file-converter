using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace FileConverter.Agent;

/// <summary>
/// Shift+끌기 변환을 위해 백그라운드에 상주하는 프로그램 (FileConverter.exe agent).
/// 윈도우 시작 시 자동 실행되고, 알림 영역(트레이)에 아이콘을 둔다.
/// </summary>
internal static class AgentHost
{
    private const string MutexName = @"Local\FileConverter.Agent";
    private const string ExitEventName = @"Local\FileConverter.Agent.Exit";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "FileConverter";

    public static int Run(string exePath)
    {
        using var mutex = new Mutex(true, MutexName, out var isFirst);
        if (!isFirst) return 0; // 이미 실행 중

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
            var verbs = Verbs.ForFiles(files);
            if (verbs.Count == 0) return;
            var folder = DropLocator.FolderAt(pt);
            menu = new ConvertMenu(verbs, files.Length, folder, pt);
            // 여러 종류를 함께 끌어왔으면 고른 형식을 지원하는 파일만 변환한다 (나머지는 오류 대신 건너뜀).
            menu.Chosen += verb => new ProgressWindow(verb, files.Where(f => Verbs.ForFiles([f]).Contains(verb) || verb.Batch).ToList(), folder).Show();
            menu.Closed += (_, _) => menu = null;
            menu.Show();
        };
        hook.Start();

        using var tray = CreateTrayIcon(exePath, () => app.Shutdown());
        ThreadPool.RegisterWaitForSingleObject(exitEvent, (_, _) => app.Dispatcher.BeginInvoke(() => app.Shutdown()),
            null, Timeout.Infinite, executeOnlyOnce: true);

        return app.Run();
    }

    private static Forms.NotifyIcon CreateTrayIcon(string exePath, Action exit)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("설정 열기", null, (_, _) => Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = false }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("종료", null, (_, _) => exit());
        return new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath),
            Text = "파일 변환기 — Shift를 누른 채 파일을 끌어다 놓으면 변환",
            ContextMenuStrip = menu,
            Visible = true,
        };
    }

    /// <summary>상주 프로그램은 화면에 오류를 띄울 곳이 없으므로 %TEMP%\FileConverter-agent.log 에 남긴다.</summary>
    /// <summary>FILECONVERTER_TRACE=1 로 실행하면 끌기 감지 과정을 기록한다 (문제 진단용).</summary>
    public static Action<string>? Tracer;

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

    /// <summary>로그인할 때 자동 실행되게 하고, 지금 바로 실행한다.</summary>
    public static void Enable(string exePath)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            key.SetValue(RunValue, $"\"{exePath}\" agent");
        if (!IsRunning())
            Process.Start(new ProcessStartInfo(exePath, "agent") { UseShellExecute = false });
    }

    /// <summary>자동 실행을 끄고, 실행 중인 상주 프로그램을 종료한다.</summary>
    public static void Disable()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
            key?.DeleteValue(RunValue, throwOnMissingValue: false);
        if (EventWaitHandle.TryOpenExisting(ExitEventName, out var exitEvent))
        {
            using (exitEvent) exitEvent.Set();
            // 제거 프로그램이 파일을 지울 수 있도록 끝날 때까지 잠시 기다린다.
            for (var i = 0; i < 30 && IsRunning(); i++) Thread.Sleep(100);
        }
    }
}
