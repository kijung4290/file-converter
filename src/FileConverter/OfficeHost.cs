using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FileConverter;

/// <summary>
/// 한글·Word·Excel·PowerPoint를 COM 자동화로 제어한다.
/// 프로그램 시작이 느리므로 한 번 띄운 프로그램은 일괄 작업이 끝날 때까지 재사용한다.
/// 반드시 STA 스레드에서 사용해야 한다.
/// </summary>
public sealed class OfficeHost : IDisposable
{
    // 문서에 암호가 걸려 있으면 입력 창 대신 오류가 나도록 가짜 암호를 넘긴다.
    private const string DummyPassword = "\u0001";
    private const int MsoAutomationSecurityForceDisable = 3;

    private dynamic? _hwp, _word, _excel, _powerPoint;

    public static bool IsInstalled(Engine engine) => engine switch
    {
        Engine.Builtin => true,
        _ => Type.GetTypeFromProgID(ProgId(engine)) != null,
    };

    private static string ProgId(Engine engine) => engine switch
    {
        Engine.Hancom => "HWPFrame.HwpObject",
        Engine.Word => "Word.Application",
        Engine.Excel => "Excel.Application",
        Engine.PowerPoint => "PowerPoint.Application",
        _ => throw new ArgumentOutOfRangeException(nameof(engine)),
    };

    private static dynamic Create(Engine engine)
    {
        var type = Type.GetTypeFromProgID(ProgId(engine))
            ?? throw new ConversionException(engine switch
            {
                Engine.Hancom => "한글(Hancom Office)이 설치되어 있지 않습니다.",
                _ => $"Microsoft {engine}이(가) 설치되어 있지 않습니다.",
            });
        return Activator.CreateInstance(type)!;
    }

    // ── 한글 ─────────────────────────────────────────────

    private dynamic Hwp()
    {
        if (_hwp != null) return _hwp;
        _hwp = Create(Engine.Hancom);
        RegisterHwpSecurityModule(_hwp);
        try { _hwp.XHwpWindows.Item(0).Visible = false; } catch { /* 일부 버전은 창이 없다 */ }
        return _hwp;
    }

    /// <summary>
    /// 한글은 자동화로 파일을 열 때마다 "접근 허용" 창을 띄운다.
    /// 사용자가 보안 승인 모듈(FilePathCheckerModule)을 등록해 두었으면 그것을 사용해 창을 없앤다.
    /// </summary>
    private static void RegisterHwpSecurityModule(dynamic hwp)
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\HNC\HwpAutomation\Modules");
        if (key == null) return;
        foreach (var name in key.GetValueNames())
        {
            try { if ((bool)hwp.RegisterModule("FilePathCheckDLL", name)) return; }
            catch { /* 다음 모듈 시도 */ }
        }
    }

    /// <param name="format">"PDF", "HWP", "HWPX"</param>
    public void HancomSaveAs(string input, string output, string format)
    {
        var hwp = Hwp();
        if (!(bool)hwp.Open(input, "", "forceopen:true;suspendpassword:true;versionwarning:false"))
            throw new ConversionException("한글에서 파일을 열 수 없습니다. (암호가 걸렸거나 손상된 파일일 수 있습니다)");
        try
        {
            if (!(bool)hwp.SaveAs(output, format, ""))
                throw new ConversionException("한글에서 저장하지 못했습니다.");
        }
        finally
        {
            hwp.Clear(1); // 1 = 저장하지 않고 닫기
        }
    }

    // ── Word ─────────────────────────────────────────────

    private dynamic Word()
    {
        if (_word != null) return _word;
        _word = Create(Engine.Word);
        _word.Visible = false;
        _word.DisplayAlerts = 0;
        _word.AutomationSecurity = MsoAutomationSecurityForceDisable;
        return _word;
    }

    /// <param name="fileFormat">17 = PDF(내보내기), 16 = DOCX</param>
    public void WordSaveAs(string input, string output, int fileFormat)
    {
        var word = Word();
        // Open(FileName, ConfirmConversions, ReadOnly, AddToRecentFiles, PasswordDocument)
        var doc = word.Documents.Open(input, false, true, false, DummyPassword);
        try
        {
            if (fileFormat == 17)
                // ExportAsFixedFormat(경로, PDF, 열지않음, 인쇄품질, 전체, From, To, 내용, 문서속성, IRM, 제목책갈피)
                doc.ExportAsFixedFormat(output, 17, false, 0, 0, 1, 1, 0, true, true, 1);
            else
                doc.SaveAs2(output, fileFormat);
        }
        finally
        {
            doc.Close(false);
            Marshal.FinalReleaseComObject(doc);
        }
    }

    // ── Excel ────────────────────────────────────────────

    private dynamic Excel()
    {
        if (_excel != null) return _excel;
        _excel = Create(Engine.Excel);
        _excel.Visible = false;
        _excel.DisplayAlerts = false;
        _excel.AutomationSecurity = MsoAutomationSecurityForceDisable;
        return _excel;
    }

    /// <param name="fileFormat">0 = PDF(내보내기), 51 = XLSX</param>
    public void ExcelSaveAs(string input, string output, int fileFormat)
    {
        var excel = Excel();
        var m = Missing.Value;
        // Open(Filename, UpdateLinks, ReadOnly, Format, Password)
        var wb = excel.Workbooks.Open(input, 0, true, m, DummyPassword);
        try
        {
            if (fileFormat == 0)
                // ExportAsFixedFormat(PDF, 경로, 표준품질, 문서속성, 인쇄영역무시안함)
                wb.ExportAsFixedFormat(0, output, 0, true, false);
            else
                wb.SaveAs(output, fileFormat);
        }
        finally
        {
            wb.Close(false);
            Marshal.FinalReleaseComObject(wb);
        }
    }

    // ── PowerPoint ───────────────────────────────────────

    private dynamic PowerPoint()
    {
        if (_powerPoint != null) return _powerPoint;
        _powerPoint = Create(Engine.PowerPoint);
        _powerPoint.DisplayAlerts = 1; // ppAlertsNone
        _powerPoint.AutomationSecurity = MsoAutomationSecurityForceDisable;
        return _powerPoint;
    }

    /// <param name="fileFormat">32 = PDF(내보내기), 24 = PPTX</param>
    public void PowerPointSaveAs(string input, string output, int fileFormat)
    {
        var ppt = PowerPoint();
        // Open(FileName, ReadOnly=msoTrue, Untitled=msoFalse, WithWindow=msoFalse)
        var pres = ppt.Presentations.Open(input, -1, 0, 0);
        try
        {
            pres.SaveAs(output, fileFormat);
        }
        finally
        {
            pres.Close();
            Marshal.FinalReleaseComObject(pres);
        }
    }

    // ── 정리 ─────────────────────────────────────────────

    public void Dispose()
    {
        // 사용자가 같은 프로그램으로 다른 문서를 열어 둔 경우에는 끄지 않는다.
        Quit(ref _hwp, h => h.Quit());
        Quit(ref _word, w => { if ((int)w.Documents.Count == 0) w.Quit(false); });
        Quit(ref _excel, x => { if ((int)x.Workbooks.Count == 0) x.Quit(); });
        Quit(ref _powerPoint, p => { if ((int)p.Presentations.Count == 0) p.Quit(); });
    }

    private static void Quit(ref dynamic? app, Action<dynamic> quit)
    {
        if (app == null) return;
        try { quit(app); } catch { /* 이미 종료됨 */ }
        try { Marshal.FinalReleaseComObject(app); } catch { }
        app = null;
    }
}

public sealed class ConversionException(string message) : Exception(message);
