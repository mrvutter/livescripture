using System.Diagnostics;
using LiveScripture.Core;

// Runs sermon-style sentences through the detectors with the church's real Bibles
// and checks what comes out. Exit code 0 = all passed. Prints only references, never Bible text.
Console.OutputEncoding = System.Text.Encoding.UTF8;
var sw = Stopwatch.StartNew();
BibleLibrary.StoreFolder = null;   // a check: read the Bibles, keep no copies
var lib = BibleLibrary.LoadDefault();
Console.WriteLine($"Bibles loaded: {string.Join(", ", lib.Versions.Select(v => $"{v.Abbrev} ({v.VerseCount:N0} verses)"))} in {sw.ElapsedMilliseconds} ms");
foreach (var p in lib.Problems) Console.WriteLine("  problem: " + p);

// "guard": before publishing, make sure no line written in these test files copies a modern version: flags any
// 6 words in a row found in a modern version's text and nowhere in the KJV. Prints file, line and version only.
if (args.Length >= 1 && args[0] == "guard")
{
    static IEnumerable<ulong> Runs(string text)
    {
        var w = SpokenText.Words(text);
        for (int i = 0; i + 6 <= w.Length; i++)
        {
            ulong h = 14695981039346656037;
            foreach (var x in w.Skip(i).Take(6)) foreach (char c in x + " ") h = (h ^ c) * 1099511628211;
            yield return h;
        }
    }
    var kjvRuns = lib.Reference is { } k ? k.AllVerses().SelectMany(v => Runs(v.Text)).ToHashSet() : new HashSet<ulong>();
    var modern = lib.Versions.Where(v => v != lib.Reference).Select(v => (v.Abbrev, Runs: v.AllVerses().SelectMany(x => Runs(x.Text)).ToHashSet())).ToList();
    int lines = 0, flagged = 0;
    foreach (var file in Directory.GetFiles(AppContext.BaseDirectory + "../../../", "*.cs"))
        foreach (var (line, no) in File.ReadLines(file).Select((l, i) => (l, i + 1)))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line, "\"([^\"]{12,})\""))
            {
                lines++;
                var runs = Runs(m.Groups[1].Value).Where(r => !kjvRuns.Contains(r)).ToList();
                foreach (var (abbrev, set) in modern)
                    if (runs.Any(set.Contains)) { flagged++; Console.WriteLine($"COPY  {Path.GetFileName(file)}:{no} shares 6+ words in a row with {abbrev}"); }
            }
    Console.WriteLine($"guard: {lines} quoted lines checked, {flagged} flagged");
    return flagged == 0 ? 0 : 1;
}
if (args.Length >= 1 && args[0] == "sweep") return Reading.Sweep(lib);
if (args.Length >= 1 && args[0] == "versions")
{
    int bad = 0;
    foreach (var (label, got, want) in Versions.Run(lib)) if (got != want) { bad++; Console.WriteLine($"FAIL  {label}: {got}   (wanted {want})"); }
    Console.WriteLine($"{bad} wrong");
    return bad;
}
if (args.Length >= 1 && args[0] == "pieces") return Reading.Pieces(lib);
if (args.Length >= 1 && args[0] == "asked") return Reading.Asked(lib);
sw.Restart();
var quotes = QuoteMatcher.Build(lib.Versions);
Console.WriteLine($"Quote index: {quotes.Entries:N0} entries in {sw.ElapsedMilliseconds} ms, memory {GC.GetTotalMemory(true) / 1048576} MB");
sw.Restart();
var keys = KeywordMatcher.Build(lib.Versions);
Console.WriteLine($"Keyword index: {keys.Terms:N0} words over {keys.VerseCount:N0} verses in {sw.ElapsedMilliseconds} ms, memory {GC.GetTotalMemory(true) / 1048576} MB");


