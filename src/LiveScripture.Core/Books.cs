namespace LiveScripture.Core;

/// <summary>One of the 66 books, with the ways people say it and the ways speech recognition mishears it.</summary>
public sealed record BookInfo(int Number, string Name, string Short, string[] Spoken, bool CommonWord, int Ordinal)
{
    /// <summary>Base name without the 1/2/3 prefix, e.g. "corinthians" for 1 Corinthians.</summary>
    public bool IsNumbered => Ordinal > 0;
}

public static class Books
{
    // Spoken forms are lower-case and already normalised (no punctuation).
    // CommonWord books ("Job", "Mark", "Acts", "Numbers"...) are everyday words too, so they only
    // count when a chapter AND verse follow, or the word "chapter" is said.
    public static readonly BookInfo[] All =
    {
        B(1,"Genesis","Gen","genesis","genesys"),
        B(2,"Exodus","Exod","exodus"),
        B(3,"Leviticus","Lev","leviticus"),
        W(4,"Numbers","Num","numbers"),
        B(5,"Deuteronomy","Deut","deuteronomy","deuteronomies"),
        B(6,"Joshua","Josh","joshua"),
        W(7,"Judges","Judg","judges"),
        W(8,"Ruth","Ruth","ruth"),
        N(9,"1 Samuel","1 Sam",1,"samuel"), N(10,"2 Samuel","2 Sam",2,"samuel"),
        N(11,"1 Kings","1 Kgs",1,"kings"), N(12,"2 Kings","2 Kgs",2,"kings"),
        N(13,"1 Chronicles","1 Chr",1,"chronicles"), N(14,"2 Chronicles","2 Chr",2,"chronicles"),
        B(15,"Ezra","Ezra","ezra"),
        B(16,"Nehemiah","Neh","nehemiah"),
        B(17,"Esther","Esth","esther"),
        W(18,"Job","Job","job"),
        B(19,"Psalms","Ps","psalms","psalm","psalmist","salms","sams","palms","palm"),
        B(20,"Proverbs","Prov","proverbs","proverb"),
        B(21,"Ecclesiastes","Eccl","ecclesiastes","ecclesiastics"),
        B(22,"Song of Solomon","Song","song of solomon","song of songs","songs of solomon","song of salomon"),
        B(23,"Isaiah","Isa","isaiah","isaiahs"),
        B(24,"Jeremiah","Jer","jeremiah"),
        B(25,"Lamentations","Lam","lamentations"),
        B(26,"Ezekiel","Ezek","ezekiel"),
        B(27,"Daniel","Dan","daniel"),
        B(28,"Hosea","Hos","hosea"),
        B(29,"Joel","Joel","joel"),
        W(30,"Amos","Amos","amos"),
        B(31,"Obadiah","Obad","obadiah"),
        B(32,"Jonah","Jonah","jonah"),
        B(33,"Micah","Mic","micah"),
        B(34,"Nahum","Nah","nahum"),
        B(35,"Habakkuk","Hab","habakkuk","habakuk"),
        B(36,"Zephaniah","Zeph","zephaniah"),
        B(37,"Haggai","Hag","haggai"),
        B(38,"Zechariah","Zech","zechariah"),
        B(39,"Malachi","Mal","malachi"),
        B(40,"Matthew","Matt","matthew","mathew"),
        W(41,"Mark","Mark","mark"),
        B(42,"Luke","Luke","luke"),
        B(43,"John","John","john"),
        W(44,"Acts","Acts","acts","acts of the apostles","the acts"),
        B(45,"Romans","Rom","romans"),
        N(46,"1 Corinthians","1 Cor",1,"corinthians","corinthian"), N(47,"2 Corinthians","2 Cor",2,"corinthians","corinthian"),
        B(48,"Galatians","Gal","galatians"),
        B(49,"Ephesians","Eph","ephesians"),
        B(50,"Philippians","Phil","philippians","philippines","philipians","phillipians"),
        B(51,"Colossians","Col","colossians"),
        N(52,"1 Thessalonians","1 Thess",1,"thessalonians"), N(53,"2 Thessalonians","2 Thess",2,"thessalonians"),
        N(54,"1 Timothy","1 Tim",1,"timothy"), N(55,"2 Timothy","2 Tim",2,"timothy"),
        B(56,"Titus","Titus","titus"),
        B(57,"Philemon","Phlm","philemon"),
        B(58,"Hebrews","Heb","hebrews"),
        W(59,"James","Jas","james"),
        N(60,"1 Peter","1 Pet",1,"peter"), N(61,"2 Peter","2 Pet",2,"peter"),
        N(62,"1 John","1 John",1,"john"), N(63,"2 John","2 John",2,"john"), N(64,"3 John","3 John",3,"john"),
        B(65,"Jude","Jude","jude"),
        B(66,"Revelation","Rev","revelation","revelations","revelation of jesus christ"),
    };

    static BookInfo B(int n, string name, string s, params string[] spoken) => new(n, name, s, spoken, false, 0);
    static BookInfo W(int n, string name, string s, params string[] spoken) => new(n, name, s, spoken, true, 0);
    static BookInfo N(int n, string name, string s, int ord, params string[] spoken) => new(n, name, s, spoken, false, ord);

    public static BookInfo Get(int number) => All[number - 1];

    /// <summary>All (token sequence, book) pairs, longest first, for matching against spoken text.
    /// Numbered books get their ordinal as a leading "1"/"2"/"3" token (the normaliser turns "first" into "1").</summary>
    public static readonly (string[] Tokens, BookInfo Book)[] Patterns = BuildPatterns();

    static (string[], BookInfo)[] BuildPatterns()
    {
        var list = new List<(string[], BookInfo)>();
        foreach (var b in All)
            foreach (var s in b.Spoken)
            {
                var toks = s.Split(' ');
                list.Add((b.IsNumbered ? new[] { b.Ordinal.ToString() }.Concat(toks).ToArray() : toks, b));
            }
        // Typed abbreviations for the search box ("jn", "rom", "1 cor")
        foreach (var b in All)
        {
            var sh = b.Short.ToLowerInvariant().Split(' ');
            if (!list.Any(p => p.Item1.SequenceEqual(sh))) list.Add((sh, b));
        }
        foreach (var (abbr, n) in new[] { ("jn", 43), ("mt", 40), ("mk", 41), ("lk", 42), ("ps", 19), ("pss", 19), ("gn", 1), ("ex", 2), ("dt", 5), ("is", 23), ("jas", 59), ("rv", 66) })
            list.Add((new[] { abbr }, Get(n)));
        return list.OrderByDescending(p => p.Item1.Length).ToArray();
    }

    /// <summary>Words that make "1"/"2"/"3" when they stand right before a numbered book's name.</summary>
    public static readonly Dictionary<string, string> OrdinalWords = new()
    {
        ["first"] = "1", ["1st"] = "1", ["one"] = "1", ["i"] = "1",
        ["second"] = "2", ["2nd"] = "2", ["two"] = "2", ["ii"] = "2",
        ["third"] = "3", ["3rd"] = "3", ["three"] = "3", ["iii"] = "3",
    };

    public static readonly HashSet<string> NumberedBaseNames =
        All.Where(b => b.IsNumbered).SelectMany(b => b.Spoken).Select(s => s.Split(' ')[0]).ToHashSet();
}
