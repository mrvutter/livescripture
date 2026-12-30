using LiveScripture.Core;

/// <summary>Bible versions named aloud: what must change the version, and what must leave it alone.</summary>
static class Versions
{
    static readonly (string Say, string Want)[] Heard =
    {
        // As the app's own voice engine wrote them down (Windows voices, 30 December 2026).
        ("N I V.", "NIV"), ("Give me an KJV.", "NKJV"), ("Give me NKJV.", "NKJV"), ("Can we see it in NLT, please?", "NLT"), ("Read it in the KJV.", "KJV"),
        ("Let us go to the Amplified.", "AMP"), ("A M P C.", "AMPC"), ("The message translation.", "MSG"), ("Good News Translation.", "GNT"),
        ("New Living Translation.", "NLT"), ("Give me the new international version.", "NIV"), ("King James Version.", "KJV"), ("New King James Version.", "NKJV"),
        ("What does the GNT say?", "GNT"), ("Msg.", "MSG"), ("John 3:16 in the AMP version.", "AMP"), ("Put it in the Amplified Classic.", "AMPC"),
        ("Let me see that in message.", "MSG"), ("Change it to N I V.", "NIV"), ("KJV, please.", "KJV"), ("Switch to New King James.", "NKJV"),
        ("An L T.", "NLT"), ("NLT.", "NLT"), ("Amp.", "AMP"), ("GNT.", "GNT"),
        // As asked for in a real session with another voice model, 30 December 2026.
        ("Okay, can you, let's take it to KJV", "KJV"), ("KJV, the KJV version.", "KJV,KJV"), ("John three verse twenty nine KJV", "KJV"),
        ("John 3 verse 29, the King James Version", "KJV"), ("The NIV version.", "NIV"), ("The NIV", "NIV"),
        // Other ways of saying them.
        ("N.I.V.", "NIV"), ("N. I. V.", "NIV"), ("Romans 8:28, NIV.", "NIV"), ("The NIV says it differently.", "NIV"), ("I like the NIV's wording.", "NIV"),
        ("Amplified version.", "AMP"), ("Amplified translation.", "AMP"), ("The Amplified Bible says", "AMP"), ("Amplified, please.", "AMP"), ("Romans 8:28 Amplified.", "AMP"),
        ("Give me the Amplified.", "AMP"), ("Can you put it in the Amplified for us?", "AMP"), ("The Amplified says it this way.", "AMP"), ("Amplified Bible Classic Edition.", "AMPC"),
        ("Message Bible.", "MSG"), ("Message version.", "MSG"), ("Read it in the Message.", "MSG"), ("Switch to the Message.", "MSG"), ("John 3:16 in the Message.", "MSG"),
        ("Good News Bible.", "GNT"), ("Let's read it in Good News.", "GNT"), ("New Living.", "NLT"), ("Let us see it in the New Living.", "NLT"), ("New International, please.", "NIV"),
        ("The King James says", "KJV"), ("Authorised version.", "KJV"), ("NKGV.", "NKJV"), ("Why don't we read the NIV?", "NIV"),
        ("Not NIV, KJV.", "KJV"), ("KJV, not NIV.", "KJV"), ("Give me NIV. No, NLT.", "NIV,NLT"), ("Not the message, the message translation.", "MSG"),
        ("ESV.", "ESV"), ("The Passion Translation says", "TPT"),
        // Must do nothing.
        ("The message today is about faith.", ""), ("Listen to the message.", ""), ("Did you get the message?", ""), ("Give me the message.", ""), ("The message.", ""),
        ("Share the good news.", ""), ("I have good news for you.", ""), ("Believe in the good news.", ""), ("Take the good news to your neighbour.", ""), ("Read the message on your phone.", ""),
        ("God has amplified your voice.", ""), ("His praise will be amplified.", ""), ("Speak in an amplified voice.", ""), ("In the amplified sound of heaven.", ""), ("The amp is too loud.", ""), ("Turn up the amp in the corner.", ""),
        ("We are living a new life.", ""), ("There is a new living hope in you.", ""), ("Our church is a new international family.", ""), ("In this message, Bible verses will help us.", ""),
        ("King James the First of England.", ""), ("King James commissioned it in 1604.", ""), ("James was a king and a priest.", ""), ("I don't use the NIV.", ""), ("They gave him an IV in hospital.", ""),
        ("Which version do you have?", ""), ("He gave us his own version of the story.", ""), ("I will send you a message.", ""), ("Someone here needs this message.", ""), ("The gospel means good news.", ""),
        ("You will see that in the message.", ""), ("What I want you to take from the message.", ""), ("In 2016 in the good news of God we rejoiced.", ""),
    };

    public static IEnumerable<(string Label, string Got, string Want)> Run(BibleLibrary lib)
    {
        foreach (var (say, want) in Heard) yield return ($"\"{say}\"", string.Join(",", VersionListener.Named(say)), want);

        var l = new VersionListener();
        string D(string s) => l.OnDraft(s) ?? "-"; string F(string s) => l.OnFinal(s) ?? "-";
        yield return ("heard while being said, then finished: once", $"{D("give me")} {D("give me the NIV")} {D("give me the NIV please")} {F("Give me the NIV, please.")}", "- NIV - -");
        yield return ("asked again in the next sentence: again", F("NIV."), "NIV");
        yield return ("one early look got it wrong: the finished sentence puts it right", $"{D("in the KJV")} {F("In the NKJV.")}", "KJV NKJV");
        yield return ("a name still growing waits", $"{D("in the king james")} {D("in the king james version")} {F("In the King James Version.")}", "- - KJV");
        yield return ("A M P may become A M P C", $"{D("read a m p")} {D("read a m p c")} {F("Read A M P C.")}", "- AMPC -");
        yield return ("changed his mind in one breath", $"{D("give me NIV")} {D("give me NIV no NLT")} {F("Give me NIV, no, NLT.")}", "NIV NLT -");
        l.SentenceOver();
        yield return ("a sentence that came to nothing is forgotten", $"{D("NIV")} {Over()} {F("NIV.")}", "NIV over NIV");
        string Over() { l.SentenceOver(); return "over"; }

        // Every verse of every Bible here, read aloud: none may change the version.
        int verses = 0; var wrong = new List<string>();
        foreach (var b in lib.Versions)
            for (int bk = 1; bk <= 66; bk++)
                for (int c = 1; c <= b.ChapterCount(bk); c++)
                    for (int v = 1; v <= b.VerseCountIn(bk, c); v++)
                        if (b.GetVerse(bk, c, v) is { } t) { verses++; if (VersionListener.Named(t) is { Count: > 0 } n) wrong.Add($"{b.Abbrev} {bk}:{c}:{v} {n[0]}"); }
        Console.WriteLine($"      {verses:N0} verses read aloud");
        yield return ("every verse of every Bible read aloud", $"{wrong.Count} false {string.Join("; ", wrong.Take(5))}".Trim(), "0 false");
    }
}
