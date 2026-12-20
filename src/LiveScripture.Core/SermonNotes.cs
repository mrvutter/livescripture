using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace LiveScripture.Core;

/// <summary>
/// Turns the raw transcript (one line per phrase, with times) into readable notes: paragraphs, spoken references
/// written properly ("Second Timothy two three to four" becomes "2 Timothy 2:3-4") and a list of the scriptures.
/// Built only from the raw lines, so notes can also be made from a sermon saved earlier or cut short by a power cut.
/// It tidies, it does not rewrite: the preacher's words stay as they were heard.
/// </summary>
public sealed class SermonNotes
{
    public sealed record Mention(DateTime Time, ScriptureRef Ref);
    /// <summary>A paragraph. Heading is a clock time, set about every ten minutes. References sit between \u0001 and \u0002.</summary>
    public sealed record Paragraph(DateTime Time, string? Heading, string Marked)
    {
        public string Text => Marked.Replace("\u0001", "").Replace("\u0002", "");
    }

    public DateTime Start { get; private set; }
    public DateTime End { get; private set; }
    public List<Paragraph> Paragraphs { get; } = new();
    /// <summary>Verses the preacher named.</summary>
    public List<Mention> Named { get; } = new();
    /// <summary>Verses the app recognised from their wording. Usually right, but a person should look.</summary>
    public List<Mention> Recognised { get; } = new();
    public int WordCount { get; private set; }

    static readonly Regex Spoken = new(@"^\[(\d\d):(\d\d):(\d\d)\] (.*)$", RegexOptions.Compiled);
    static readonly Regex FoundLine = new(@"^\s+>> (.+?) \((.+?)\)(?:   from: ""(.*)"")?$", RegexOptions.Compiled);
    static readonly Regex SentenceEnd = new(@"(?<=[.!?])\s+", RegexOptions.Compiled);
    static readonly Regex Filler = new(@"\b(?:um+|uh+|uhm+|erm+)\b[,.]?\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    // Only small joining words: "the the" is a stumble, but "holy holy holy" is worship.
    static readonly Regex Stumble = new(@"\b(the|a|an|to|and|of|in|is|it|i|we|you|he|she|they|for|but|with|on|at|so|if|my|your|our|his)(?: \1\b)+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static SermonNotes Build(IEnumerable<string> rawLines, DateTime day, BibleLibrary? lib)
    {
        var limits = lib?.Reference;
        var n = new SermonNotes();
        var lines = new List<(DateTime Time, string Text, List<ScriptureRef> SameChapter)>();
        var named = new List<Mention>();
        var recognised = new List<Mention>();
        var last = day.Date;
        var parser = new ReferenceDetector(limits);
        foreach (var raw in rawLines)
        {
            if (Spoken.Match(raw) is { Success: true } m)
            {
                var t = last.Date + new TimeSpan(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));
                if (lines.Count > 0 && t < last.AddHours(-12)) t = t.AddDays(1);   // past midnight
                last = t;
                var text = m.Groups[4].Value.Trim();
                if (text.Length > 0) lines.Add((t, text, new List<ScriptureRef>()));
            }
            else if (FoundLine.Match(raw) is { Success: true } f)
            {
                // Verses named while the sentence was still being spoken are read again below from the finished sentence,
                // so a half-heard number never gets into the notes.
                if (f.Groups[3].Value.StartsWith("(still being spoken)")) continue;
                var r = parser.Detect(f.Groups[1].Value).FirstOrDefault()?.Ref;
                if (r == null) continue;
                var tag = f.Groups[2].Value;
                if (tag.Contains("said the reference")) continue;   // read again below
                if (tag.Contains("same chapter")) { named.Add(new Mention(last, r)); if (lines.Count > 0) lines[^1].SameChapter.Add(r); }
                else if (tag.Contains("read") && ReadsLike(r, f.Groups[3].Value, lib)) recognised.Add(new Mention(last, r));   // "sounds like" is too much of a guess for notes
            }
        }
        if (lines.Count == 0) { n.Start = n.End = day; return n; }
        n.Start = lines[0].Time; n.End = lines[^1].Time;

        // 1. Clean each phrase and write its references properly.
        var detector = new ReferenceDetector(limits);
        var lastRef = DateTime.MinValue;
        var clean = new List<(DateTime Time, string Marked, int Words, double Pause)>();
        var prev = lines[0].Time;
        foreach (var (time, text, sameChapter) in lines)
        {
            if (time - lastRef > TimeSpan.FromMinutes(15)) detector = new ReferenceDetector(limits);   // "verse two" of what?
            var sb = new StringBuilder();
            foreach (var s in SentenceEnd.Split(Tidy(text)))
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Refine(s, detector, d =>
                {
                    var r = d.Ref;
                    // "Verse eighteen" during the service meant the chapter on the screen at that moment; that is what was noted down then.
                    if (d.Kind == DetectionKind.SameChapter && sameChapter.FirstOrDefault(x => x.VerseFrom == r.VerseFrom) is { } noted) r = noted;
                    if (r.WholeChapter && Misjoined(r, time, recognised) is { } meant) r = meant;
                    named.Add(new Mention(time, r)); lastRef = time;
                    return r;
                }));
            }
            int words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            // The time is when the phrase ended; about 2.5 words a second gives when it began.
            double pause = Math.Max(0, (time - prev).TotalSeconds - words / 2.5);
            if (sb.Length > 0) clean.Add((time, sb.ToString(), words, pause));
            prev = time;
            n.WordCount += words;
        }

