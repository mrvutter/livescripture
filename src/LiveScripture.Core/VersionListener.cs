using System.Text.RegularExpressions;

namespace LiveScripture.Core;

/// <summary>
/// Hears the pastor name a Bible version: "NIV", "N I V", "the New Living Translation says", "give me the Amplified".
/// Names that can only be a version count wherever they are said. Names that are also everyday words ("the message",
/// "good news", "amplified") count with "version", "translation" or "Bible" after them, or when they are plainly asked for.
/// The last one named in a sentence wins. A sentence is read again and again while it is spoken; each naming counts once.
/// </summary>
public sealed class VersionListener
{
    const RegexOptions Opt = RegexOptions.Compiled | RegexOptions.CultureInvariant;
    const string Kind = "(?:version|translation|bible|edition)s?";

    const string NotMine = "(?<! (?:this|my|your|his|her|our|their|todays|a) )";   // "in this message, Bible verses..."

    // Everything is matched against the plain words with one space between them and one at each end.
    static readonly (string Abbrev, Regex Rx)[] Certain = Make(new (string, string)[]
    {
        // Letters, joined or spelled out. The voice engine sometimes hears the first N as "an".
        ("NKJV", "(?:an k ?|n ?k ?)(?:j|g) ?(?:v|b)s?"), ("NIV", "n ?i ?vs?|an i v"), ("NLT", "n ?l ?ts?|an l ?t"),
        ("GNT", "g ?n ?ts?"), ("AMPC", "amp c|a ?m ?p ?c"), ("AMP", "a m p"), ("MSG", "m ?s ?g"), ("KJV", "k ?(?:j|g) ?(?:v|b)s?"),
        // Full names.
        ("NKJV", $"new king jame?s(?: {Kind})?"),
        ("KJV", $"king jame?s(?: {Kind})?(?! (?:i|1|the|of|himself|was|had|commissioned|ordered|authori[sz]ed|asked|and his) )|authori[sz]ed version"),
        ("NIV", $"new international {Kind}"), ("NLT", $"new living {Kind}"),
        ("GNT", NotMine + $"good news {Kind}|todays english version"),
        ("AMPC", $"amplified (?:{Kind} )?classic(?: {Kind})?|classic amplified(?: {Kind})?|amp classic"),
        ("AMP", $"(?:amplified|amp) (?:{Kind})(?! classic )"), ("MSG", NotMine + $"message {Kind}"),
        // Versions the app does not have: named so the operator can be told why nothing changed.
        ("ESV", "e ?s ?v|english standard version"), ("NASB", "n ?a ?s ?b|new american standard(?: bible| version)?"),
        ("NRSV", "n ?r ?s ?v|new revised standard version"), ("RSV", "(?<! new )(?:r ?s ?v|revised standard version)"), ("CSB", "c ?s ?b|christian standard bible"),
        ("CEV", "c ?e ?v|contemporary english version"), ("TLB", "t ?l ?b|(?<! new )living bible"), ("TPT", "t ?p ?t|passion translation"),
    });

    // Everyday words. Only the app's own versions; one that is wrongly let through would change the screen.
    static readonly (string Abbrev, string Name, bool Risky)[] Everyday =
    {
        ("AMP", "amplified", false), ("AMP", "amp", false), ("NLT", "new living", false), ("NIV", "new international", false),
        ("MSG", "message", true), ("GNT", "good news", true),
    };
    // "We will see that in the message" is telling, not asking: "you", "we" and "I" count only after "can", "let" or "want".
    const string Polite = "(?:(?:okay|ok|so|now|and|please|media|just|let me|let us|lets|(?:can|could|will|would) (?:you|we|i)|(?:i|we) want(?: you| us)? to|kindly|quickly|also|pastor|church) )*";
    const string Ask = "(?:give|show|read|see|put|use|open|switch|change|go|try|check|take|have|get|look|bring|display|say)";
    const string Thing = "(?:(?:me|us|it|that|this|at|up|over|back|verse|verses|chapter|scripture|passage|the|same|again|out|now|for|screen|on|[0-9]+) )*";
    const string End = "(?:(?:please|now|too|also|again|instead|for me|for us|media|church) )*$";
    static readonly (string Abbrev, Regex Rx)[] Asked = Everyday.Select(e => (e.Abbrev, new Regex(
        e.Risky
        // "read it in the message", "switch to good news", "John 3 16 in the message". Not "listen to the message", "share the good news".
        ? $"^ {Polite}{Ask} {Thing}(?:in|to|from) (?:the )?(?<n>{e.Name}) {End}|[0-9] (?:in|from) (?:the )?(?<n>{e.Name}) {End}"
        // "give me the amplified", "in the amplified", "the amplified says", "Amplified please", "Romans 8 28 amplified".
        : $"^ {Polite}(?:{Ask} {Thing}(?:in |to |from |with )?)?(?:the )?(?<n>{e.Name}) {End}|[0-9] (?:in |from )?(?:the )?(?<n>{e.Name}) {End}"
          + $"| (?:in|from|to) (?:the )?(?<n>{e.Name}) {End}| the (?<n>{e.Name}) (?:says|reads|puts it|renders|calls|has it|tells us) ", Opt))).ToArray();

