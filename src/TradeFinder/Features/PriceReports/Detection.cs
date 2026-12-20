using System.Globalization;
using System.Text.RegularExpressions;

namespace TradeFinder.Features.PriceReports;

public enum Context { Terminal, Station, Inventory }
public record Detection(int Id, string Source, string Side, decimal? Price, bool Unavailable, string Evidence);

public static class DetectionEngine
{
    private sealed record Row(double Y, int Height)
    {
        public List<Word> Words { get; } = [];
        public string Text => string.Join(" ", Words.Select(w => w.Text));
    }

    private static Row[] Rows(IEnumerable<Word> words)
    {
        List<Row> rows = [];
        foreach (var word in words.OrderBy(w => w.Bbox.Y0))
        {
            if (string.IsNullOrWhiteSpace(word.Text)) continue;
            var height = word.Bbox.Height;
            var y = (word.Bbox.Y0 + word.Bbox.Y1) / 2.0;
            var row = rows.Find(r => Math.Abs(r.Y - y) < Math.Min(r.Height, height) * 0.6);
            if (row == null) rows.Add(row = new(y, height));
            row.Words.Add(word);
        }
        foreach (var row in rows) row.Words.Sort((a, b) => a.Bbox.X0.CompareTo(b.Bbox.X0));
        return rows.OrderBy(r => r.Y).ToArray();
    }

    private static string PriceText(Row row)
    {
        const string suffix = @"(?i)/\s*[s5]\s*[c¢]+\s*u\b";
        if (!Regex.IsMatch(row.Text, suffix)) return row.Text;
        // A wide, square currency glyph can look like a 1. Preserve genuine leading digits.
        static string Correct(Word word)
        {
            if (!word.Text.StartsWith('1') || word.Symbols is not { Length: > 1 } letters) return word.Text;
            var first = letters[0].Bbox;
            var widths = letters.Skip(1).Where(l => Regex.IsMatch(l.Text, @"^\d$")).Select(l => l.Bbox.Width).Order().ToArray();
            return widths.Length > 0 && first.Width >= first.Height * .8 && first.Width > widths[widths.Length / 2] * 1.1
                ? "¤" + word.Text[1..] : word.Text;
        }
        return Regex.Replace(string.Join(" ", row.Words.Select(Correct)), suffix, "/SCU");
    }

    private static decimal? Price(Row[] rows, Word? heading)
    {
        HashSet<decimal> labelled = [], column = [], decimals = [];
        const string amount = @"\d+(?:(?:,\s*| )\d{3})*(?:\.\d{1,2})?";
        static void Add(HashSet<decimal> set, string text)
        {
            if (decimal.TryParse(text.Replace(",", "").Replace(" ", ""), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var value) && value is > 0 and <= 1_000_000_000_000)
                set.Add(value);
        }
        foreach (var row in rows)
        {
            var text = PriceText(row);
            if (Regex.IsMatch(text, @"(?i)\b(total|balance|wallet|transaction)\b")) continue;
            foreach (var pattern in new[] { @"(?i)(?:price|unit cost)\s*[:=]?\s*(\d[\d, ]*(?:\.\d{1,2})?)",
                @"(?i)(" + amount + @")\s*(?:a?uec|/\s*scu)" })
                foreach (Match m in Regex.Matches(text, pattern)) Add(labelled, m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, amount))
            {
                var after = text[(m.Index + m.Length)..];
                if (m.Value.Contains('.') && !Regex.IsMatch(after, @"(?i)^\s*(?:scu|cscu|units?|%|/)")) Add(decimals, m.Value);
            }
            if (heading == null) continue;
            foreach (var w in row.Words)
                if (heading.Bbox.Center >= w.Bbox.X0 - row.Height && heading.Bbox.Center <= w.Bbox.X1 + row.Height)
                    Add(column, w.Text);
        }
        var best = labelled.Count > 0 ? labelled : column.Count > 0 ? column : decimals;
        return best.Count == 1 ? best.Single() : null;
    }

    public static List<Detection> Detect(Scan scan, Dictionary<int, string> commodities, Context context, string side)
    {
        var catalog = commodities.Select(pair => (Id: pair.Key, Name: Terminal.Normalize(pair.Value)))
            .Where(item => item.Name.Length > 0).OrderByDescending(item => item.Name.Length).ToArray();
        List<Detection> results = [];
        foreach (var panel in new[] { Context.Inventory, Context.Station })
        {
            if (context != Context.Terminal && context != panel) continue;
            var rows = Rows(scan.Words.Where(w => context != Context.Terminal ||
                w.Bbox.Center < scan.Width / 2.0 == (panel == Context.Inventory)));
            List<(int Start, int End, int Id)> anchors = [];
            for (int i = 0; i < rows.Length; i++)
            {
                var current = Terminal.Normalize(rows[i].Text);
                var next = i + 1 < rows.Length && rows[i + 1].Y - rows[i].Y < rows[i].Height * 2.5
                    ? Terminal.Normalize(rows[i + 1].Text) : "";
                var wrapped = current + next;
                // A wrapped name must start on this row, or it can steal the preceding price.
                var match = catalog.FirstOrDefault(c => wrapped.IndexOf(c.Name, StringComparison.Ordinal) is var start &&
                    start >= 0 && start < current.Length);
                if (match.Name == null) continue;
                int end = current.Contains(match.Name) ? i : i + 1;
                anchors.Add((i, end, match.Id));
                i = end;
            }
            var heading = rows.Take(anchors.FirstOrDefault().Start).SelectMany(r => r.Words)
                .FirstOrDefault(w => Regex.IsMatch(w.Text, "(?i)^(price|cost)$"));
            for (int i = 0; i < anchors.Count; i++)
            {
                var (start, end, id) = anchors[i];
                var limit = i + 1 == anchors.Count ? rows.Length : anchors[i + 1].Start;
                var section = rows[start..limit].Where(r => r.Y - rows[end].Y < rows[end].Height * 6).ToArray();
                var evidence = string.Join("\n", section.Select(r => r.Text));
                bool unavailable = Regex.IsMatch(evidence,
                    @"(?i)\b(cannot sell|can['’]?t sell|not sellable|not accepted|cannot buy|unavailable|[o0]ut\s+of\s+stock|no (?:demand|stock)|insufficient demand)\b");
                var price = Price(section, heading);
                var source = panel.ToString();
                var index = results.FindIndex(r => r.Source == source && r.Id == id);
                if (index < 0) results.Add(new(id, source, panel == Context.Inventory ? "sell" : side, price, unavailable, evidence));
                else
                {
                    var previous = results[index];
                    results[index] = previous with
                    {
                        Price = previous.Price == price ? price : null,
                        Unavailable = previous.Unavailable || unavailable,
                        Evidence = previous.Evidence + "\n" + evidence
                    };
                }
            }
        }
        return results;
    }
}