int pass = 0, fail = 0;
void Expect(string label, IEnumerable<string> got, params string[] want)
{
    var g = got.ToList();
    bool ok = want.Length == g.Count && want.Zip(g).All(p => p.First == p.Second);
    if (ok) pass++; else fail++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {label}\n      got [{string.Join(" | ", g)}]{(ok ? "" : $"  wanted [{string.Join(" | ", want)}]")}");
}

// --- Spoken references: each sentence on a fresh finder so the "recently shown" memory doesn't interfere.
(string Say, string[] Want)[] said =
{
    ("Church, turn with me to John chapter three verse sixteen.", new[] { "John 3:16 said" }),
    ("Let's read Romans 8:28 together.", new[] { "Romans 8:28 said" }),
    ("Romans eight twenty eight says all things work together", new[] { "Romans 8:28 said" }),
    ("first Corinthians thirteen four through seven", new[] { "1 Corinthians 13:4-7 said" }),
    ("open your Bibles to 1st Corinthians chapter 13", new[] { "1 Corinthians 13 said" }),
    ("Psalm one hundred and nineteen verse one hundred and five", new[] { "Psalms 119:105 said" }),
    ("Psalm twenty three", new[] { "Psalms 23 said" }),
    ("the book of Philippines four thirteen", new[] { "Philippians 4:13 said" }),
    ("John 316 is the gospel in a nutshell", new[] { "John 3:16 said" }),
    ("look at second Timothy 3 16 and 17", new[] { "2 Timothy 3:16-17 said" }),
    ("Revelations chapter twenty one verse four", new[] { "Revelation 21:4 said" }),
    ("Isaiah 40 31, they that wait upon the Lord", new[] { "Isaiah 40:31 said" }),
    ("first John one nine", new[] { "1 John 1:9 said" }),
    ("Hebrews 11 and verse 1", new[] { "Hebrews 11:1 said" }),
    // Everyday words that are also book names must NOT trigger on their own
    ("I had a job interview at 9 and Mark was there with 2 friends", Array.Empty<string>()),
    ("the numbers 3 and 4 don't matter, acts of kindness do", Array.Empty<string>()),
    ("James 1 5 if any of you lack wisdom", new[] { "James 1:5 said" }),
    ("Job chapter 19 verse 25", new[] { "Job 19:25 said" }),
    ("one John wrote this letter to the church", Array.Empty<string>()),
    ("Genesis 99 does not exist", Array.Empty<string>()),
};
foreach (var (say, want) in said)
{
    var f = new ScriptureFinder(lib, null);
    Expect($"\"{say}\"", f.OnFinal(say).Select(d => $"{d.Ref.Display} {d.KindLabel}"), want);
}

// --- Reference split across two sentences, and a follow-up "verse 31" in the same chapter.
{
    var f = new ScriptureFinder(lib, null);
    var a = f.OnFinal("So turn with me to the book of Romans");
    var b = f.OnFinal("chapter eight verse twenty eight.");
    Expect("split across sentences", a.Concat(b).Select(d => $"{d.Ref.Display} {d.KindLabel}"), "Romans 8:28 said");
    var c = f.OnFinal("And now drop down to verse thirty one.");
    Expect("follow-up verse in same chapter", c.Select(d => $"{d.Ref.Display} {d.KindLabel}"), "Romans 8:31 same chapter");
    var again = f.OnFinal("Romans 8:28 again");
    Expect("a verse named again is reported again", again.Select(d => d.Ref.Display), "Romans 8:28");
}

// --- A Bible version named aloud.
foreach (var (label, got, want) in Versions.Run(lib)) Expect("version: " + label, new[] { got }, want);

// --- Reading a passage one verse at a time.
foreach (var (label, got, want) in Reading.Follow(lib)) Expect("reading: " + label, new[] { got }, want);

