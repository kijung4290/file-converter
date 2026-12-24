namespace FileConverter;

/// <summary>변환 명령 하나를 실제 변환 작업으로 연결한다. 결과는 outputDir(없으면 원본과 같은 폴더)에 만들고 원본은 건드리지 않는다.</summary>
public sealed class Converter(OfficeHost office)
{
    /// <summary>파일 하나를 변환한다.</summary>
    /// <returns>만든 파일(또는 폴더 안의 파일)들</returns>
    public List<string> Convert(Verb verb, string input, string? outputDir = null)
    {
        var ext = Path.GetExtension(input).ToLowerInvariant();
        if (!Verbs.ForExtension(ext).Contains(verb))
            throw new ConversionException($"{ext} 파일은 '{verb.Label}'을(를) 지원하지 않습니다.");

        var dir = outputDir ?? Path.GetDirectoryName(Path.GetFullPath(input))!;
        var name = Path.GetFileNameWithoutExtension(input);

        switch (verb.Id)
        {
            case "png" or "jpg" when ext == ".pdf":
                return PdfTools.RenderToImages(input, dir, name, verb.Id);

            case "png" or "jpg" when Verbs.ImageExts.Contains(ext):
                return ConvertImage(input, dir, name, verb.Id);

            case "png" or "jpg":
                // 문서 → (임시 PDF) → 이미지. 원본 프로그램이 만든 PDF를 고해상도로 렌더링하므로 화질이 좋다.
                var temp = Path.Combine(Path.GetTempPath(), $"FileConverter-{Guid.NewGuid():N}.pdf");
                try
                {
                    SaveDocument(input, temp, "pdf");
                    return PdfTools.RenderToImages(temp, dir, name, verb.Id);
                }
                finally { TryDelete(temp); }

            case "ocr":
            {
                var text = ImageTools.ReadText(input);
                var output = Paths.Unique(dir, name + " (문자 인식)", ".txt");
                using var writer = new StreamWriter(new FileStream(output, FileMode.CreateNew, FileAccess.Write), System.Text.Encoding.UTF8);
                writer.Write(text);
                return [output];
            }
            case "compress-pdf":
            case "rotate-left" or "rotate-right" or "rotate-180":
            {
                int angle = verb == Verbs.Right ? 90 : verb == Verbs.Left ? 270 : verb == Verbs.Half ? 180 : 0;
                var title = name + (angle == 0 ? " (압축)" : $" ({verb.Label})");
                if (ext == ".pdf")
                {
                    var output = Paths.Unique(dir, title, ".pdf");
                    Qpdf.Rewrite(input, output, angle);
                    return [output];
                }
                return ConvertImage(input, dir, title, ext is ".jpg" or ".jpeg" ? "jpg" : "png", angle);
            }

            case "split-pdf":
                return Qpdf.Split(input, Paths.UniqueDirectory(dir, $"{name} (쪽별)"), name);

            case "pdf" when Verbs.ImageExts.Contains(ext):
            {
                var output = Paths.Unique(dir, name, ".pdf");
                PdfTools.ImagesToPdf([input], output);
                return [output];
            }

            default:
            {
                var output = Paths.Unique(dir, name, "." + verb.Id);
                SaveDocument(input, output, verb.Id);
                return [output];
            }
        }
    }

    /// <summary>선택한 파일 전체를 하나로 합친다.</summary>
    public string ConvertBatch(Verb verb, IReadOnlyList<string> inputs, string? outputDir = null)
    {
        var accepted = inputs.Where(p => Verbs.ForExtension(Path.GetExtension(p).ToLowerInvariant()).Contains(verb)).ToList();
        if (accepted.Count == 0)
            throw new ConversionException($"'{verb.Label}'을(를) 할 수 있는 파일이 없습니다.");

        var sorted = Paths.NaturalSort(accepted);
        var first = sorted[0];
        var dir = outputDir ?? Path.GetDirectoryName(Path.GetFullPath(first))!;
        var name = Path.GetFileNameWithoutExtension(first) + (sorted.Count > 1 ? $" 외 {sorted.Count - 1}개" : "");
        var output = Paths.Unique(dir, name, ".pdf");

        if (verb == Verbs.MergePdf) Qpdf.Merge(sorted, output);
        else PdfTools.ImagesToPdf(sorted, output);
        return output;
    }

    /// <summary>한글·Office 문서를 원래 프로그램으로 열어 다른 형식으로 저장한다.</summary>
    private void SaveDocument(string input, string output, string target)
    {
        var ext = Path.GetExtension(input).ToLowerInvariant();
        switch (Verbs.EngineFor(ext))
        {
            case Engine.Hancom:
                office.HancomSaveAs(input, output, target.ToUpperInvariant());
                break;
            case Engine.Word:
                office.WordSaveAs(input, output, target == "pdf" ? 17 : 16);
                break;
            case Engine.Excel:
                office.ExcelSaveAs(input, output, target == "pdf" ? 0 : 51);
                break;
            case Engine.PowerPoint:
                office.PowerPointSaveAs(input, output, target == "pdf" ? 32 : 24);
                break;
            default:
                throw new ConversionException($"{ext} 파일은 문서로 변환할 수 없습니다.");
        }
        if (!File.Exists(output))
            throw new ConversionException("변환 결과 파일이 만들어지지 않았습니다.");
    }

    private static List<string> ConvertImage(string input, string dir, string name, string format, int angle = 0)
    {
        var frames = ImageTools.LoadFrames(input);
        var outDir = frames.Count == 1 ? dir : Paths.UniqueDirectory(dir, $"{name} ({format.ToUpperInvariant()})");
        var digits = Math.Max(2, frames.Count.ToString().Length);
        var outputs = new List<string>();
        for (var i = 0; i < frames.Count; i++)
        {
            var fileName = frames.Count == 1 ? name : $"{name}-{(i + 1).ToString().PadLeft(digits, '0')}";
            var output = Paths.Unique(outDir, fileName, "." + format);
            if (angle != 0)
                frames[i] = new System.Windows.Media.Imaging.TransformedBitmap(frames[i], new System.Windows.Media.RotateTransform(angle));
            if (format == "png") ImageTools.SavePng(frames[i], output);
            else ImageTools.SaveJpeg(frames[i], output);
            outputs.Add(output);
        }
        return outputs;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { /* 임시 파일이라 남아도 무방 */ }
    }
}
