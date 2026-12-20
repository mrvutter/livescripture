using System.Text;
using System.Text.RegularExpressions;

namespace LiveScripture.Core;

/// <summary>Turns transcript text into simple tokens: lower-case words, digits, and ":" between numbers.</summary>
public static class SpokenText
{
    static readonly Regex ChapterVerse = new(@"(\d+)\s*[:.]\s*(\d+)", RegexOptions.Compiled);
    static readonly Regex Range = new(@"(\d+)\s*[-–—]\s*(\d+)", RegexOptions.Compiled);

    public static List<string> Tokenize(string text)
    {
        var t = text.ToLowerInvariant();
        t = ChapterVerse.Replace(t, "$1 : $2");
        t = Range.Replace(t, "$1 - $2");
        var sb = new StringBuilder(t.Length);
        foreach (var ch in t)
        {
            if (char.IsLetterOrDigit(ch) || ch == ':' || ch == '-' ) sb.Append(ch);
            else if (ch == '\'' || ch == '’') { /* drop: "paul's" -> "pauls" */ }
            else sb.Append(' ');
        }
        var raw = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var toks = new List<string>(raw.Length);
        foreach (var w in raw)
        {
            if (w == "-" || w == ":") { toks.Add(w); continue; }
            // "twenty-eight" -> "twenty eight"; keep "1st"
            foreach (var part in w.Split('-', StringSplitOptions.RemoveEmptyEntries)) toks.Add(part);
        }
        // "first corinthians" -> "1 corinthians" (only right before a numbered book's name)
        for (int i = 0; i + 1 < toks.Count; i++)
            if (Books.OrdinalWords.TryGetValue(toks[i], out var d) && Books.NumberedBaseNames.Contains(toks[i + 1]))
                toks[i] = d;
        return toks;
    }

    static readonly Dictionary<string, int> Units = new()
    {
        ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9,
        ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16,
        ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19,
        ["first"] = 1, ["second"] = 2, ["third"] = 3, ["fourth"] = 4, ["fifth"] = 5, ["sixth"] = 6, ["seventh"] = 7, ["eighth"] = 8, ["ninth"] = 9, ["tenth"] = 10,
    };
    static readonly Dictionary<string, int> Tens = new()
    {
        ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fourty"] = 40, ["fifty"] = 50, ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90,
    };

    /// <summary>Reads a number at toks[i]: "16", "sixteen", "twenty eight", "one hundred and nineteen", "a hundred".
    /// Returns (value, tokens used) or (0, 0).</summary>
    public static (int Value, int Used) ReadNumber(IReadOnlyList<string> toks, int i)
    {
        if (i >= toks.Count) return (0, 0);
        var w = toks[i];
        if (w.Length <= 4 && w.All(char.IsDigit)) return (int.Parse(w), 1);
        if (w.Length > 2 && char.IsDigit(w[0]) && (w.EndsWith("st") || w.EndsWith("nd") || w.EndsWith("rd") || w.EndsWith("th"))
            && int.TryParse(w[..^2], out var ord)) return (ord, 1);

        int j = i, value = 0;
        // hundreds: "one hundred", "a hundred", "hundred"
        if (j < toks.Count && (Units.ContainsKey(toks[j]) || toks[j] == "a") && j + 1 < toks.Count && toks[j + 1] == "hundred")
        {
            value = toks[j] == "a" ? 100 : Units[toks[j]] * 100; j += 2;
            if (j < toks.Count && toks[j] == "and") j++;
            var (rest, used) = ReadTensUnits(toks, j);
            if (used > 0) { value += rest; j += used; }
            else if (toks[j - 1] == "and") j--; // "a hundred and" followed by nothing numeric: give back the "and"
            return (value, j - i);
        }
        var (v, u) = ReadTensUnits(toks, j);
        return (v, u);
    }

    static (int, int) ReadTensUnits(IReadOnlyList<string> toks, int j)
    {
        if (j >= toks.Count) return (0, 0);
        if (Tens.TryGetValue(toks[j], out var t))
        {
            if (j + 1 < toks.Count && Units.TryGetValue(toks[j + 1], out var u) && u < 10 && !toks[j + 1].EndsWith("th") && toks[j + 1] != "first" && toks[j + 1] != "second" && toks[j + 1] != "third")
                return (t + u, 2);
            return (t, 1);
        }
        if (Units.TryGetValue(toks[j], out var un)) return (un, 1);
        return (0, 0);
    }

    /// <summary>Plain word list for quote matching: lower-case letters and digits only.</summary>
    public static string[] Words(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.ToLowerInvariant())
            sb.Append(char.IsLetterOrDigit(ch) ? ch : ch == '\'' || ch == '’' ? '\0' : ' ');
        return sb.ToString().Replace("\0", "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
