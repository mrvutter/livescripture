using System.Text.RegularExpressions;
using LiveScripture.Core;

/// <summary>
/// A second, separate hard set written before the short-phrase search was designed, and never tuned on: it shows
/// whether improvements carry over to lines the search was not shaped around. Report only, like HardCases.
/// Lines are King James wording (public domain) or our own words. Only references are printed, never Bible text.
/// </summary>
static class HoldOut
{
    static (string Say, string[] Want) C(string say, params string[] want) => (say, want);

    internal static readonly (string Say, string[] Want)[] Short =
    {
        C("a merry heart doeth good like a medicine", "Proverbs 17:22"),
        C("be not afraid only believe", "Mark 5:36"),
        C("it is more blessed to give than to receive", "Acts 20:35"),
        C("the love of money is the root of all evil", "1 Timothy 6:10"),
        C("quench not the Spirit", "1 Thessalonians 5:19"),
        C("the Lord is my helper", "Hebrews 13:6"),
        C("I am the vine ye are the branches", "John 15:5"),
        C("I am the light of the world", "John 8:12", "John 9:5"),
        C("unto us a child is born", "Isaiah 9:6"),
        C("lo I am with you alway", "Matthew 28:20"),
        C("thou shalt not steal", "Exodus 20:15", "Deuteronomy 5:19", "Matthew 19:18", "Mark 10:19", "Luke 18:20", "Romans 13:9"),
        C("my sheep hear my voice", "John 10:27"),
        C("Abba Father", "Mark 14:36", "Romans 8:15", "Galatians 4:6"),
        C("a new commandment I give unto you", "John 13:34"),
        C("cast thy bread upon the waters", "Ecclesiastes 11:1"),
        C("the heavens declare the glory of God", "Psalms 19:1"),
        C("my peace I give unto you", "John 14:27"),
        C("lead us not into temptation", "Matthew 6:13", "Luke 11:4"),
        C("give us this day our daily bread", "Matthew 6:11"),
        C("hallowed be thy name", "Matthew 6:9", "Luke 11:2"),
        C("the meek shall inherit the earth", "Psalms 37:11", "Matthew 5:5"),
        C("Lazarus come forth", "John 11:43"),
        C("Father forgive them", "Luke 23:34"),
        C("a threefold cord is not quickly broken", "Ecclesiastes 4:12"),
        C("vanity of vanities", "Ecclesiastes 1:2", "Ecclesiastes 12:8"),
        C("there is no new thing under the sun", "Ecclesiastes 1:9"),
        C("the spirit indeed is willing but the flesh is weak", "Matthew 26:41", "Mark 14:38"),
        C("O death where is thy sting", "1 Corinthians 15:55"),
        C("I know that my redeemer liveth", "Job 19:25"),
        C("am I my brother's keeper", "Genesis 4:9"),
        C("I am that I am", "Exodus 3:14"),
        C("here am I send me", "Isaiah 6:8"),
        C("arise shine for thy light is come", "Isaiah 60:1"),
        C("fight the good fight of faith", "1 Timothy 6:12"),
        C("I have fought a good fight", "2 Timothy 4:7"),
        C("study to shew thyself approved", "2 Timothy 2:15"),
        C("resist the devil and he will flee from you", "James 4:7"),
        C("draw nigh to God", "James 4:8"),
        C("be ye holy for I am holy", "1 Peter 1:16"),
        C("God is light", "1 John 1:5"),
        C("bear ye one another's burdens", "Galatians 6:2"),
        C("rejoice in the Lord alway", "Philippians 4:4"),
        C("the whole armour of God", "Ephesians 6:11", "Ephesians 6:13"),
        C("the sword of the Spirit", "Ephesians 6:17"),
        C("salvation is of the Lord", "Jonah 2:9"),
        C("the righteous are bold as a lion", "Proverbs 28:1"),
    };

    internal static readonly (string Say, string[] Want)[] Brief =
    {
        C("When my car broke down on the express, I just said, the Lord is my helper, and a mechanic stopped.", "Hebrews 13:6"),
        C("Stop chasing money, my people, the love of money is the root of all evil, and I have seen it destroy families.", "1 Timothy 6:10"),
        C("Bring something small next week, because it is more blessed to give than to receive.", "Acts 20:35"),
        C("Laugh a little, a merry heart doeth good like a medicine, so don't frown all day.", "Proverbs 17:22"),
        C("When the doctor called with the result I heard a voice say be not afraid, only believe.", "Mark 5:36"),
        C("You young people, study to shew thyself approved, don't copy your friend's assignment.", "2 Timothy 2:15"),
        C("Resist the devil and he will flee from you, so stop entertaining him in your phone.", "James 4:7"),
        C("At my father's burial the pastor read, O death where is thy sting, and I felt peace.", "1 Corinthians 15:55"),
        C("Marriage needs God in the middle, because a threefold cord is not quickly broken.", "Ecclesiastes 4:12"),
        C("When God called, Isaiah answered, here am I, send me, and that should be our answer.", "Isaiah 6:8"),
        C("Even Jesus on the cross said Father forgive them, so who are you to keep that grudge?", "Luke 23:34"),
        C("Before every exam my mother would pray, lead us not into temptation, and then add her own points.", "Matthew 6:13", "Luke 11:4"),
        C("Put on the whole armour of God before you leave the house in the morning.", "Ephesians 6:11", "Ephesians 6:13"),
        C("My friend, there is no new thing under the sun, the same thing happened in my time.", "Ecclesiastes 1:9"),
        C("I told the landlord, I know that my redeemer liveth, and he looked at me like I was mad.", "Job 19:25"),
    };

