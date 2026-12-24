using System.Windows;

namespace FileConverter;

/// <summary>
/// 사용법
///   FileConverter.exe                         도구 모음
///   FileConverter.exe settings                설정 창 (메뉴 등록·해제)
///   FileConverter.exe agent                   Shift+끌어다 놓기 변환용 상주 프로그램 (트레이)
///   FileConverter.exe convert pdf "파일"       탐색기 메뉴가 부르는 형식 (진행 창 표시)
///   FileConverter.exe run pdf "파일1" "파일2"  창 없이 변환하고 결과를 표준 출력에 쓴다 (스크립트용)
///   FileConverter.exe --register | --unregister   설치 프로그램용
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        ScanWork.Initialize();
        var exe = Environment.ProcessPath!;
        Updater.CleanUpOldVersion();

        switch (args)
        {
            case ["--register"]:
                ShellMenu.Register(exe);
                Agent.AgentHost.Disable(); // 다른 위치(이전 버전)의 상주 프로그램을 먼저 끈다
                Agent.AgentHost.Enable(exe);
                return 0;
            case ["--unregister"]:
                ShellMenu.Unregister();
                Agent.AgentHost.Disable();
                Settings.Clear(); // 제거할 때는 설정도 지운다
                return 0;
            case ["locate", var x, var y]: // 진단용: 화면 좌표(물리 픽셀)가 어느 폴더인지 출력
                Console.OutputEncoding = System.Text.Encoding.UTF8;
                Agent.DropLocator.Trace = Console.WriteLine;
                Console.WriteLine(Agent.DropLocator.FolderAt(new() { X = int.Parse(x), Y = int.Parse(y) }) ?? "(없음)");
                return 0;
            case ["agent", "--wait"]: // 업데이트 직후 이전 버전이 끝나기를 기다렸다가 실행
                return Agent.AgentHost.Run(exe, waitForPrevious: true);
            case ["agent"]:
                return Agent.AgentHost.Run(exe);
            case ["run", var id, .. var files] when Verbs.Find(id) is { } verb && !Verbs.Interactive(verb) && files.Length > 0:
                return RunHeadless(verb, files);
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnLastWindowClose };
        if (args is ["convert", var verbId, var path] && Verbs.Find(verbId) is { } v)
        {
            var collected = SingleInstance.Collect(v.Id, path);
            if (collected == null) return 0; // 대표 프로세스에 넘김
            return app.Run(ToolWindow.Open(v, collected));
        }
        return app.Run(args is ["settings"] ? new HomeWindow(exe) : new ToolWindow(exe));
    }

    private static int RunHeadless(Verb verb, string[] files)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var result = ConversionJob.Run(verb, files.Select(Path.GetFullPath).ToList());
        foreach (var output in result.Outputs) Console.WriteLine("OK " + output);
        foreach (var error in result.Errors) Console.WriteLine("ERROR " + error);
        return result.Errors.Count == 0 ? 0 : 1;
    }
}