    // Named only to be turned down: "not the NIV", "don't use the NIV". "Why don't we read the NIV" is asking for it.
    static readonly Regex Refused = new(@"(?: not(?: in| from| the| using| use| to)*| instead of(?: the)?| rather than(?: the)?|(?<! why)(?: dont| do not| never)(?: [a-z]+){1,2}?(?: in| from| to)?(?: the)?) $", Opt);

    static (string, Regex)[] Make((string Abbrev, string Rx)[] list) => list.Select(x => (x.Abbrev, new Regex($" (?<n>{x.Rx})(?= )", Opt))).ToArray();

    int _done;            // namings already acted on in the sentence being spoken
    string? _last;

    /// <summary>The sentence ended without any finished text: the next one starts fresh.</summary>
    public void SentenceOver() { _done = 0; _last = null; }

    /// <summary>The version newly asked for in the sentence still being spoken, or null.</summary>
    public string? OnDraft(string text) => New(Named(text, draft: true));

    /// <summary>The version newly asked for in a finished sentence, or null.</summary>
    public string? OnFinal(string text)
    {
        var v = New(Named(text, draft: false));
        SentenceOver();
        return v;
    }

    string? New(List<string> named)
    {
        if (named.Count == 0) return null;
        bool isNew = named.Count > _done || named[^1] != _last;
        _done = Math.Max(_done, named.Count); _last = named[^1];
        return isNew ? named[^1] : null;
    }

    /// <summary>Every version named in this text, in the order said.</summary>
    public static List<string> Named(string text, bool draft = false)
    {
        var found = new List<(int At, int End, string Abbrev)>();
        int offset = 0;
        foreach (var sentence in Regex.Split(text, @"(?<=[.!?;])\s+(?!\p{L}\b[.\s])"))   // "N. I. V." stays in one piece
        {
            var words = " " + string.Join(' ', SpokenText.Words(sentence)) + " ";
            foreach (var (abbrev, rx) in Certain)
                foreach (Match m in rx.Matches(words)) Add(abbrev, m.Groups["n"]);
            // Being asked for is known only once the sentence is finished: "in the amplified" may go on to "voice of...".
            if (!draft)
                foreach (var (abbrev, rx) in Asked)
                    if (rx.Match(words) is { Success: true } m) Add(abbrev, m.Groups["n"]);
            offset += words.Length;

            void Add(string abbrev, Group g)
            {
                int end = g.Index + g.Length;
                // The last words of a draft may still grow: "A M P" into "A M P C", "King James" into "King James the First".
                if (draft && end >= words.Length - 1 && (abbrev == "AMP" || g.Value.StartsWith("king"))) return;
                if (Refused.IsMatch(words[..g.Index])) return;
                found.Add((offset + g.Index, offset + end, abbrev));
            }
        }
        // "New King James" also holds "King James", "N K J V" also "K J V": the longer name is the one that was said.
        return found.Where(f => !found.Any(o => o != f && o.At <= f.At && o.End >= f.End && (o.End - o.At > f.End - f.At)))
            .Distinct().OrderBy(f => f.At).Select(f => f.Abbrev).ToList();
    }
}