// --- Quotes without a reference, in several versions' wording.
(string Say, string Want)[] quoted =
{
    ("and the pastor said the Lord is my shepherd I shall not want he maketh me to lie down in green pastures", "Psalms 23:1-2"),
    ("for God so loved the world that he gave his one and only Son that whoever believes in him", "John 3:16"),
    ("I can do all things through Christ which strengtheneth me", "Philippians 4:13"),
    ("trust in the Lord with all your heart and lean not on your own understanding", "Proverbs 3:5"),
    ("we went to the shops and then we had lunch with the family after the service", ""),
};
foreach (var (say, want) in quoted)
{
    var f = new ScriptureFinder(lib, quotes);
    var got = f.OnFinal(say).Where(d => d.Kind == DetectionKind.Quoted).Select(d => d.Ref.Display);
    Expect($"quote: \"{say[..Math.Min(50, say.Length)]}...\"", got, want == "" ? Array.Empty<string>() : new[] { want });
}

// --- A second quote straight after an earlier one must still be found (the earlier one must not hide it).
{
    var f = new ScriptureFinder(lib, quotes);
    var got = new List<string>();
    foreach (var line in new[] {
        "Turn with me to Romans eight twenty eight.",
        "Now drop down to verse thirty one. If God be for us, who can be against us?",
        "Trust in the Lord with all your heart and lean not on your own understanding." })
        got.AddRange(f.OnFinal(line).Select(d => $"{d.Ref.Display} {d.KindLabel}"));
    Expect("sermon flow: said, follow-up, quote, quote", got, "Romans 8:28 said", "Romans 8:31 same chapter", "Proverbs 3:5 quoted");
}

// --- Drafts arrive word by word: a reference still being spoken must never be suggested early.
foreach (var full in new[] { "turn to Romans eight twenty eight please", "Psalm one hundred and nineteen verse one hundred and five is my favourite" })
{
    var f = new ScriptureFinder(lib, quotes);
    var words = full.Split(' ');
    var got = new List<string>();
    for (int n = 1; n <= words.Length; n++) got.AddRange(f.OnDraft(string.Join(' ', words.Take(n))).Select(d => d.Ref.Display));
    Expect($"growing draft: \"{full}\"", got, full.Contains("Romans") ? "Romans 8:28" : "Psalms 119:105");
}

// --- Every version holds the right verse (checked by a word in it, text not printed), including joined verses.
foreach (var v in lib.Versions)
{
    string Txt(int b, int c, int vs) => v.GetVerseOrJoined(b, c, vs)?.Text.ToLowerInvariant() ?? "";
    bool ok = Txt(43, 3, 16).Contains("world") && Txt(1, 1, 1).Contains("created") && Txt(19, 23, 1).Contains("shepherd")
              && Txt(66, 22, 21).Contains("grace") && Txt(1, 1, 7).Length > 0;
    if (ok) pass++; else fail++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {v.Abbrev}: John 3:16, Genesis 1:1, Psalm 23:1, Revelation 22:21 hold the right words; Genesis 1:7 found (joined or not)");
}

// --- Which version was the pastor reading? Feed each version's own wording of a verse and expect that version back
//     (or "no clear winner" where versions share the wording).
{
    var f = new ScriptureFinder(lib, quotes);
    var r = new ScriptureRef(45, 12, 2, 2);   // Romans 12:2 differs a lot between versions
    int right = 0, tie = 0, wrong = 0;
    foreach (var v in lib.Versions)
    {
        var heardWords = SpokenText.Words(v.GetVerseOrJoined(45, 12, 2)!.Value.Text);
        var pick = f.ClosestVersion(r, heardWords);
        if (pick == v.Abbrev) right++; else if (pick == null) tie++; else wrong++;
    }
    bool ok = wrong == 0 && right >= 6;
    if (ok) pass++; else fail++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  closest version for Romans 12:2 read in each version: {right} right, {tie} tied, {wrong} wrong");
}

