using LiveScripture.Core;

/// <summary>
/// Verses told in other words ("24 elders bow" for the elders who fall down before the throne). Two halves, written
/// together before the related-words search existed: Practice was used while building it, Exam was not looked at until
/// it was finished. Each is run twice: with every Bible on this computer, and with the King James alone, which is what a
/// new install has. All lines are our own words. Only references are printed, never Bible text.
/// </summary>
static class Meaning
{
    static (string Say, string[] Want) C(string say, params string[] want) => (say, want);
    static readonly string[] Elders = { "Revelation 4:10", "Revelation 5:8", "Revelation 5:14", "Revelation 11:16", "Revelation 19:4" };

    internal static readonly (string Say, string[] Want)[] Practice =
    {
        C("24 elders bow", Elders),
        C("the twenty four elders bow down before him", Elders),
        C("the 24 elders fell down before the throne", Elders.Append("Revelation 7:11").ToArray()),
        C("the salary of sin is death", "Romans 6:23"),
        C("a gentle reply calms anger", "Proverbs 15:1"),
        C("David killed the giant using just a sling and one stone", "1 Samuel 17:49", "1 Samuel 17:50"),
        C("Jesus cried", "John 11:35"),
        C("God made heaven and earth at the start", "Genesis 1:1"),
        C("Jesus walked on top of the water", "Matthew 14:25", "Mark 6:48", "John 6:19", "Matthew 14:26"),
        C("he fed five thousand men with five loaves and two fish", "Matthew 14:19", "Matthew 14:21", "Mark 6:41", "Mark 6:44", "Luke 9:16", "Luke 9:14", "John 6:9", "Matthew 14:17", "Luke 9:13", "Mark 6:38", "John 6:10"),
        C("the serpent was smarter than every animal in the field", "Genesis 3:1"),
        C("Peter said he had no silver or gold, but what he has he will give", "Acts 3:6"),
        C("the walls of Jericho collapsed after seven days", "Hebrews 11:30", "Joshua 6:20"),
        C("train a child in the correct way and when he is old he will not leave it", "Proverbs 22:6"),
        C("pride comes before a downfall", "Proverbs 16:18"),
        C("children should obey their parents in the Lord", "Ephesians 6:1", "Colossians 3:20"),
        C("a happy heart works like good medicine", "Proverbs 17:22"),
        C("my flock knows my voice and they follow me", "John 10:27"),
        C("nobody can serve two bosses", "Matthew 6:24", "Luke 16:13"),
        C("you cannot serve God and money", "Matthew 6:24", "Luke 16:13"),
        C("it is easier for a camel to pass through a needle than for a wealthy man to enter God's kingdom", "Matthew 19:24", "Mark 10:25", "Luke 18:25"),
        C("those in front will be last and those at the back will be first", "Matthew 19:30", "Matthew 20:16", "Mark 10:31", "Luke 13:30"),
        C("build your house on the rock so that the storm will not knock it down", "Matthew 7:24", "Matthew 7:25", "Luke 6:48"),
        C("Judas betrayed him for thirty pieces of silver", "Matthew 26:15", "Matthew 27:3", "Matthew 27:9"),
        C("before the rooster crows you'll say three times you don't know me", "Matthew 26:34", "Matthew 26:75", "Mark 14:30", "Mark 14:72", "Luke 22:34", "Luke 22:61", "John 13:38"),
        C("God created man in his own likeness, male and female", "Genesis 1:27", "Genesis 5:2"),
        C("the woman touched the edge of his garment and was healed", "Matthew 9:20", "Matthew 9:21", "Luke 8:44", "Matthew 14:36", "Mark 5:27", "Mark 6:56"),
        C("Moses lifted his hand and the sea split open", "Exodus 14:21"),
        C("Elijah was carried to heaven in a storm with a chariot of fire", "2 Kings 2:11"),
        C("they threw Daniel into the den of lions", "Daniel 6:16"),
        C("the angel closed the lions' mouths for Daniel", "Daniel 6:22"),
        C("four men walking free inside the fire and the fourth looks like the son of God", "Daniel 3:25"),
        C("the fish swallowed Jonah and kept him three days", "Jonah 1:17", "Matthew 12:40"),
        C("Sarah laughed when she heard she would have a baby", "Genesis 18:12", "Genesis 18:13"),
        C("Lot's wife turned back and became a pillar of salt", "Genesis 19:26"),
        C("Jacob wrestled with a man until morning", "Genesis 32:24"),
        C("Joseph's brothers sold him for twenty silver coins", "Genesis 37:28"),
        C("humble yourself before God and he will raise you up", "James 4:10", "1 Peter 5:6"),
        C("run away from the devil and he will flee, resist him", "James 4:7"),
        C("death where is your sting, grave where is your victory", "1 Corinthians 15:55"),
        C("the trumpet will sound and dead people will rise", "1 Corinthians 15:52", "1 Thessalonians 4:16"),
        C("wives, submit yourselves to the husband you have", "Ephesians 5:22", "Colossians 3:18", "1 Peter 3:1"),
        C("husbands love your wives the way Christ loved the church", "Ephesians 5:25"),
        C("your word is a torch for my feet and a light on my road", "Psalms 119:105"),
        C("I hid your word in my heart to keep me from sin", "Psalms 119:11"),
        C("I will look up at the mountains, where is my help coming from", "Psalms 121:1"),
        C("as a deer thirsts for a stream of water, my soul is longing for you", "Psalms 42:1"),
        C("a day in your house is better than a thousand elsewhere", "Psalms 84:10"),
        C("teach us to count our days so that we get wisdom", "Psalms 90:12"),
        C("the lazy man should go and learn from the ant", "Proverbs 6:6"),
    };