        // 2. Paragraphs: at a real pause once there is enough text, never in the middle of a sentence unless silence was long.
        var para = new StringBuilder();
        int count = 0;
        DateTime began = n.Start, headed = DateTime.MinValue;
        void Close()
        {
            if (para.Length == 0) return;
            string? head = began - headed >= TimeSpan.FromMinutes(10) || headed == DateTime.MinValue ? Clock(began) : null;
            if (head != null) headed = began;
            n.Paragraphs.Add(new Paragraph(began, head, para.ToString()));
            para.Clear(); count = 0;
        }
        foreach (var (time, marked, words, pause) in clean)
        {
            bool sentenceDone = para.Length > 0 && ".!?\"”".Contains(para[^1]);
            if (pause >= 8 || sentenceDone && (count >= 45 && pause >= 2 || count >= 110)) Close();
            if (para.Length == 0) began = time; else para.Append(' ');
            para.Append(marked); count += words;
        }
        Close();

        // 3. The scripture lists: each passage once, in the order it first came up.
        foreach (var m in named.OrderBy(m => m.Time))
            if (!n.Named.Any(x => Covers(x.Ref, m.Ref))) n.Named.Add(m);
        // "Turn to Romans 8 … verse 28": the chapter on its own adds nothing once a verse in it was named.
        n.Named.RemoveAll(x => x.Ref.WholeChapter && n.Named.Any(y => !y.Ref.WholeChapter && y.Ref.Book == x.Ref.Book && y.Ref.Chapter == x.Ref.Chapter));
        foreach (var m in recognised)
            if (!n.Named.Concat(n.Recognised).Any(x => Covers(x.Ref, m.Ref))) n.Recognised.Add(m);
        return n;
    }

    /// <summary>Reads a saved transcript; its date comes from the file name ("Sermon 2026-12-20 1420.txt").</summary>
    public static SermonNotes FromFile(string path, BibleLibrary? lib)
    {
        var m = Regex.Match(Path.GetFileName(path), @"\d{4}-\d\d-\d\d");
        var day = m.Success && DateTime.TryParseExact(m.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : File.GetLastWriteTime(path).Date;
        return Build(File.ReadLines(path), day, lib);
    }

    static bool Covers(ScriptureRef a, ScriptureRef b) =>
        a.Book == b.Book && a.Chapter == b.Chapter && (a == b || !a.WholeChapter && !b.WholeChapter && a.VerseFrom <= b.VerseFrom && a.VerseTo >= b.VerseTo);

    /// <summary>"Deuteronomy twenty, four" is heard as chapter 24. When Deuteronomy 20:4 is then read out, 20:4 was meant.</summary>
    static ScriptureRef? Misjoined(ScriptureRef chapter, DateTime time, List<Mention> recognised) =>
        recognised.FirstOrDefault(m => m.Ref.Book == chapter.Book && m.Time >= time && m.Time <= time.AddSeconds(40)
            && (m.Ref.Chapter + m.Ref.VerseFrom == chapter.Chapter || $"{m.Ref.Chapter}{m.Ref.VerseFrom}" == $"{chapter.Chapter}"))?.Ref;

    /// <summary>True when most of a sentence that was heard really is that verse, in one of the versions. During the service a loose
    /// match is worth offering; in written notes it is just a wrong verse ("Subscribe to the channel" is not Isaiah 42:13).</summary>
    static bool ReadsLike(ScriptureRef r, string heard, BibleLibrary? lib)
    {
        if (lib == null) return true;
        var said = SentenceEnd.Split(heard).Append(heard).Select(SpokenText.Words).Where(w => w.Length >= 6).ToList();
        foreach (var bible in lib.Versions)
            for (int v = r.VerseFrom; v <= r.VerseTo; v++)
            {
                if (bible.GetVerseOrJoined(r.Book, r.Chapter, v) is not { } verse) continue;
                var text = SpokenText.Words(verse.Text);
                foreach (var w in said)
                {
                    int same = InOrder(w, text);
                    if (same >= 6 && same >= 0.7 * Math.Min(w.Length, text.Length)) return true;
                }
            }
        return false;
    }

    /// <summary>How many words the two share in the same order.</summary>
    static int InOrder(string[] a, string[] b)
    {
        var row = new int[b.Length + 1];
        foreach (var x in a)
            for (int j = 1, diag = 0; j <= b.Length; j++)
            {
                int up = row[j];
                row[j] = x == b[j - 1] ? diag + 1 : Math.Max(up, row[j - 1]);
                diag = up;
            }
        return row[b.Length];
    }

    static string Tidy(string text)
    {
        text = Stumble.Replace(Filler.Replace(text, ""), "$1").Trim();
        return text.Length > 0 && char.IsLower(text[0]) ? char.ToUpperInvariant(text[0]) + text[1..] : text;
    }

    /// <summary>Replaces each spoken reference in one sentence with its written form, marked for bold.</summary>
    static string Refine(string sentence, ReferenceDetector detector, Func<Detection, ScriptureRef> found)
    {
        var hits = detector.Detect(sentence);
        if (hits.Count == 0) return sentence;
        var words = Regex.Matches(sentence, @"\S+");
        var sb = new StringBuilder();
        int at = 0, w = 0;
        foreach (var d in hits)
        {
            var r = found(d);
            if (FindSpan(sentence, words, w, d.Heard) is not { } span) continue;
            sb.Append(sentence, at, span.From - at).Append('\u0001').Append(Written(r)).Append('\u0002');
            at = span.To; w = span.NextWord;
        }
        return sb.Append(sentence, at, sentence.Length - at).ToString();
    }

    static (int From, int To, int NextWord)? FindSpan(string s, MatchCollection words, int first, string heard)
    {
        var want = heard.Split(' ');
        for (int a = first; a < words.Count; a++)
            for (int b = a; b < words.Count && b < a + want.Length + 2; b++)
            {
                int from = words[a].Index, to = words[b].Index + words[b].Length;
                var toks = SpokenText.Tokenize(s[from..to]);
                if (toks.Count > want.Length) break;
                if (!toks.SequenceEqual(want)) continue;
                while (from < to && !char.IsLetterOrDigit(s[from])) from++;
                while (to > from && !char.IsLetterOrDigit(s[to - 1])) to--;
                return (from, to, b + 1);
            }
        return null;
    }

    /// <summary>"Psalm 23:1", as people write it, rather than "Psalms 23:1".</summary>
    public static string Written(ScriptureRef r) => r.Display.Replace("Psalms ", "Psalm ");

    static string Clock(DateTime t) => t.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant();
    string When => $"{Start.ToString("dddd d MMMM yyyy", CultureInfo.InvariantCulture)}, {Clock(Start)} to {Clock(End)}";
    const string Warning = "Written by the computer from live speech, so some words may be misheard.";

    // ---------------- Plain text ----------------

    public string ToText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("SERMON NOTES").AppendLine(When).AppendLine(Warning).AppendLine();
        void List(string head, List<Mention> l)
        {
            if (l.Count == 0) return;
            sb.AppendLine(head);
            foreach (var m in l) sb.AppendLine($"- {Written(m.Ref)} ({Clock(m.Time)})");
            sb.AppendLine();
        }
        List("SCRIPTURES MENTIONED", Named);
        List("READ OR QUOTED (recognised by the app, please check)", Recognised);
        sb.AppendLine("THE MESSAGE").AppendLine();
        foreach (var p in Paragraphs)
        {
            if (p.Heading != null) sb.AppendLine($"[{p.Heading}]");
            sb.AppendLine(p.Text).AppendLine();
        }
        return sb.ToString().TrimEnd() + Environment.NewLine;
    }

    const string AiRequest = """
        Please turn the church sermon below into clean sermon notes. It was written down by a computer while the preacher was speaking, so some words are misheard and some sentences are cut in odd places.

        Give me:
        1. A title and a short summary.
        2. The main points in order, each with a short explanation.
        3. The scriptures used, and what was said about each one.
        4. Nuggets: the best short, quotable lines, in the preacher's own words.
        5. Prayer points and things to do, if any were given.

        Correct obvious mishearings from the context. Leave out songs, announcements and repetition. Do not add teaching, stories or Bible verses that are not in the text. If something is unclear, write [unclear] instead of guessing. The scriptures marked "please check" were recognised by software and may be wrong.

        ----------------------------------------

        """;

    /// <summary>The notes with instructions on top, ready to paste into any AI assistant.</summary>
    public string ToAiText() => AiRequest.ReplaceLineEndings() + ToText();

    // ---------------- Word ----------------

    /// <summary>Writes a .docx (a zip of small XML files), so nothing needs Word installed.</summary>
    public void SaveWord(string path)
    {
        var b = new StringBuilder();
        static string X(string s) => SecurityElement.Escape(new string(s.Where(c => c >= ' ' || c == '\t').ToArray())) ?? "";
        static string Run(string s, bool bold = false) => s.Length == 0 ? "" : $"<w:r>{(bold ? "<w:rPr><w:b/></w:rPr>" : "")}<w:t xml:space=\"preserve\">{X(s)}</w:t></w:r>";
        void P(string style, string runs) => b.Append($"<w:p><w:pPr><w:pStyle w:val=\"{style}\"/></w:pPr>{runs}</w:p>");
        P("Title", Run("Sermon notes"));
        P("Small", Run(When + ". " + Warning));
        void List(string head, List<Mention> l)
        {
            if (l.Count == 0) return;
            P("Heading1", Run(head));
            foreach (var m in l) P("Scripture", Run(Written(m.Ref), true) + Run("   " + Clock(m.Time)));
        }
        List("Scriptures mentioned", Named);
        List("Read or quoted (recognised by the app, please check)", Recognised);
        P("Heading1", Run("The message"));
        foreach (var p in Paragraphs)
        {
            if (p.Heading != null) P("Heading2", Run(p.Heading));
            var runs = new StringBuilder();
            foreach (var part in p.Marked.Split('\u0001'))
            {
                int e = part.IndexOf('\u0002');
                if (e >= 0) runs.Append(Run(part[..e], true)).Append(Run(part[(e + 1)..])); else runs.Append(Run(part));
            }
            P("Normal", runs.ToString());
        }

        const string W = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"", Head = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";
        static string Style(string id, string name, int size, bool bold, string colour, int before, int after, bool next) =>
            $"<w:style w:type=\"paragraph\"{(id == "Normal" ? " w:default=\"1\"" : "")} w:styleId=\"{id}\"><w:name w:val=\"{name}\"/>{(id == "Normal" ? "" : "<w:basedOn w:val=\"Normal\"/>")}<w:qFormat/>" +
            $"<w:pPr>{(next ? "<w:keepNext/>" : "")}<w:spacing w:before=\"{before}\" w:after=\"{after}\" w:line=\"288\" w:lineRule=\"auto\"/>{(id.StartsWith("Heading") ? $"<w:outlineLvl w:val=\"{id[^1] - '1'}\"/>" : "")}</w:pPr>" +
            $"<w:rPr><w:rFonts w:ascii=\"Calibri\" w:hAnsi=\"Calibri\" w:cs=\"Calibri\"/>{(bold ? "<w:b/>" : "")}<w:color w:val=\"{colour}\"/><w:sz w:val=\"{size}\"/></w:rPr></w:style>";
        var files = new (string Name, string Xml)[]
        {
            ("[Content_Types].xml", Head + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/><Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/></Types>"),
            ("_rels/.rels", Head + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>"),
            ("word/_rels/document.xml.rels", Head + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>"),
            ("word/styles.xml", Head + $"<w:styles {W}>" + Style("Normal", "Normal", 23, false, "222222", 0, 160, false) + Style("Title", "Title", 44, true, "111111", 0, 60, true)
                + Style("Small", "Subtitle", 19, false, "666666", 0, 200, false) + Style("Heading1", "heading 1", 30, true, "0B5CAD", 320, 100, true)
                + Style("Heading2", "heading 2", 21, true, "777777", 200, 60, true) + Style("Scripture", "Scripture", 23, false, "222222", 0, 40, false) + "</w:styles>"),
            ("word/document.xml", Head + $"<w:document {W}><w:body>{b}<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1300\" w:right=\"1300\" w:bottom=\"1300\" w:left=\"1300\" w:header=\"700\" w:footer=\"700\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>"),
        };
        using var fs = File.Create(path);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        foreach (var (name, xml) in files)
        {
            using var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            w.Write(xml);
        }
    }
}
