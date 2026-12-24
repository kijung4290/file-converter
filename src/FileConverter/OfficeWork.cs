using System.IO.Compression;
using System.Xml.Linq;
using System.Windows.Media.Imaging;

namespace FileConverter;

internal static class OfficeWork
{
    internal record Change(string Before, string After, long Size, DateTime Modified)
    {
        public Change Reverse() => new(After, Before, Size, Modified);
    }

    private static string Date(string path)
    {
        if (Verbs.ImageExts.Contains(Path.GetExtension(path).ToLowerInvariant()))
        {
            try
            {
                using var stream = File.OpenRead(path);
                var metadata = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Metadata as BitmapMetadata;
                if (DateTime.TryParse(metadata?.DateTaken, out var date)) return date.ToString("yyyyMMdd");
            }
            catch (Exception e) when (e is NotSupportedException or FileFormatException or ArgumentException) { }
        }
        return File.GetLastWriteTime(path).ToString("yyyyMMdd");
    }

    internal static List<Change> Plan(List<string> files, JobOptions o)
    {
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<Change>();
        int number = 0;
        foreach (var path in Paths.NaturalSort(files))
        {
            var info = new FileInfo(path);
            var name = Path.GetFileNameWithoutExtension(path);
            if (o.Find.Length > 0) name = name.Replace(o.Find, o.Replace);
            name = (o.Date ? Date(path) + "_" : "") + o.Prefix + name + o.Suffix + (o.Number ? $"_{++number:D3}" : "");
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.EndsWith('.') || name.EndsWith(' ') || System.Text.RegularExpressions.Regex.IsMatch(name, @"^(CON|NUL|PRN|AUX|LPT[0-9]|COM[0-9])(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new ConversionException("사용할 수 없는 파일명입니다. " + name);
            var target = Path.Combine(info.DirectoryName!, name + info.Extension);
            if (target == path) continue;
            if (!targets.Add(target) || File.Exists(target) || Directory.Exists(target))
                throw new ConversionException("이름이 겹칩니다. " + target);
            result.Add(new(path, target, info.Length, info.LastWriteTimeUtc));
        }
        if (result.Count == 0) throw new ConversionException("바뀌는 파일명이 없습니다.");
        return result;
    }

    internal static void Move(List<Change> changes)
    {
        var done = new Stack<Change>();
        try
        {
            foreach (var change in changes)
            {
                var info = new FileInfo(change.Before);
                if (!info.Exists || info.Length != change.Size || info.LastWriteTimeUtc != change.Modified)
                    throw new ConversionException("미리보기 이후 파일이 변경되었습니다. " + change.Before);
                File.Move(change.Before, change.After);
                done.Push(change);
            }
        }
        catch (Exception e)
        {
            var failed = new List<string>();
            foreach (var c in done)
                try { File.Move(c.After, c.Before); } catch { failed.Add(c.After); }
            if (failed.Count > 0) throw new ConversionException(e.Message + " 복원하지 못한 파일 " + string.Join(", ", failed));
            throw;
        }
    }

    internal static string Excel(List<string> files, string? folder)
    {
        var dest = Paths.Unique(folder ?? Path.GetDirectoryName(files[0])!, "파일 목록", ".xlsx");
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
        {
            void Part(string path, XElement xml)
            {
                using var stream = zip.CreateEntry(path).Open();
                xml.Save(stream, SaveOptions.DisableFormatting);
            }
            XNamespace content = "http://schemas.openxmlformats.org/package/2006/content-types";
            XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
            XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace s = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            Part("[Content_Types].xml", new(content + "Types",
                new XElement(content + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(content + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(content + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))));
            XElement Link(string type, string target) => new(rel + "Relationships", new XElement(rel + "Relationship",
                new XAttribute("Id", "rId1"), new XAttribute("Type", r.NamespaceName + "/" + type), new XAttribute("Target", target)));
            Part("_rels/.rels", Link("officeDocument", "xl/workbook.xml"));
            Part("xl/_rels/workbook.xml.rels", Link("worksheet", "worksheets/sheet1.xml"));
            Part("xl/workbook.xml", new(s + "workbook", new XAttribute(XNamespace.Xmlns + "r", r),
                new XElement(s + "sheets", new XElement(s + "sheet", new XAttribute("name", "파일 목록"), new XAttribute("sheetId", 1), new XAttribute(r + "id", "rId1")))));
            XElement Row(params object[] values) => new(s + "row", values.Select(v => v is long
                ? new XElement(s + "c", new XElement(s + "v", v))
                : new XElement(s + "c", new XAttribute("t", "inlineStr"), new XElement(s + "is", new XElement(s + "t", v)))));
            var records = Paths.NaturalSort(files).Select(f => new FileInfo(f)).ToList();
            Part("xl/worksheets/sheet1.xml", new(s + "worksheet",
                new XElement(s + "sheetViews", new XElement(s + "sheetView", new XAttribute("workbookViewId", 0),
                    new XElement(s + "pane", new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"), new XAttribute("state", "frozen")))),
                new XElement(s + "cols", new[] { 40, 14, 19, 24, 85 }.Select((w, i) => new XElement(s + "col",
                    new XAttribute("min", i + 1), new XAttribute("max", i + 1), new XAttribute("width", w), new XAttribute("customWidth", 1)))),
                new XElement(s + "sheetData", Row("파일명", "확장자", "용량(바이트)", "수정일", "전체 경로"),
                    records.Select(f => Row(f.Name, f.Extension, f.Length, f.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"), f.FullName))),
                new XElement(s + "autoFilter", new XAttribute("ref", $"A1:E{records.Count + 1}"))));
        }
        using var file = new FileStream(dest, FileMode.CreateNew, FileAccess.Write);
        output.Position = 0;
        output.CopyTo(file);
        return dest;
    }
}