    internal static readonly (string Say, string[] Want)[] Exam =
    {
        C("four living creatures with eyes all over, front and back", "Revelation 4:6", "Revelation 4:8"),
        C("they threw their crowns down before the throne", "Revelation 4:10"),
        C("the elders bowed and worshipped the one who lives forever", Elders),
        C("your word is true, make them holy with your truth", "John 17:17"),
        C("Jesus turned water into wine", "John 4:46", "John 2:9"),
        C("he shouted Lazarus come out", "John 11:43"),
        C("Thomas said until I see where the nails went in his hands I won't believe", "John 20:25"),
        C("Jesus washed the feet of his followers", "John 13:5", "John 13:12"),
        C("the soldiers gambled to share his clothes", "Matthew 27:35", "Mark 15:24", "Luke 23:34", "John 19:24", "Psalms 22:18"),
        C("the temple curtain tore into two pieces, from the top down to the bottom", "Matthew 27:51", "Mark 15:38"),
        C("Father forgive them, they have no idea what they're doing", "Luke 23:34"),
        C("a man is shouting in the desert, make the Lord's road ready", "Matthew 3:3", "Mark 1:3", "Luke 3:4", "John 1:23", "Isaiah 40:3"),
        C("follow me and I will make you fishers of people", "Matthew 4:19", "Mark 1:17"),
        C("happy are those who make peace, they will be called God's children", "Matthew 5:9"),
        C("if somebody slaps you on one cheek give him the other", "Matthew 5:39", "Luke 6:29"),
        C("don't throw pearls in front of pigs", "Matthew 7:6"),
        C("you notice dust in your brother's eye but forget your own log", "Matthew 7:3", "Luke 6:41"),
        C("don't judge other people so that you won't be judged", "Matthew 7:1", "Luke 6:37"),
        C("the harvest is big but the workers are few", "Matthew 9:37", "Luke 10:2"),
        C("faith small like a mustard seed can move a mountain", "Matthew 17:20"),
        C("what does a man gain if he wins the whole world but loses his own soul", "Matthew 16:26", "Mark 8:36", "Luke 9:25"),
        C("the young son wasted all his money on wild living", "Luke 15:13"),
        C("the father saw him from far, ran, hugged him and kissed him", "Luke 15:20"),
        C("Paul and Silas prayed and sang at midnight and the prisoners heard them", "Acts 16:25"),
        C("the jailer asked, how can I be saved", "Acts 16:30"),
        C("three thousand people were baptised that same day", "Acts 2:41"),
        C("tongues like fire rested on everybody there", "Acts 2:3"),
        C("Ananias dropped dead after lying about the money", "Acts 5:5"),
        C("everybody has sinned and missed the glory of God", "Romans 3:23"),
        C("Christ died for us when we were still sinners", "Romans 5:8"),
        C("nothing can cut us off from God's love", "Romans 8:39", "Romans 8:35"),
        C("bad friends ruin good character", "1 Corinthians 15:33"),
        C("love is patient and love is kind, it is not jealous", "1 Corinthians 13:4"),
        C("as a child I talked and reasoned like a child", "1 Corinthians 13:11"),
        C("put on all the armour of God so you can stand against the tricks of the devil", "Ephesians 6:11"),
        C("our fight is not with flesh and blood", "Ephesians 6:12"),
        C("I run toward the finish line to win the prize", "Philippians 3:14"),
        C("if a man refuses to work he should not eat", "2 Thessalonians 3:10"),
        C("faith is being sure of what we hope for, the proof of things we cannot see", "Hebrews 11:1"),
        C("without faith nobody can make God happy", "Hebrews 11:6"),
        C("God disciplines the ones he loves", "Hebrews 12:6", "Proverbs 3:12", "Revelation 3:19"),
        C("listen quickly, talk slowly, and don't rush to anger", "James 1:19"),
        C("the devil walks around like a roaring lion hunting who to eat", "1 Peter 5:8"),
        C("one day with the Lord is like a thousand years", "2 Peter 3:8", "Psalms 90:4"),
        C("you are lukewarm, not cold and not hot, so I will spit you out", "Revelation 3:16"),
        C("he will wipe every tear away and nobody will die again", "Revelation 21:4"),
        C("the wise man saves food in summer but the lazy son sleeps at harvest", "Proverbs 10:5"),
        C("a good wife is worth more than rubies", "Proverbs 31:10"),
        C("iron makes iron sharp and one man sharpens another", "Proverbs 27:17"),
        C("Solomon asked for wisdom, an understanding heart to judge the people", "1 Kings 3:9", "2 Chronicles 1:10"),
    };

