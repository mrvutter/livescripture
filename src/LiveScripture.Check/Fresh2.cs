using LiveScripture.Core;

/// <summary>
/// A fourth set, written after the last rule change and run once, untouched. Report only.
/// Lines are King James wording (public domain) or our own words. Only references are printed, never Bible text.
/// </summary>
static class Fresh2
{
    static (string Say, string[] Want) C(string say, params string[] want) => (say, want);

    public static void Run(BibleLibrary lib, QuoteMatcher quotes, KeywordMatcher keys) =>
        HoldOut.Report("FRESH-2 (written after the last change, first run untouched)", "FRESH2", lib, quotes, keys,
            new[] { ("short", Short), ("brief", Brief) }, Negatives);

    static readonly (string, string[])[] Short =
    {
        C("the Lord is my rock", "Psalms 18:2", "2 Samuel 22:2"),
        C("a threefold cord is not quickly broken", "Ecclesiastes 4:12"),
        C("the joy of the Lord is your strength", "Nehemiah 8:10"),
        C("by grace are ye saved", "Ephesians 2:5", "Ephesians 2:8"),
        C("the letter killeth", "2 Corinthians 3:6"),
        C("love covereth all sins", "Proverbs 10:12"),
        C("we walk by faith, not by sight", "2 Corinthians 5:7"),
        C("my yoke is easy", "Matthew 11:30"),
        C("the Lord is good to all", "Psalms 145:9"),
        C("ye are the salt of the earth", "Matthew 5:13"),
        C("a little leaven leaveneth the whole lump", "1 Corinthians 5:6", "Galatians 5:9"),
        C("my cup runneth over", "Psalms 23:5"),
        C("he must increase, but I must decrease", "John 3:30"),
        C("perfect love casteth out fear", "1 John 4:18"),
        C("all things are possible to him that believeth", "Mark 9:23"),
    };

    static readonly (string, string[])[] Brief =
    {
        C("My uncle laughed and said a threefold cord is not quickly broken, so they should stay together.", "Ecclesiastes 4:12"),
        C("Before the interview I kept saying we walk by faith, not by sight.", "2 Corinthians 5:7"),
        C("When the choir started fighting, the pastor said love covereth all sins and they calmed down.", "Proverbs 10:12"),
        C("The new pastor told the old one, he must increase, but I must decrease, and everybody clapped.", "John 3:30"),
    };

    internal static readonly string[] Negatives =
    {
        "Sit with your family.", "Turn off your phones.", "Come closer.", "Look around you.", "Is the microphone on?",
        "Can you hear me?", "Hold on a second.", "Give me your attention.", "Pick up your Bible.", "Read with me.",
        "Stand on your feet.", "Raise your right hand.", "Wave at your neighbour.", "Smile at somebody.", "Say thank you.",
        "Who is here for the first time?", "We love you.", "God loves you.", "You are welcome.", "Feel at home.",
        "Take your seat.", "Let us go.", "We are going home.", "It is getting late.", "The service is over.",
        "Go and enjoy your week.", "Travel safely.", "Call me later.", "I will see you tomorrow.", "Good night.",
        "The rice is done.", "Bring the chairs.", "Clean the hall.", "Lock the gate.", "Fix the generator.",
        "The power is back.", "We need volunteers.", "Join the choir.", "Join a cell group.", "The pastor is here.",
        "Our bishop is coming.", "Pray for the sick.", "Pray for our children.", "Pray for this nation.", "God will do it.",
        "God has done it.", "He did it again.", "He is faithful.", "He is good.", "He never fails.", "He is able.",
        "Nothing is impossible.", "Miracles happen.", "Believe God.", "Trust God.", "Obey God.", "Fear God.",
        "Serve the Lord.", "Love your neighbour.", "Forgive your brother.", "Honour your parents.", "Be grateful.",
        "Be faithful.", "Be holy.", "Walk in love.", "Walk in faith.", "Keep the fire burning.", "Run your race.",
        "Finish strong.", "Fight the good fight.", "Hold fast.", "Watch and pray.", "Lift your eyes.", "Open your mouth.",
        "Speak life.", "Bless the Lord.", "Worship him.", "Sing a new song.", "Shout for joy.", "Rejoice.",
    };
}
