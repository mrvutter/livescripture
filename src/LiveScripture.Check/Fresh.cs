using LiveScripture.Core;

/// <summary>
/// A third set, written after all tuning was finished and run once, untouched: everyday short lines (the kind the
/// short-phrase search could mistake for a verse) and fresh short / passing positives. Report only.
/// Lines are King James wording (public domain) or our own words. Only references are printed, never Bible text.
/// </summary>
static class Fresh
{
    static (string Say, string[] Want) C(string say, params string[] want) => (say, want);

    public static void Run(BibleLibrary lib, QuoteMatcher quotes, KeywordMatcher keys) =>
        HoldOut.Report("FRESH (written after tuning, first run untouched)", "FRESH", lib, quotes, keys,
            new[] { ("short", Short), ("brief", Brief) }, Negatives);

    internal static readonly (string, string[])[] Short =
    {
        C("the truth shall make you free", "John 8:32"),
        C("the wages of sin is death", "Romans 6:23"),
        C("a soft answer turneth away wrath", "Proverbs 15:1"),
        C("the just shall live by faith", "Romans 1:17", "Galatians 3:11", "Hebrews 10:38", "Habakkuk 2:4"),
        C("seek, and ye shall find", "Matthew 7:7", "Luke 11:9"),
        C("be strong and of a good courage", "Deuteronomy 31:6", "Deuteronomy 31:7", "Deuteronomy 31:23", "Joshua 1:6", "Joshua 1:9", "Joshua 1:18", "1 Chronicles 22:13", "1 Chronicles 28:20"),
        C("let not your heart be troubled", "John 14:1", "John 14:27"),
        C("fear thou not, for I am with thee", "Isaiah 41:10", "Isaiah 43:5"),
        C("my sheep hear my voice", "John 10:27"),
        C("the harvest truly is plenteous", "Matthew 9:37", "Luke 10:2"),
        C("go ye into all the world", "Mark 16:15"),
        C("faith without works is dead", "James 2:20", "James 2:26"),
        C("count it all joy", "James 1:2"),
        C("every good gift and every perfect gift is from above", "James 1:17"),
        C("out of the abundance of the heart the mouth speaketh", "Matthew 12:34", "Luke 6:45"),
        C("be ye kind one to another", "Ephesians 4:32"),
        C("where two or three are gathered together in my name", "Matthew 18:20"),
        C("God loveth a cheerful giver", "2 Corinthians 9:7"),
        C("thy kingdom come", "Matthew 6:10", "Luke 11:2"),
        C("man shall not live by bread alone", "Matthew 4:4", "Luke 4:4", "Deuteronomy 8:3"),
        C("I am the good shepherd", "John 10:11", "John 10:14"),
        C("ye must be born again", "John 3:7"),
        C("the earth is the Lord's", "Psalms 24:1", "1 Corinthians 10:26", "1 Corinthians 10:28"),
        C("the fool hath said in his heart, there is no God", "Psalms 14:1", "Psalms 53:1"),
        C("the Lord is my strength and song", "Exodus 15:2", "Psalms 118:14", "Isaiah 12:2"),
        C("unto us a child is born", "Isaiah 9:6"),
        C("blessed are the pure in heart", "Matthew 5:8"),
        C("blessed are the meek", "Matthew 5:5"),
        C("ask, and it shall be given you", "Matthew 7:7", "Luke 11:9"),
        C("rejoice in the Lord alway", "Philippians 4:4"),
        C("the Lord bless thee, and keep thee", "Numbers 6:24"),
        C("a new heart also will I give you", "Ezekiel 36:26"),
        C("be not deceived, God is not mocked", "Galatians 6:7"),
        C("freely ye have received, freely give", "Matthew 10:8"),
        C("remember now thy Creator in the days of thy youth", "Ecclesiastes 12:1"),
        C("there is no fear in love", "1 John 4:18"),
        C("Jesus Christ the same yesterday, and to day, and for ever", "Hebrews 13:8"),
        C("where your treasure is, there will your heart be also", "Matthew 6:21", "Luke 12:34"),
    };