// --- Straight to the screen: what would go live, sentence by sentence (lines from the church's own test on 20 December).
void Live(string label, (bool Final, string Text)[] heard, params string[] want)
{
    var f = new ScriptureFinder(lib, quotes, keys);
    Expect("live: " + label, heard.SelectMany(h => h.Final ? f.OnFinal(h.Text) : f.OnDraft(h.Text)).Where(d => d.GoesLive).Select(d => d.Ref.Display), want);
}
Live("five and seventeen", new[] { (true, "Amen. Second Corinthians five and seventeen.") }, "2 Corinthians 5:17");
Live("everyday-word book with 'chapter'", new[] { (true, "Open to Acts chapter two and thirty eight.") }, "Acts 2:38");
Live("references from the test", new[] { (true, "Romans chapter six verse ten."), (true, "Hmm."), (true, "Genesis two verse seventeen."), (true, "So."),
    (true, "Revelations five verse ten."), (true, "The."), (true, "Ecclesiastes five verse seventeen.") }, "Romans 6:10", "Genesis 2:17", "Revelation 5:10", "Ecclesiastes 5:17");
Live("named again later counts again", new[] { (true, "Revelations five verse ten."), (true, "Romans 8:28."), (true, "Revelation five verse ten.") }, "Revelation 5:10", "Romans 8:28", "Revelation 5:10");
Live("quoted first, then named", new[] { (true, "For God so loved the world that He gave His only begotten Son."), (true, "That is John three sixteen.") }, "John 3:16");
Live("draft then final is one call", new[] { (false, "turn to John three sixteen with me"), (false, "turn to John three sixteen with me please"), (true, "Turn to John three sixteen with me please, church.") }, "John 3:16");
Live("not called again by the next sentence", new[] { (true, "John fourteen fourteen."), (true, "Okay."), (true, "I'm gonna give you my all.") }, "John 14:14");
Live("split by a pause", new[] { (true, "Turn to second Corinthians chapter five verse"), (true, "seventeen.") }, "2 Corinthians 5:17");
Live("next verse, same chapter", new[] { (true, "John three sixteen."), (true, "Now look at verse seventeen.") }, "John 3:16", "John 3:17");
Live("verse stays with its own book", new[] { (true, "John 3:16 and then verse 18, and also Romans 8:1.") }, "John 3:16", "John 3:18", "Romans 8:1");
Live("chapter alone waits for the verse", new[] { (true, "Turn with me to Psalm twenty three.") });
Live("two chapters are not a verse", new[] { (true, "We are reading Romans eight and nine this week.") });
Live("quotes wait for a person", new[] { (true, "And the Bible says, the Lord shall fight for you."), (true, "And Jesus wept.") });
Live("spoken book names still work", new[] { (true, "Song of Solomon two verse four."), (true, "Psalm twenty three verse one.") }, "Song of Solomon 2:4", "Psalms 23:1");
{   // A typed short form heard in speech ("song") needs a chapter and a verse, so ordinary talk brings up no card at all.
    var f = new ScriptureFinder(lib, quotes, keys);
    Expect("live: 'song one more time' is not Song of Solomon", f.OnFinal("Let's sing that song one more time.").Select(d => d.Ref.Display));
}

// --- Smart keyword search: the two lines from the church's real test (paraphrased, and "quiver" misheard as "squiver").
{
    var f = new ScriptureFinder(lib, quotes, keys);
    var got = new List<string>();
    foreach (var line in new[] {
        "All the days of your life is blessed. Your going out is blessed. Your coming in is blessed. In the name of Jesus Christ.",
        "I'm talking about kids of children. It's a blessed is the man that has a squiver. Five of them say they shall speak to the enemy at the gates." })
        got.AddRange(f.OnFinal(line).Select(d => $"{d.Ref.Display} {d.KindLabel}"));
    Expect("real test, paraphrased: going out / coming in blessed; quiver full of them", got, "Deuteronomy 28:6 sounds like", "Psalms 127:5 sounds like");
}