    internal static readonly (string Say, string[] Want)[] Misheard =
    {
        C("a mary heart doeth good like a medicine", "Proverbs 17:22"),
        C("the love of money is the route of all evil", "1 Timothy 6:10"),
        C("resist the devil and he will flea from you", "James 4:7"),
        C("I know that my redeemer liveth", "Job 19:25"),
        C("here am eye send me", "Isaiah 6:8"),
        C("give us this day our daily bred", "Matthew 6:11"),
        C("the meek shall in herit the earth", "Psalms 37:11", "Matthew 5:5"),
        C("hollowed be thy name", "Matthew 6:9", "Luke 11:2"),
        C("study to show thy self approved", "2 Timothy 2:15"),
        C("the heavens declare the glory of god and the firm meant sheweth his handy work", "Psalms 19:1"),
    };

    internal static readonly (string Say, string[] Want)[] Paraphrase =
    {
        C("money love is where all kinds of evil start from", "1 Timothy 6:10"),
        C("giving is a bigger blessing than receiving, Jesus said it himself", "Acts 20:35"),
        C("a happy heart works like good medicine for the body", "Proverbs 17:22"),
        C("stand against the devil and he go run away from you", "James 4:7"),
        C("if you move nearer to God, he go move nearer to you", "James 4:8"),
        C("the sky is announcing how glorious God is, the heavens dey show his handiwork", "Psalms 19:1"),
    };

    /// <summary>Ordinary and church talk, including short church sayings that sound like scripture but quote no one verse.</summary>
    internal static readonly string[] Negatives =
    {
        "God is good.", "God is faithful.", "Jesus is Lord.", "Praise the Lord.", "The Lord is good.", "God bless you.",
        "Thank you Lord.", "To God be the glory.", "In Jesus mighty name we pray.", "God is able.", "God is great.",
        "He is worthy.", "Jesus loves you.", "God loves you.", "He did it again.",
        "God never fails.", "Only God can do it.", "Jesus is coming soon.",
        "Open your Bible.", "Let us pray.", "Lift up your hands.", "Clap for Jesus.", "Give him praise.",
        "He is a good father.",
        "Holy Spirit, we welcome you.", "The anointing is here.", "Somebody is getting healed right now.",
        "You are a child of God.", "I am blessed.", "I receive it.", "Amen and amen.",
        "Let the church say amen.", "Who is ready for a miracle?", "Your season has changed.", "It is your turn.",
        "This is my testimony.", "God is in this place.", "The presence of God is here.", "We give God the glory.",
        "Today is a good day.", "I love this church.", "We missed you last week.", "Welcome back from your trip.",
        "Please sit down.", "You may be seated.", "Stand up if you can.", "Turn off your phone.",
        "The microphone is not working.", "Can the sound man check the speakers?", "We will start at nine sharp.",
        "The meeting has been moved to Tuesday.", "Food will be served after the service.", "The car park is full.",
        "Please drive carefully on your way home.", "The rain is heavy today.", "There is traffic on the bridge.",
        "Light went off again last night.", "The generator needs fuel.", "School fees are due next week.",
        "My son just finished his exams.", "My daughter got admission to university.", "We are expecting a baby.",
        "Our sister is in the hospital, keep her in prayer.", "The wedding is on Saturday at noon.",
        "The funeral will hold in the village.", "Choir practice is on Thursday.", "The ushers are meeting after service.",
        "The youth will lead worship next month.", "The children are going on an excursion.", "Bring your Bible to class.",
        "We need volunteers for the cleaning team.", "The building fund is at sixty percent.", "Thank you for your support.",
        "Let us appreciate the media team.", "Turn to the person beside you and smile.", "Hug three people.",
        "Tell your neighbour, I am coming out.", "Say it with me, I am a winner.", "Repeat after me, no more sorrow.",
        "I don't know about you o, me I am grateful.", "If you are happy, clap your hands.", "Shout if you are blessed.",
        "Make some noise for the Lord.", "Who came with a testimony today?", "Let's hear from the visitors.",
        "My wife cooked jollof rice yesterday.", "I went to the market to buy tomatoes.", "The fuel price went up again.",
        "My phone fell into the water.", "He missed the bus this morning.", "She works at the bank.",
        "I called my mother on Sunday.", "We travelled by road to Ibadan.", "The light bill is too high.",
        "My boss gave me a promotion.", "The exam results are out.", "I met him at the airport.",
        "We watched the match on Saturday.", "The road is bad after the rain.", "I bought a new shirt for Christmas.",
        "The kids are on holiday.", "Grandma turned ninety last week.", "We had a power cut during the meeting.",
        "God will make a way.", "God will settle you.", "Your helpers will locate you.", "No weapon will touch you this year.",
        "The best is yet to come.",
        "Your enemies will bow.", "This is your season of overflow.",
        "Divine favour is speaking for you.", "We cover you with the blood.", "I decree a turnaround.",
        "Every evil plan is cancelled.", "You will testify this year.",
        "Pray for our nation.", "Pray for our leaders.", "Pray for peace in the land.", "Pray for the sick.",
        "Thank God for life.", "God has been so good to me.", "He is the same God.",
        "Jesus paid it all.", "The battle is over.", "We win in the end.", "Victory is ours.",
        "Heaven is real.", "Hell is real.", "Salvation is free.", "Grace found me.",
        "The church is not a building.", "Be kind to everyone.",
        "Do not give up.", "Keep the faith.", "Hold on to God.", "Trust the process.", "Wait on God.",
        "Fear not.", "Selah.", "Maranatha.",
    };