    internal static readonly (string, string[])[] Brief =
    {
        C("My grandmother always told us that a soft answer turneth away wrath, and she was right.", "Proverbs 15:1"),
        C("When the landlord came shouting I just remembered, let not your heart be troubled.", "John 14:1", "John 14:27"),
        C("As the elders say, faith without works is dead, so get up and apply for the job.", "James 2:20", "James 2:26"),
        C("I told my son, the truth shall make you free, so just confess what happened.", "John 8:32"),
        C("Before every exam my mother would pray, fear thou not, for I am with thee.", "Isaiah 41:10", "Isaiah 43:5"),
        C("Brethren, count it all joy when the bills come, because God is working.", "James 1:2"),
        C("Even in the market you can see that out of the abundance of the heart the mouth speaketh.", "Matthew 12:34", "Luke 6:45"),
        C("We are only three in this fellowship, but where two or three are gathered together in my name he is there.", "Matthew 18:20"),
        C("She gave her last money, and I thought, God loveth a cheerful giver.", "2 Corinthians 9:7"),
        C("So I looked at him and said, unto us a child is born, congratulations!", "Isaiah 9:6"),
        C("The youth pastor keeps saying remember now thy Creator in the days of thy youth, and they laugh.", "Ecclesiastes 12:1"),
        C("At the naming ceremony grandpa prayed, the Lord bless thee and keep thee, over the baby.", "Numbers 6:24"),
    };

    internal static readonly string[] Negatives =
    {
        "Come and see.", "Here I am.", "Sit down please.", "Thank you so much.", "Welcome to church.", "Good morning church.",
        "Turn to your neighbour.", "Open your Bibles.", "Let us stand.", "You may be seated.", "Close your eyes.",
        "Bow your heads.", "Is anybody here?", "Who is ready?", "Say yes Lord.", "Give him praise.", "Make some noise.",
        "Clap for yourself.", "Say it louder.", "One more time.", "Are you with me?", "Follow me closely.", "Look at me.",
        "Listen to this.", "Write this down.", "Take note.", "Mark my words.", "I tell you the truth.", "The food is ready.",
        "The bus is outside.", "Where is my phone?", "My car broke down.", "It is raining today.", "The light went off.",
        "NEPA took light.", "Pass me the water.", "The children are hungry.", "We thank God.", "God is wonderful.",
        "God is merciful.", "Jesus loves you.", "I am coming.", "Wait for me.", "I am tired.", "We are blessed.",
        "Everything will be fine.", "Do not worry.", "Keep praying.", "Never give up.", "Stay strong.", "Be blessed.",
        "Have a good week.", "See you next Sunday.", "Drive safely.", "Greet one another.", "Hug somebody.", "Shake hands.",
        "Say amen.", "Who wants a miracle?", "Raise your voice.", "Dance for Jesus.", "Shout hallelujah.", "Pray in tongues.",
        "Lay your hands.", "Hold your neighbour.", "Look up.", "Sit up.", "Wake up church.", "Are you awake?", "Prayer works.",
        "God answers prayer.", "God never fails.", "The Lord is here.", "His presence is here.", "Feel his presence.",
        "Receive it.", "Receive your healing.", "Be healed.", "Be free.", "You are free.", "Come forward.",
        "Come to the altar.", "Give your life to Jesus.", "It is your turn.", "Your time has come.", "This is your season.",
        "Expect a miracle.", "Something good is coming.", "Doors are opening.", "You will testify.",
        "Your testimony is coming.", "The enemy is defeated.", "We have the victory.", "Prayer meeting tonight.",
        "Choir practice on Saturday.", "Bring a friend.", "Invite your neighbours.", "Pay your tithe.", "Sow a seed.",
        "Give generously.", "Support the building fund.", "Thank you ushers.", "Thank you choir.",
        "Let us welcome our guests.", "Please stand up.", "Remain standing.", "Grace and peace.", "Lord have mercy.",
        "Oh my God.", "Thank you Jesus.", "Glory to God.", "Hallelujah.", "Holy Ghost fire.", "Fire fire fire.",
        "Back to sender.", "My God is able.", "Jesus is coming soon.", "Heaven is my home.", "I am a child of God.",
        "We are family.", "Be humble.", "Be patient.", "Pray for me.", "I need prayers.", "Help me Lord.",
        "Have mercy Lord.", "Speak Lord, we are listening.", "I believe.", "I receive.", "Amen and amen.", "Let it be so.",
        "So shall it be.", "As it is written.", "The Bible says.", "God said it.", "That settles it.",
        "Turn with me to Romans.", "Give me a minute.", "I will be back.", "Let me tell you a story.",
        "My father was a farmer.", "We went to the village.", "The road was very long.", "I was so afraid.",
        "Nobody believed me.", "Then everything changed.", "I could not sleep.", "The doctor said no.",
        "But God said yes.", "Can I get a witness?", "Somebody say Jesus.", "Lift him up.", "Make a joyful noise.",
    };
}