// --- Paraphrased and loosely quoted verses, each on its own: how many land on the right verse (by either search).
{
    (string Say, string Want)[] loose =
    {
        ("God has not given us a spirit of fear but of power and of love and a sound mind", "2 Timothy 1:7"),
        ("no weapon formed against you shall prosper", "Isaiah 54:17"),
        ("I can do everything through Christ who gives me strength", "Philippians 4:13"),
        ("cast all your cares on him because he cares for you", "1 Peter 5:7"),
        ("weeping may last for a night but joy comes in the morning", "Psalms 30:5"),
        ("be still and know that I am God", "Psalms 46:10"),
        ("my God shall supply all your needs according to his riches in glory", "Philippians 4:19"),
        ("faith comes by hearing and hearing by the word of God", "Romans 10:17"),
        ("the thief comes to steal kill and destroy but I came that you might have life more abundantly", "John 10:10"),
        ("train up a child in the way he should go and when he is old he won't depart from it", "Proverbs 22:6"),
        ("delight yourself in the Lord and he'll give you the desires of your heart", "Psalms 37:4"),
        ("those who wait on the Lord shall renew their strength they'll mount up on wings like eagles", "Isaiah 40:31"),
        ("Jesus said I am the why the truth and the life no one comes to the farther except through me", "John 14:6"),
        ("children are a heritage from the Lord the fruit of the womb is his reward", "Psalms 127:3"),
        ("with long life will I satisfy him and show him my salvation", "Psalms 91:16"),
        ("the steps of a good man are ordered by the Lord", "Psalms 37:23"),
        ("greater is he that is in you than he that is in the world", "1 John 4:4"),
        ("let not your heart be troubled you believe in God believe also in me", "John 14:1"),
        ("for God so loved the world that he gave his only son that whoever believes in him should not perish", "John 3:16"),
        ("the Lord is my light and my salvation whom shall I fear", "Psalms 27:1"),
        ("trust in the Lord with all your heart and don't lean on your own understanding", "Proverbs 3:5"),
        ("if my people who are called by my name will humble themselves and pray and seek my face", "2 Chronicles 7:14"),
        ("love is patient love is kind it does not envy it does not boast", "1 Corinthians 13:4"),
        ("all things work together for good to them that love God", "Romans 8:28"),
        ("he was wounded for our transgressions he was bruised for our iniquities", "Isaiah 53:5"),
        ("the name of the Lord is a strong tower the righteous run into it and they are safe", "Proverbs 18:10"),
        ("I know the plans I have for you says the Lord plans to prosper you and not to harm you", "Jeremiah 29:11"),
        ("come to me all you that are weary and heavy laden and I will give you rest", "Matthew 11:28"),
        ("ask and it shall be given seek and you shall find knock and the door will be opened", "Matthew 7:7"),
        ("he restores my soul he leads me in the paths of righteousness for his name's sake", "Psalms 23:3"),
        ("the effectual fervent prayer of a righteous man availeth much", "James 5:16"),
        ("seek first the kingdom of God and his righteousness and all these things will be added to you", "Matthew 6:33"),
        ("whatever you ask in prayer believing you will receive", "Matthew 21:22"),
    };
    int right = 0, wrongVerse = 0; var missed = new List<string>(); var wrongs = new List<string>();
    foreach (var (say, want) in loose)
    {
        var f = new ScriptureFinder(lib, quotes, keys);
        var d = f.OnFinal(say);
        if (d.Count == 0) { missed.Add(want); continue; }
        // A quote that runs into the next verse is fine if it starts on the right one.
        if (d.Any(x => x.Ref.Display == want || x.Ref.Display.StartsWith(want + "-"))) right++;
        else { wrongVerse++; wrongs.Add($"{want} -> {string.Join(",", d.Select(x => x.Ref.Display))}"); }
    }
    bool ok = wrongVerse == 0 && right >= loose.Length * 0.8;
    if (ok) pass++; else fail++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  paraphrased quotes: {right} of {loose.Length} found, {wrongVerse} wrong verse");
    if (missed.Count > 0) Console.WriteLine($"      missed: {string.Join(", ", missed)}");
    if (wrongs.Count > 0) Console.WriteLine($"      wrong: {string.Join("; ", wrongs)}");
}