    static readonly Regex SentenceEnd = new(@"(?<=[.!?;])\s+");

    static List<Detection> Hear(BibleLibrary lib, QuoteMatcher q, KeywordMatcher k, string line)
    {
        var f = new ScriptureFinder(lib, q, k);
        var got = new List<Detection>();
        foreach (var s in SentenceEnd.Split(line).Where(s => s.Trim().Length > 0)) got.AddRange(f.OnFinal(s));
        return got;
    }

    static bool Counts(Detection d, string[] want) => want.Any(w => d.Ref.Display == w || d.Ref.Display.StartsWith(w + "-"));

    public static void Run(BibleLibrary lib, QuoteMatcher quotes, KeywordMatcher keys) =>
        Report("HOLD-OUT (own set, report only; some rules were later shaped on it)", "HOLDOUT", lib, quotes, keys,
            new[] { ("short", Short), ("brief", Brief), ("misheard", Misheard), ("paraphrase", Paraphrase) }, Negatives);

    internal static void Report(string title, string tag, BibleLibrary lib, QuoteMatcher quotes, KeywordMatcher keys,
        (string Cat, (string Say, string[] Want)[] Set)[] sets, string[] negatives)
    {
        Console.WriteLine($"\n=== {title} ===");
        var scores = new List<string>();
        foreach (var (cat, set) in sets)
        {
            int right = 0, missed = 0, wrong = 0;
            foreach (var (say, want) in set)
            {
                var got = Hear(lib, quotes, keys, say);
                if (got.Count == 0) { missed++; Console.WriteLine($"  {cat} missed: \"{say}\""); }
                else if (got.Any(d => Counts(d, want))) right++;
                else { wrong++; Console.WriteLine($"  {cat} WRONG: \"{say}\" -> {string.Join(", ", got.Select(d => d.Ref.Display))}   [wanted {string.Join(" / ", want)}]"); }
            }
            scores.Add($"{tag} {cat,-10} {right,3} right / {missed,3} missed / {wrong,3} wrong of {set.Length}");
        }
        int lines = 0; var cards = new List<string>();
        foreach (var t in negatives)
        {
            var got = Hear(lib, quotes, keys, t);
            if (got.Count > 0) lines++;
            cards.AddRange(got.Select(d => $"{d.Ref.Display} ({d.KindLabel}) <- \"{t}\""));
        }
        var sermon = new List<string>();
        var f = new ScriptureFinder(lib, quotes, keys);
        foreach (var t in negatives)
            foreach (var s in SentenceEnd.Split(t).Where(s => s.Trim().Length > 0))
                sermon.AddRange(f.OnFinal(s).Select(d => $"{d.Ref.Display} ({d.KindLabel}) <- \"{t}\""));
        foreach (var c in cards) Console.WriteLine("  negative stray: " + c);
        foreach (var c in sermon) Console.WriteLine("  negative stray as sermon: " + c);
        scores.Add($"{tag} negatives  {negatives.Length} lines: {lines} with a card one at a time ({cards.Count} cards); {sermon.Count} card(s) as one sermon");
        foreach (var s in scores) Console.WriteLine(s);
    }
}
