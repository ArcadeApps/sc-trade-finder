using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace TradeFinder.Features.PriceReports;

public record Box(int X0, int Y0, int X1, int Y1)
{
    public double Center => (X0 + X1) / 2.0;
    public int Width => X1 - X0;
    public int Height => Math.Max(1, Y1 - Y0);
}

public record Word(string Text, Box Bbox, Word[]? Symbols = null);
public record Scan(int Width, Word[] Words);

internal static class Recognition
{
    public static async Task<Scan> Read(string path, CancellationToken token)
    {
        if (new FileInfo(path).Length > 20 * 1024 * 1024)
            throw new InvalidDataException("Choose a screenshot under 20 MB.");
        var executable = "tesseract";
        if (OperatingSystem.IsWindows())
        {
            var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Tesseract-OCR", "tesseract.exe");
            executable = File.Exists(installed) ? installed : "tesseract.exe";
        }
        using var process = new Process
        {
            StartInfo = new(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList = { path, "stdout", "-l", "eng", "--psm", "11", "-c", "hocr_char_boxes=1", "hocr" }
            }
        };
        process.Start();
        using var cancellation = token.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { }
        });
        var output = process.StandardOutput.ReadToEndAsync(token);
        var errors = process.StandardError.ReadToEndAsync(token);
        await process.WaitForExitAsync(token);
        var error = await errors;
        if (process.ExitCode != 0) throw new InvalidDataException(error.Trim());
        return Parse(await output);
    }

    private static Scan Parse(string hocr)
    {
        using var reader = XmlReader.Create(new StringReader(hocr), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
        var xml = XDocument.Load(reader);
        static Box Bounds(XElement node)
        {
            var match = Regex.Match((string?)node.Attribute("title") ?? "", @"(?:bbox|x_bboxes) (\d+) (\d+) (\d+) (\d+)");
            if (!match.Success) throw new InvalidDataException("Missing OCR word coordinates.");
            int Get(int index) => int.Parse(match.Groups[index].Value);
            return new(Get(1), Get(2), Get(3), Get(4));
        }
        var page = xml.Descendants().First(x => (string?)x.Attribute("class") == "ocr_page");
        var words = page.Descendants().Where(x => (string?)x.Attribute("class") == "ocrx_word").Select(x =>
        {
            var letters = x.Elements().Select(c => new Word(c.Value, Bounds(c))).ToArray();
            return new Word(letters.Length == 0 ? x.Value.Trim() : string.Concat(letters.Select(l => l.Text)), Bounds(x), letters);
        });
        return new(Bounds(page).Width, words.ToArray());
    }
}