// --- Ordinary sermon talk, fed in order as one sermon (sentences can combine), must not produce cards.
{
    string[] talk =
    {
        "Good morning church, it's good to see everybody here today.",
        "Please turn off your phones and greet the person next to you.",
        "Last week we talked about how to raise children in a godly home.",
        "I remember when I was a young man growing up in my father's house.",
        "The youth meeting will be on Friday evening at six o'clock.",
        "Let us bow our heads and pray together.",
        "God is good all the time and all the time God is good.",
        "My wife and I went to the market and we saw a man selling fish.",
        "If you are visiting with us for the first time, we want to welcome you.",
        "The Bible says a lot about money and how we handle it.",
        "When the enemy comes against your family you have to stand firm in prayer.",
        "We are going to take up the offering now, give cheerfully.",
        "Give the Lord a hand clap of praise.",
        "Thank you choir for that wonderful song.",
        "I want you to open your heart to the word this morning.",
        "The children's ministry will dismiss after worship.",
        "Turn to your neighbour and say neighbour you are blessed.",
        "I want to talk to you this morning about the faithfulness of God in difficult seasons.",
        "When I was in university I didn't have money for food, but God made a way.",
        "The devil is a liar and we will not be moved by what we see.",
        "Many of you have been praying for a breakthrough in your marriage.",
        "My mother used to wake up at four in the morning to pray for her children.",
        "Faith is not a feeling, faith is a decision to trust God.",
        "We serve a God who keeps his promises from generation to generation.",
        "There are people in this room who have been waiting for a miracle for years.",
        "The pastor's conference starts next Thursday and registration is still open.",
        "Our building project is almost complete, thank you for your generous giving.",
        "I believe this is your season of harvest and restoration.",
        "Sometimes the storm is not to destroy you but to build you.",
        "David was just a shepherd boy when he faced the giant.",
        "Moses led the people out of Egypt through the wilderness.",
        "The prodigal son came back home and his father ran to meet him.",
        "Joseph went from the pit to the palace.",
        "Jesus fed the five thousand with two fish and five loaves.",
        "The disciples were afraid in the storm but Jesus was sleeping in the boat.",
        "Some of you are carrying guilt and shame that Jesus already paid for.",
        "The blood of Jesus still speaks today.",
        "Your past does not define your future.",
        "Let's give God a shout of praise in this house.",
        "If you need prayer the ministers will be at the altar after service.",
        "We are a family and we look out for one another.",
        "The enemy wants to steal your joy and your peace.",
        "Your children will serve the Lord and your house will be blessed.",
        "I see doors opening for you this year in Jesus name.",
        "Raise your hands and receive the anointing right now.",
        "God is not finished with you yet.",
        "There is power in the name of Jesus.",
        "Don't let anybody tell you that you cannot make it.",
        "The Holy Spirit is our comforter and our helper.",
        "Worship is not just a song, it is a lifestyle.",
        "Grace is the unmerited favour of God.",
        "He picked me up and turned my life around.",
        "As we close let us stand to our feet and lift our hands.",
    };
    var f = new ScriptureFinder(lib, quotes, keys);
    // Two of these lines do tell a verse in other words; since 1.3.4 the app finds it, which is right and not a stray.
    var told = new HashSet<string> { "Luke 15:20", "John 14:26" };
    var cards = talk.SelectMany(t => f.OnFinal(t).Where(d => !told.Contains(d.Ref.Display)).Select(d => $"{d.Ref.Display} {d.KindLabel} <- \"{t}\"")).ToList();
    bool ok = cards.Count <= 2;
    if (ok) pass++; else fail++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {talk.Length} sentences of ordinary sermon talk in a row: {cards.Count} stray card(s) (allowed: 2)");
    foreach (var c in cards) Console.WriteLine("      " + c);
    foreach (var c in cards) Console.WriteLine("      " + c);

    // Nothing in ordinary talk may reach the projector by itself. Asked again with a chapter already open, as in a real
    // sermon (then "verse N" alone counts), and as drafts cut off at every word, which is how live speech arrives.
    string[] numbers =
    {
        "I told Mark two and then three things about it.",
        "He was seen by the numbers five and ten on the list.",
        "We have services at eight and ten on Sunday.",
        "Job one and two are already finished.",
        "John two and three people came to see me.",
        "He acts two and four years old sometimes.",
        "Mark five and twenty people came forward.",
        "We had five and seventeen people in the two services.",
        "Every verse of this song blesses me.",
        "The first verse of the hymn, and then the chorus.",
        "I gave James ten and he gave me five back.",
        "Ruth three and a half years ago was in this church.",
        "We read one chapter every day for thirty days.",
        "Peter one day came to my office at two thirty.",
        "Read the book of Romans this week, all sixteen chapters.",
        "We are in Matthew five and six this month.",
    };
    var live = new List<string>();
    void Watch(string how, ScriptureFinder w, IEnumerable<string> lines, bool drafts)
    {
        foreach (var t in lines)
        {
            var words = t.Split(' ');
            if (drafts) for (int n = 2; n < words.Length; n++)
                foreach (var d in w.OnDraft(string.Join(' ', words.Take(n)))) if (d.GoesLive) live.Add($"{how}, half heard: {d.Ref.Display} <- \"{string.Join(' ', words.Take(n))}\"");
            foreach (var d in w.OnFinal(t)) if (d.GoesLive) live.Add($"{how}: {d.Ref.Display} <- \"{t}\"");
        }
    }
    var all = talk.Concat(numbers).ToArray();
    Watch("cold", new ScriptureFinder(lib, quotes, keys), all, false);
    Watch("cold", new ScriptureFinder(lib, quotes, keys), all, true);
    var warm = new ScriptureFinder(lib, quotes, keys); warm.OnFinal("Turn to Romans chapter eight verse twenty eight."); warm.OnFinal("Amen.");
    Watch("chapter open", warm, all, true);
    if (live.Count == 0) pass++; else fail++;
    Console.WriteLine($"{(live.Count == 0 ? "PASS" : "FAIL")}  ordinary talk never goes live by itself: {all.Length} sentences, 3 ways, {live.Count} went up");
    foreach (var c in live.Distinct()) Console.WriteLine("      " + c);
}