    /// <summary>Everyday talk full of the same kind of words: none of these may make a card.</summary>
    internal static readonly string[] PracticeTalk =
    {
        "Bow your heads and close your eyes.", "The elders will meet after service.", "Twenty four people joined the workers class.",
        "He fell down on the stairs yesterday.", "They paid my salary late this month.", "The doctor gave me medicine for the pain.",
        "My boss is a wealthy man.", "The storm knocked down our fence.", "The rooster woke me up this morning.", "I threw away the old shoes.",
        "She laughed when I told her the price.", "We walked to the market in the rain.", "Our street was full of water.",
        "The children ran after the ball.", "My brother sold his car last week.", "The young man was very angry.",
        "He cried like a baby at the wedding.", "The king of the village greeted us.", "The lazy boy slept all day.",
        "I need twelve chairs in the front row.", "The house on the mountain is finished.", "Seven people travelled with us to Abuja.",
        "The woman touched my shoulder and smiled.", "There were forty of us in one bus.", "He ran away with the money.",
        "The teacher told the children to keep quiet.", "We ate fish and bread for lunch.", "Every morning I listen to the news.",
        "The lion in the zoo was sleeping.", "Money is not everything in life.", "My mother taught me how to cook.",
        "The road to the farm is bad.", "He closed the door and turned off the light.", "The elders blessed the couple with gifts.",
        "They gave us five loaves of bread at the shop.", "The fire burned the whole market last night.",
        "I was happy to see my friends again.", "The soldiers stopped our car on the road.", "Please count the chairs in the hall.",
        "Our workers are few this year so please volunteer.",
    };

    internal static readonly string[] ExamTalk =
    {
        "Kneel down with me for a short prayer.", "Three hundred people came for the crusade.", "The curtain in the hall is torn.",
        "He washed his hands before eating.", "The pigs escaped from the farm.", "She wore a crown on her birthday.",
        "The prisoners in our town need visitors.", "I lost my wallet and my phone.", "The runners reached the finish line together.",
        "The baby slept through the whole night.", "My friend is patient with his students.", "The knife is not sharp any more.",
        "The tree behind the church fell on the wall.", "Bring your offering to the front.", "The boy ate all the food on the table.",
        "We cleaned the temple of the old palace on the tour.", "The river near my school is deep.", "My wife cooked rice for the visitors.",
        "He hugged his father at the airport.", "The young ladies sang very well this morning.", "I prayed all night for my exam.",
        "Ten men carried the piano to the stage.", "The captain shouted at the team.", "We saw a big snake in the garden.",
        "The poor woman sells oranges by the road.", "He became rich after he moved to the city.", "Our enemies laughed at us last year.",
        "The driver was sleeping when the car stopped.", "God has been good to my family this week.", "The judge sent the thief to prison.",
        "Your voice was very loud on the microphone.", "Everybody should bring one friend next Sunday.", "I was sick but now I am strong.",
        "The workers finished the roof on Tuesday.", "The bread is cold but the tea is hot.", "They shared the cake between two families.",
        "My father planted yams every year.", "The light in this room is too bright.", "He told a lie to his teacher.", "Forty days of prayer starts on Monday.",
    };

    // Floors a few points under the scores on the day it was finished.
    const int NeedPractice = 35, NeedExam = 25, StraysAllowed = 2, WrongAllowed = 3;

    static List<Detection> Hear(BibleLibrary lib, QuoteMatcher q, KeywordMatcher k, string line) => new ScriptureFinder(lib, q, k).OnFinal(line);
    static bool Counts(Detection d, string[] want) => want.Any(w => d.Ref.Display == w || d.Ref.Display.StartsWith(w + "-"));

    public static List<(string Label, bool Ok)> Run(BibleLibrary lib, QuoteMatcher quotes, KeywordMatcher keys, bool showExam)
    {
        var checks = new List<(string, bool)>();
        var kjv = lib.Versions.Where(v => v.Abbrev == "KJV").ToList();
        var (kq, kk) = (QuoteMatcher.Build(kjv), KeywordMatcher.Build(kjv));
        foreach (var (name, q, k) in new[] { ("KJV only", kq, kk), ("all Bibles", quotes, keys) })
        {
            Console.WriteLine($"\n=== IN OTHER WORDS, {name} ===");
            foreach (var (set, lines, show, need) in new[] { ("practice", Practice, true, NeedPractice), ("exam", Exam, showExam, NeedExam) })
            {
                int right = 0, wrong = 0;
                foreach (var (say, want) in lines)
                {
                    var got = Hear(lib, q, k, say);
                    if (got.Any(d => Counts(d, want))) { right++; continue; }
                    if (got.Count > 0) wrong++;
                    if (show) Console.WriteLine($"  {(got.Count > 0 ? "WRONG" : "missed")}: \"{say}\" -> {string.Join(", ", got.Select(d => d.Ref.Display))}   [{want[0]}]");
                }
                Console.WriteLine($"MEANING {name}, {set}: {right} right / {lines.Length - right - wrong} missed / {wrong} wrong of {lines.Length}");
                checks.Add(($"in other words, {name}, {set}: {right} of {lines.Length} (need {need}), {wrong} wrong (allowed {WrongAllowed})", right >= need && wrong <= WrongAllowed));
            }
            foreach (var (set, lines, show) in new[] { ("practice talk", PracticeTalk, true), ("exam talk", ExamTalk, showExam) })
            {
                int stray = 0; var f = new ScriptureFinder(lib, q, k); int sermon = 0;
                foreach (var t in lines)
                {
                    var got = Hear(lib, q, k, t); sermon += f.OnFinal(t).Count;
                    if (got.Count > 0) { stray++; if (show) Console.WriteLine($"  stray: \"{t}\" -> {string.Join(", ", got.Select(d => d.Ref.Display))}"); }
                }
                Console.WriteLine($"MEANING {name}, {set}: {stray} stray of {lines.Length}, {sermon} as one sermon");
                checks.Add(($"in other words, {name}, {set}: {stray} stray card(s) (allowed {StraysAllowed})", stray <= StraysAllowed));
            }
            // The other sets again with the King James alone.
            if (name == "KJV only")
            {
                HoldOut.Report("HARD CASES, KJV only", "HARDKJV", lib, q, k, new[] { ("short", HardCases.Short), ("brief", HardCases.Brief), ("paraphrase", HardCases.Paraphrase), ("misheard", HardCases.Misheard) }, HardCases.Negatives);
                HoldOut.Report("FRESH, KJV only", "FRESHKJV", lib, q, k, new[] { ("short", Fresh.Short), ("brief", Fresh.Brief) }, Fresh.Negatives.Concat(HoldOut.Negatives).Concat(Fresh2.Negatives).ToArray());
            }
        }
        return checks;
    }
}