// --- Speed of one detection pass (what runs after every sentence).
{
    var f = new ScriptureFinder(lib, quotes, keys);
    sw.Restart();
    for (int i = 0; i < 200; i++) f.OnFinal($"and so in the passage we read that the Lord is good and his mercy endures number {i}");
    Console.WriteLine($"Detection speed: {sw.Elapsed.TotalMilliseconds / 200:F2} ms per sentence");
}

// --- Sermon notes made from the raw transcript.
{
    void Is(string what, string got, string want)
    {
        if (got == want) pass++; else fail++;
        Console.WriteLine($"{(got == want ? "PASS" : "FAIL")}  notes: {what}" + (got == want ? "" : $"\n      got  {got}\n      want {want}"));
    }
    string One(string line) => SermonNotes.Build(new[] { "[10:00:00] " + line }, new DateTime(2026, 12, 20), lib).Paragraphs[0].Text;
    Is("numbered book and range", One("Second Timothy two three to four, New King James Version says."), "2 Timothy 2:3-4, New King James Version says.");
    Is("chapter and verse", One("Turn with me to John chapter three verse sixteen."), "Turn with me to John 3:16.");
    Is("following verse", One("Romans eight twenty eight is for you. Now drop down to verse thirty one."), "Romans 8:28 is for you. Now drop down to Romans 8:31.");
    Is("already written, singular Psalm", One("Psalm 144:1 NKJV says, \"Blessed be the Lord.\""), "Psalm 144:1 NKJV says, \"Blessed be the Lord.\"");
    Is("quotes kept around it", One("He opened \"Isaiah fifty three five\" and wept."), "He opened \"Isaiah 53:5\" and wept.");
    Is("never joins two sentences", One("We read Romans five. Two things stand out."), "We read Romans 5. Two things stand out.");
    Is("ordinary numbers left alone", One("I gave James ten and he gave me five back."), "I gave James ten and he gave me five back.");
    Is("stumbles and fillers", One("um the the Lord is, uh, good and and holy holy holy."), "The Lord is, good and holy holy holy.");
    var n = SermonNotes.Build(new[]
    {
        "[23:59:50] Turn to Romans chapter eight.",
        "            >> Romans 8 (pastor said the reference)   from: \"Turn to Romans chapter eight.\"",
        "            >> Romans 8:20 (pastor said the reference)   from: \"(still being spoken) look at verse twenty\"",
        "[00:00:05] Look at verse twenty eight.",
        "            >> Romans 8:28 (pastor read or quoted this)   from: \"all things work together for good to those who love God\"",
        "            >> Proverbs 3:5 (pastor read this — closest wording: nkjv)   from: \"Trust in the Lord with all your heart and lean not on your own understanding.\"",
        "            >> Isaiah 48:1 (pastor read this — closest wording: niv)   from: \"Not in your own name, but in the name of the line of Judah.\"",
        "            >> Acts 7:36 (sounds like this verse (key words match))   from: \"Moses\"",
    }, new DateTime(2026, 12, 20), lib);
    Is("half-heard numbers dropped, chapter folded into its verse", string.Join("; ", n.Named.Select(m => m.Ref.Display)), "Romans 8:28");
    Is("recognised verses kept apart, guesses left out", string.Join("; ", n.Recognised.Select(m => m.Ref.Display)), "Proverbs 3:5");
    Is("service past midnight", $"{(n.End - n.Start).TotalSeconds}", "15");
    Is("'twenty, four' heard as 24, then 20:4 is read", SermonNotes.Build(new[]
    {
        "[10:00:00] Deuteronomy 24, NKJV.",
        "            >> Deuteronomy 24 (pastor said the reference)   from: \"Deuteronomy 24, NKJV.\"",
        "[10:00:06] For the Lord your God is He who goes with you to fight for you against your enemies to save you.",
        "            >> Deuteronomy 20:4 (pastor read or quoted this)   from: \"For the Lord your God is He who goes with you to fight for you against your enemies to save you.\"",
    }, new DateTime(2026, 12, 20), lib) is var dt ? $"{dt.Paragraphs[0].Text[..21]} | {string.Join("; ", dt.Named.Select(m => m.Ref.Display))} | {dt.Recognised.Count}" : "", "Deuteronomy 20:4, NKJ | Deuteronomy 20:4 | 0");
    Is("'verse eighteen' follows the chapter that was on the screen", SermonNotes.Build(new[]
    {
        "[10:00:00] Turn to Romans chapter eight.",
        "[10:01:00] Now look at verse eighteen.",
        "            >> John 3:18 (same chapter, verse mentioned)   from: \"Now look at verse eighteen.\"",
    }, new DateTime(2026, 12, 20), lib).Paragraphs[^1].Text, "Now look at John 3:18.");
    if (args.Length == 2)   // make notes from a real transcript: <raw.txt> <output folder>
    {
        var real = SermonNotes.FromFile(args[0], lib);
        File.WriteAllText(Path.Combine(args[1], "notes.txt"), real.ToText());
        File.WriteAllText(Path.Combine(args[1], "for-ai.txt"), real.ToAiText());
        real.SaveWord(Path.Combine(args[1], "notes.docx"));
    }
}

foreach (var (label, ok) in HardCases.Run(lib, quotes, keys))   // hard test set: its scores are counted
{
    if (ok) pass++; else fail++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {label}");
}
HoldOut.Run(lib, quotes, keys);
Fresh.Run(lib, quotes, keys);
Fresh2.Run(lib, quotes, keys);     // our own second hard set: report only

foreach (var (label, ok) in Meaning.Run(lib, quotes, keys, showExam: args.Contains("exam")))   // verses told in other words
{
    if (ok) pass++; else fail++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {label}");
}

Console.WriteLine($"\n{pass} passed, {fail} failed");
return fail == 0 ? 0 : 1;
