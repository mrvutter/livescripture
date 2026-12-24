using System.Text.RegularExpressions;
using LiveScripture.Core;

/// <summary>
/// The hard test set: verses the pastor does NOT name by book, chapter and verse.
///   short      - a few words of a well-known verse ("pray without ceasing", "Jesus wept")
///   brief      - a verse touched in passing inside ordinary sermon talk
///   paraphrase - the verse in the preacher's own modern or Nigerian / West African church English
///   misheard   - some of the above as a speech engine might write them down
///   negatives  - Bible-sounding church talk that names no particular verse: must give NO card
/// Report only: it prints a score per category and never changes the pass/fail count or the exit code.
/// Lines are King James wording (public domain) or our own paraphrase. Only references and test lines are printed,
/// never Bible text.
/// </summary>
static class HardCases
{
    // Each case: the line heard, and every reference that counts as right (a hit on any one is right;
    // a range that starts on one of them is right too).
    static (string Say, string[] Want) C(string say, params string[] want) => (say, want);

    public static readonly (string Say, string[] Want)[] Short =
    {
        C("pray without ceasing", "1 Thessalonians 5:17"),
        C("Jesus wept", "John 11:35"),
        C("the joy of the Lord is my strength", "Nehemiah 8:10"),
        C("God is love", "1 John 4:8", "1 John 4:16"),
        C("rejoice evermore", "1 Thessalonians 5:16"),
        C("in every thing give thanks", "1 Thessalonians 5:18"),
        C("the Lord is my shepherd", "Psalms 23:1"),
        C("I shall not want", "Psalms 23:1"),
        C("be still and know that I am God", "Psalms 46:10"),
        C("it is finished", "John 19:30"),
        C("charity never faileth", "1 Corinthians 13:8"),
        C("the truth shall make you free", "John 8:32"),
        C("the way the truth and the life", "John 14:6"),
        C("with God all things are possible", "Matthew 19:26", "Mark 10:27", "Luke 18:27", "Luke 1:37"),
        C("the wages of sin is death", "Romans 6:23"),
        C("all have sinned", "Romans 3:23", "Romans 5:12"),
        C("fear not for I am with thee", "Isaiah 41:10", "Isaiah 43:5", "Genesis 26:24"),
        C("the just shall live by faith", "Habakkuk 2:4", "Romans 1:17", "Galatians 3:11", "Hebrews 10:38"),
        C("with his stripes we are healed", "Isaiah 53:5", "1 Peter 2:24"),
        C("I will never leave thee nor forsake thee", "Hebrews 13:5", "Joshua 1:5", "Deuteronomy 31:6", "Deuteronomy 31:8"),
        C("love thy neighbour as thyself", "Leviticus 19:18", "Matthew 19:19", "Matthew 22:39", "Mark 12:31", "Mark 12:33", "Luke 10:27", "Romans 13:9", "Galatians 5:14", "James 2:8"),
        C("in the beginning was the Word", "John 1:1"),
        C("in the beginning God created", "Genesis 1:1"),
        C("let there be light", "Genesis 1:3"),
        C("thy word is a lamp unto my feet", "Psalms 119:105"),
        C("the day which the Lord hath made", "Psalms 118:24"),
        C("the battle is the Lord's", "1 Samuel 17:47", "2 Chronicles 20:15"),
        C("greater is he that is in you", "1 John 4:4"),
        C("my grace is sufficient for thee", "2 Corinthians 12:9"),
        C("I can do all things through Christ", "Philippians 4:13"),
        C("the Lord is my light and my salvation", "Psalms 27:1"),
        C("weeping may endure for a night", "Psalms 30:5"),
        C("joy cometh in the morning", "Psalms 30:5"),
        C("taste and see that the Lord is good", "Psalms 34:8"),
        C("a soft answer turneth away wrath", "Proverbs 15:1"),
        C("pride goeth before destruction", "Proverbs 16:18"),
        C("iron sharpeneth iron", "Proverbs 27:17"),
        C("the beginning of wisdom", "Psalms 111:10", "Proverbs 9:10", "Proverbs 1:7"),
        C("be strong and of a good courage", "Joshua 1:6", "Joshua 1:7", "Joshua 1:9", "Joshua 1:18", "Joshua 10:25", "Deuteronomy 31:6", "Deuteronomy 31:7", "Deuteronomy 31:23", "1 Chronicles 22:13", "1 Chronicles 28:20", "Psalms 27:14", "Psalms 31:24"),
        C("as for me and my house", "Joshua 24:15"),
        C("we will serve the Lord", "Joshua 24:15", "Joshua 24:21", "Joshua 24:24"),
        C("the Lord will provide", "Genesis 22:8", "Genesis 22:14"),
        C("there is no fear in love", "1 John 4:18"),
        C("perfect love casteth out fear", "1 John 4:18"),
        C("Jesus Christ the same yesterday", "Hebrews 13:8"),
        C("faith without works is dead", "James 2:17", "James 2:20", "James 2:26"),
        C("the kingdom of God is within you", "Luke 17:21"),
        C("ye must be born again", "John 3:7"),
        C("except a man be born again", "John 3:3"),
        C("the Word was made flesh", "John 1:14"),
        C("blessed are the peacemakers", "Matthew 5:9"),
        C("blessed are the pure in heart", "Matthew 5:8"),
        C("ye are the salt of the earth", "Matthew 5:13"),
        C("ye are the light of the world", "Matthew 5:14"),
        C("I am the good shepherd", "John 10:11", "John 10:14"),
        C("I am the resurrection and the life", "John 11:25"),
        C("I am the bread of life", "John 6:35", "John 6:48"),
        C("the earth is the Lord's", "Psalms 24:1", "1 Corinthians 10:26", "1 Corinthians 10:28", "Exodus 9:29"),
        C("the effectual fervent prayer", "James 5:16"),
        C("walk by faith not by sight", "2 Corinthians 5:7"),
        C("he restoreth my soul", "Psalms 23:3"),
        C("my cup runneth over", "Psalms 23:5"),
        C("seek ye first the kingdom of God", "Matthew 6:33"),
        C("be ye kind one to another", "Ephesians 4:32"),
        C("God is our refuge and strength", "Psalms 46:1"),
    };

    public static readonly (string Say, string[] Want)[] Brief =
    {
        C("And like Paul said, I can do all things, so get up and go and finish that course.", "Philippians 4:13"),
        C("My sister, when the doctor gave the report I just kept saying the Lord is my shepherd, I shall not want, and today she is here with us.", "Psalms 23:1"),
        C("You know, Jesus wept. Even the Son of God cried at a graveside, so it is not weakness to cry.", "John 11:35"),
        C("Some of you are tired, but remember they that wait upon the Lord shall renew their strength, so don't give up this week.", "Isaiah 40:31"),
        C("When I lost my job I held on to the fact that all things work together for good, and look at me today.", "Romans 8:28"),
        C("Before you shout at your wife, remember a soft answer turneth away wrath. Amen? Amen.", "Proverbs 15:1"),
        C("Mummy used to tell us be careful for nothing but in every thing by prayer, and then she would go to sleep.", "Philippians 4:6"),
        C("We give because God loveth a cheerful giver, so bring your offering with joy this morning.", "2 Corinthians 9:7"),
        C("Don't be afraid of that exam, God has not given you the spirit of fear, so go in there with boldness.", "2 Timothy 1:7"),
        C("And when they said the youth were wasting time, I told them, let no man despise thy youth, and we started the choir anyway.", "1 Timothy 4:12"),
        C("Somebody needs to hear this: weeping may endure for a night but joy cometh in the morning, so hold on.", "Psalms 30:5"),
        C("When the landlord came knocking I said Lord, you said you will never leave me nor forsake me, and that same week the money came.", "Hebrews 13:5", "Joshua 1:5", "Deuteronomy 31:6", "Deuteronomy 31:8"),
        C("Iron sharpeneth iron, so choose your friends well, especially you young people.", "Proverbs 27:17"),
        C("This is a lesson in humility, because when pride walks in front, destruction is following close behind.", "Proverbs 16:18"),
        C("In this house we pray. We pray in the morning and we pray at night, because the Bible says men ought always to pray and not to faint.", "Luke 18:1"),
        C("Children, honour thy father and thy mother, that thy days may be long, and obey your parents.", "Exodus 20:12", "Deuteronomy 5:16", "Ephesians 6:2", "Ephesians 6:3", "Ephesians 6:1", "Matthew 15:4", "Matthew 19:19", "Mark 7:10", "Mark 10:19", "Luke 18:20"),
        C("My brother, the thief cometh not but for to steal, and to kill, and to destroy, but Jesus came so you can have life, so stop giving the devil your peace.", "John 10:10"),
        C("I was in that hospital bed and all I could whisper was by his stripes I am healed, by his stripes I am healed.", "Isaiah 53:5", "1 Peter 2:24"),
        C("You see, faith cometh by hearing, that is why you must keep coming to church and keep listening to the word.", "Romans 10:17"),
        C("Train up a child in the way he should go, my mother would say, and then she would hand me the broom.", "Proverbs 22:6"),
        C("Don't worry about tomorrow. Sufficient unto the day is the evil thereof, so let's focus on today.", "Matthew 6:34"),
        C("Let me tell you, the name of the Lord is a strong tower, and when I ran to him he hid me.", "Proverbs 18:10"),
        C("He said to me, pastor, I am too far gone. I told him, if we confess our sins he is faithful and just to forgive, come home.", "1 John 1:9"),
        C("Husbands, love your wives even as Christ also loved the church, and that includes washing the plates.", "Ephesians 5:25"),
        C("When you feel alone in that new city, remember the Lord is nigh unto them that are of a broken heart.", "Psalms 34:18"),
        C("We are not building this church by our power. Not by might nor by power but by my spirit, saith the Lord, and that's how we'll finish it.", "Zechariah 4:6"),
        C("Some of us need to be still and know that he is God, and stop running around trying to fix everything.", "Psalms 46:10"),
        C("Your money is not your source. My God shall supply all your need, so stop panicking about the economy.", "Philippians 4:19"),
        C("I told my son, a good name is rather to be chosen than great riches, so don't sell your name for quick money.", "Proverbs 22:1"),
        C("As Joshua said, as for me and my house we will serve the Lord, and that's the end of the matter in my family.", "Joshua 24:15"),
        C("Keep going. Let us not be weary in well doing, for in due season we shall reap if we faint not, and your harvest is coming.", "Galatians 6:9"),
        C("Even in the valley of the shadow of death I will fear no evil, that was my testimony last year after the accident.", "Psalms 23:4"),
        C("Cast thy burden upon the Lord and he shall sustain thee, so leave that matter at the altar today.", "Psalms 55:22", "1 Peter 5:7"),
        C("The joy of the Lord is your strength, so smile, my sister, it is not over.", "Nehemiah 8:10"),
        C("Ask and it shall be given you, the Bible says, so why are you not asking?", "Matthew 7:7", "Luke 11:9"),
        C("If God be for us who can be against us, that's what I said when they sued the church.", "Romans 8:31"),
        C("Remember, be not deceived, God is not mocked, whatsoever a man soweth that shall he also reap, so watch what you are planting.", "Galatians 6:7"),
        C("When I was young I thought marriage was easy, but charity suffereth long and is kind, and I learned that the hard way.", "1 Corinthians 13:4"),
        C("The young lions do lack and suffer hunger, but they that seek the Lord shall not want any good thing, so don't envy anybody.", "Psalms 34:10"),
        C("There is therefore now no condemnation to them which are in Christ Jesus, so drop that guilt today.", "Romans 8:1"),
        C("My daddy always said, the borrower is servant to the lender, so pay your debts before you buy a new car.", "Proverbs 22:7"),
        // Added after the first run: touches of five words or fewer inside ordinary talk.
        C("I was crying in the car and I remembered, Jesus wept, so I let it out.", "John 11:35"),
        C("We fasted, we prayed without ceasing, and the visa came on Friday.", "1 Thessalonians 5:17"),
        C("My brother, the battle is the Lord's, so stop fighting your in-laws.", "1 Samuel 17:47", "2 Chronicles 20:15"),
        C("Don't panic about rent, the Lord will provide, he always has in this family.", "Genesis 22:8", "Genesis 22:14"),
        C("When he paid the last instalment on the house he just shouted it is finished and we all laughed.", "John 19:30"),
        C("God is love, so why are we so hard on each other in this church?", "1 John 4:8", "1 John 4:16"),
        C("In every thing give thanks, even for the small salary, because some people have none.", "1 Thessalonians 5:18"),
        C("Ye must be born again, it is not about which church your father attended.", "John 3:7"),
        C("My grace is sufficient, he told Paul, and he is telling you the same thing today.", "2 Corinthians 12:9"),
        C("Faith without works is dead, so pray about that job and then go and submit the application.", "James 2:17", "James 2:20", "James 2:26"),
        C("Let there be light, God said, and the first thing he fixed was the darkness.", "Genesis 1:3"),
    };

    public static readonly (string Say, string[] Want)[] Paraphrase =
    {
        C("God will not give you a spirit of fear o, he gave you power and love and a sound mind", "2 Timothy 1:7"),
        C("no weapon fashioned against you shall prosper in Jesus name", "Isaiah 54:17"),
        C("God is saying he knows the thoughts he is thinking towards you, thoughts of peace, to give you a good end", "Jeremiah 29:11"),
        C("throw all your worries on Jesus because he is the one that is caring for you", "1 Peter 5:7"),
        C("everything is working together for your good because you love God and you are called", "Romans 8:28"),
        C("Jesus is calling, anybody wey dey tired, wey dey carry heavy load, make you come, he go give you rest", "Matthew 11:28"),
        C("the Lord is my shepherd, I will not lack anything", "Psalms 23:1"),
        C("even if I walk through the valley where death is casting shadow, I will not fear any evil because you are with me", "Psalms 23:4"),
        C("the love God has for this world made him release his only son, so anybody that puts faith in him no go perish, he go get life forever", "John 3:16"),
        C("if any of you is lacking wisdom, ask God, he gives to everybody freely and he will not insult you", "James 1:5"),
        C("the thief only comes to steal, to kill and to destroy, but Jesus came so we can have life in abundance", "John 10:10"),
        C("if we confess our sins, God is faithful, he will forgive us and wash us clean from all unrighteousness", "1 John 1:9"),
        C("if anybody is in Christ, that person is a new creature, the old things have passed away and everything has become new", "2 Corinthians 5:17"),
        C("my God will supply every one of your needs from his riches in glory by Christ Jesus", "Philippians 4:19"),
        C("your body is the temple of the Holy Ghost, you no be your own, Jesus paid the full price for you", "1 Corinthians 6:19", "1 Corinthians 6:20"),
        C("don't copy the way this world is behaving o, let God change you by giving you a new mind", "Romans 12:2"),
        C("God's purpose in sending Jesus was not to judge the world, it was to rescue it", "John 3:17"),
        C("Jesus is the vine and we are his branches, cut off from him we cannot do anything at all", "John 15:5"),
        C("Jesus said you go see tribulation for this world, but be of good cheer, because he has overcome the world", "John 16:33"),
        C("you were saved by grace through faith, not by your own effort o, na gift from God", "Ephesians 2:8"),
        C("the people that know their God shall be strong and do exploits", "Daniel 11:32"),
        C("when God blesses you he makes you rich and no sorrow comes along with it", "Proverbs 10:22"),
        C("God is the one directing the footsteps of a good man and he is happy with how he walks", "Psalms 37:23"),
        C("people that wait for God go get new strength, they go fly high like eagle, they go run and they no go tire", "Isaiah 40:31"),
        C("anybody that lives in the hiding place of the most high will stay safe under the shadow of the almighty", "Psalms 91:1"),
        C("even if a thousand people fall beside you and ten thousand on your right, that thing no go reach you", "Psalms 91:7"),
        C("no evil shall befall you and no plague shall come near your dwelling in Jesus name", "Psalms 91:10"),
        C("God don assign angels to guard you on every road you take", "Psalms 91:11"),
        C("God will satisfy you with long life and show you his salvation", "Psalms 91:16"),
        C("God picked you, you are priests of the king, a nation set apart, people that belong to him specially", "1 Peter 2:9"),
        C("the name of Jesus is above every other name and every knee must bow", "Philippians 2:9", "Philippians 2:10"),
        C("whatever you tie down on earth heaven ties down, and whatever you release on earth heaven releases", "Matthew 16:19", "Matthew 18:18"),
        C("when two or three of us gather in Jesus name, he is right there among us", "Matthew 18:20"),
        C("God is not a man that he should lie, neither the son of man that he should repent", "Numbers 23:19"),
        C("no eye don see am, no ear don hear am, the things God has kept ready for people that love him", "1 Corinthians 2:9", "Isaiah 64:4"),
        C("if you obey and serve him you will spend your days in prosperity and your years in pleasure", "Job 36:11"),
        C("God go make you the head, you no go be the tail, you go dey on top, never under", "Deuteronomy 28:13"),
        C("blessing go follow you for town and blessing go follow you for farm", "Deuteronomy 28:3"),
        C("God will open the sky like a store house of treasure, bless everything your hands touch, and you will be the lender to nations, not the borrower", "Deuteronomy 28:12"),
        C("carry your complete tithe to the storehouse and try God, see if heaven's windows won't open over you", "Malachi 3:10"),
        C("God will chase the devourer away because of you, so it no go spoil your farm produce", "Malachi 3:11"),
        C("when you give, it comes back to you in a full measure, pressed and shaken till it pours over", "Luke 6:38"),
        C("once the Holy Ghost lands on you, power go enter you, and you go tell people about Jesus from your street to every corner of the world", "Acts 1:8"),
        C("make you strong and get courage, no fear, no dismay, because the Lord your God dey with you wherever you go", "Joshua 1:9", "Deuteronomy 31:6"),
        C("when your heart is broken, God is right there near you, he rescues anybody whose spirit is crushed", "Psalms 34:18"),
        C("your wife go be like fruitful vine inside your house, and your children sitting round your table like young olive trees", "Psalms 128:3"),
        C("love your enemies, bless the ones that curse you, do good to the ones that hate you", "Matthew 5:44", "Luke 6:27", "Luke 6:28"),
        C("settle that quarrel before the sun sets o, don't sleep with anger", "Ephesians 4:26"),
        C("God will do the fighting for you, you just keep quiet", "Exodus 14:14"),
        C("the Lord turned the captivity of Job when he prayed for his friends, then God doubled everything", "Job 42:10"),
        C("the glory of this latter house shall be greater than of the former", "Haggai 2:9"),
        C("it is not of him that willeth nor of him that runneth but of God that showeth mercy", "Romans 9:16"),
        C("the race is not to the swift nor the battle to the strong, time and chance happen to everybody", "Ecclesiastes 9:11"),
        C("everything in life has its season, there is a time to be born and a time to die", "Ecclesiastes 3:1", "Ecclesiastes 3:2"),
        C("in his own time God will make everything beautiful for you", "Ecclesiastes 3:11"),
        C("they overcame the devil by the blood of the Lamb and by the word of their testimony", "Revelation 12:11"),
        C("behold I stand at the door and knock, if anybody hears my voice and opens, I go enter and dine with him", "Revelation 3:20"),
        C("God go clean all the tears from our eyes, death go finish, sorrow go finish, crying and pain go finish", "Revelation 21:4"),
        C("Jesus promised that whatever we ask using his name he will do, so the Father gets the glory", "John 14:13", "John 14:14", "John 15:16", "John 16:23"),
        C("Jesus said I go to prepare a place for you, in my Father's house are many mansions", "John 14:2"),
        C("God's Spirit is resting on me, he has poured oil on me so I can carry good news to people that have nothing", "Luke 4:18", "Isaiah 61:1"),
        C("nobody should touch God's anointed or harm his prophets", "Psalms 105:15", "1 Chronicles 16:22"),
        C("God's eyes are moving up and down the whole earth looking for people whose heart is fully his, so he can show himself strong for them", "2 Chronicles 16:9"),
        // Added after the first run: loose paraphrases with the verse's rare words swapped for everyday ones.
        C("God is the one that makes you strong enough to handle anything, through Christ you fit do am all", "Philippians 4:13"),
        C("don't carry worry about anything, just talk to God about everything and thank him while you are at it", "Philippians 4:6"),
        C("Jesus himself said he is the only road to the Father, nobody reaches the Father except through him", "John 14:6"),
        C("your sin pays a salary and that salary is death, but what God gives for free is life that never ends", "Romans 6:23"),
        C("put your vision down on paper and make it simple so anybody that reads it can run with it", "Habakkuk 2:2"),
        C("there is a kind of friend that will stay closer to you than your own brother", "Proverbs 18:24"),
        C("even if your own father and mother turn their back on you, God will pick you up", "Psalms 27:10"),
        C("every single morning God's mercy is fresh again, his faithfulness is too much", "Lamentations 3:22", "Lamentations 3:23"),
        C("when you pass through deep water God is with you, the river will not drown you and the fire will not burn you", "Isaiah 43:2"),
        C("God will change your crying into dancing and dress you up in gladness", "Psalms 30:11"),
        C("my people, don't you realise your body is God's house and his Spirit is staying inside you", "1 Corinthians 3:16", "1 Corinthians 6:19"),
        C("the one who started this good work in your life will complete it, God no dey abandon project", "Philippians 1:6"),
        C("people who plant with tears will harvest with shouting and joy", "Psalms 126:5"),
        C("two heads pass one, because if one person falls down the other one go lift am up", "Ecclesiastes 4:9", "Ecclesiastes 4:10"),
    };

    public static readonly (string Say, string[] Want)[] Misheard =
    {
        C("pray with out seizing", "1 Thessalonians 5:17"),
        C("the joy of the lord is my strent", "Nehemiah 8:10"),
        C("god has not given us the spear of fear", "2 Timothy 1:7"),
        C("no weapon form against you shell prosper", "Isaiah 54:17"),
        C("I can do all tings through christ", "Philippians 4:13"),
        C("the lord is my sheperd I shall not want", "Psalms 23:1"),
        C("cast all your cares upon him for he carest for you", "1 Peter 5:7"),
        C("I am the way the truth and the life no man cometh unto the farther but by me", "John 14:6"),
        C("for god so love the world that he gave his only forgotten son", "John 3:16"),
        C("be still and no that I am god", "Psalms 46:10"),
        C("weeping may endure for a knight but joy cometh in the mourning", "Psalms 30:5"),
        C("they that weight upon the lord shall renew there strength", "Isaiah 40:31"),
        C("all things worked together for good to them that loved god to them that are the cold according to his purpose", "Romans 8:28"),
        C("my god shall supply all you need according to his riches in glory by crisis jesus", "Philippians 4:19"),
        C("faith come by herring and herring by the word of god", "Romans 10:17"),
        C("trust in the lord with all thy hard and lean not unto thine own under standing", "Proverbs 3:5"),
        C("the teeth cometh not but for to steal and to kill and to destroy", "John 10:10"),
        C("with his strides we are healed", "Isaiah 53:5", "1 Peter 2:24"),
        C("the lord is my light and my salivation whom shall I fair", "Psalms 27:1"),
        C("greater is he that is in you then he that is in the whirled", "1 John 4:4"),
        C("a thousand shall fall at that side and ten thousand at thy right hand but it shall not come nigh thee", "Psalms 91:7"),
        C("Jesus swept", "John 11:35"),
        C("the earth is the lourds and the fullness they're of", "Psalms 24:1", "1 Corinthians 10:26", "1 Corinthians 10:28"),
        C("if my people which are cold by my name shall humble them selves and pray", "2 Chronicles 7:14"),
        C("seek ye first the kingdom of god and his right just ness", "Matthew 6:33"),
        C("the effectual fervent prayer of a righteous man avail it much", "James 5:16"),
        C("touch not mine anointed and do my profits no harm", "Psalms 105:15", "1 Chronicles 16:22"),
        C("be careful for nothing but in every thing by prayer and supplication with thanks giving", "Philippians 4:6"),
    };

    /// <summary>Church talk that sounds Bible-ish but names no particular verse: none of these may make a card.</summary>
    public static readonly string[] Negatives =
    {
        "God will do it.",
        "It is well.",
        "Receive it in Jesus name.",
        "The God of Elijah is in this place tonight.",
        "Somebody shout hallelujah!",
        "Can I get an amen?",
        "Next Sunday is thanksgiving service, bring your family.",
        "The women's fellowship meets on Saturday at ten in the church hall.",
        "Please silence your phones and keep the aisles clear.",
        "Ushers, please help our visitors find a seat.",
        "Father, we thank you for this beautiful day you have given us.",
        "Lord, we commit this service into your hands.",
        "Every chain of darkness, break in Jesus name.",
        "My helper will locate me this year.",
        "Our God is too faithful to fail.",
        "Jesus is Lord over this city.",
        "I am not moved by what I see, I am moved by what I believe.",
        "Last year I was jobless, today I have a car, God did it for me.",
        "My testimony is that my baby was born safely last Tuesday.",
        "The choir will now come and minister.",
        "Holy Ghost fire! Fire!",
        "Everything the enemy has stolen from you, recover it now.",
        "This year, your story will change.",
        "Shake the person next to you and say you are next in line for a miracle.",
        "I decree and declare that this is your year of open doors.",
        "Let somebody shout Jesus!",
        "We are trusting God for a bigger building.",
        "The vigil is on Friday night from ten till dawn.",
        "Bring your anointing oil for the special prayer session.",
        "Our offering today goes to the missions fund.",
        "Mummy G will lead us in praise and worship.",
        "Daddy is coming to minister at the convention this year.",
        "If you are new, please fill the visitors card.",
        "We are praying for all those writing exams this week.",
        "Lift your hands and worship the King of kings.",
        "God has been faithful to this ministry for twenty years.",
        "Heaven is our home, we are just passing through.",
        "No more delay in your life in Jesus name.",
        "Every closed door, open now!",
        "You are blessed and highly favoured.",
        "There is power in the blood of the Lamb, we sing it every Sunday.",
        "The sermon today is titled walking in divine favour.",
        "God's time is the best.",
        "Whatever you are going through, God is in control.",
        "Let go and let God.",
        "Prayer is the master key.",
        "Jesus is the answer to every question.",
        "Let us welcome our guest minister with a warm round of applause.",
        "We will be having baptism classes after the second service.",
        "The parking lot is full so please use the school field.",
        "Brother Emeka will now read the announcements.",
        "Ah, this God is too good o!",
        "My destiny helpers will find me in Jesus name.",
        "Every arrow of the enemy, go back to sender.",
        "We are covered by the blood of Jesus.",
        "God answers prayer, I am a living witness.",
        "Before I close, let me thank the technical team.",
        "The bus will leave for the retreat at seven in the morning.",
        "Remember to pay your dues for the building fund.",
        "As we pray, put your hand on your chest.",
        "Some of you came here with a heavy heart today.",
        "I prophesy into your life, you will laugh again this year.",
        "The devil has lost the battle over your family.",
        "Thank you Jesus, thank you Jesus, thank you Jesus.",
        "Excuse me, can someone move that blue car outside.",
        "We are celebrating our pastor's birthday next week.",
        "Welcome to everyone joining us online today.",
        "Bible study holds on Wednesday at six in the evening.",
        "In this church we don't joke with prayer.",
        "My father in the Lord taught me to fast on Mondays.",
        "I can feel God's presence in this room.",
        "Somebody here is about to receive a phone call with good news.",
        "We bind every spirit of confusion in this service.",
        "When praises go up, blessings come down.",
        "Our mission is to raise champions for Christ.",
        "Talk to your neighbour, say neighbour, it is your time.",
        "The Lord has been so good to this church.",
        "Let's sing that song one more time.",
        "Please remain standing as we read the word together.",
        "Your marriage will not break in Jesus name.",
        "Papa, we give you all the glory this morning.",
        "Our God is a miracle working God.",
    };

    static readonly Regex SentenceEnd = new(@"(?<=[.!?;])\s+");

    /// <summary>Everything found for one line on a fresh finder, its sentences fed one at a time in order.</summary>
    static List<Detection> Hear(BibleLibrary lib, QuoteMatcher quotes, KeywordMatcher keys, string line)
    {
        var f = new ScriptureFinder(lib, quotes, keys);
        var got = new List<Detection>();
        foreach (var s in SentenceEnd.Split(line).Where(s => s.Trim().Length > 0)) got.AddRange(f.OnFinal(s));
        return got;
    }

    static bool Counts(Detection d, string[] want) => want.Any(w => d.Ref.Display == w || d.Ref.Display.StartsWith(w + "-"));
    static string Show(IEnumerable<Detection> ds) => ds.Any() ? string.Join(", ", ds.Select(d => $"{d.Ref.Display} ({d.KindLabel})")) : "nothing";

    /// <summary>Warnings only: a reference that is not a real book/verse, short lines outside 2-8 words, repeated lines.</summary>
    static void SelfCheck(BibleLibrary lib)
    {
        var bad = new List<string>();
        var bible = lib.Reference;
        foreach (var (cat, set) in new[] { ("short", Short), ("brief", Brief), ("paraphrase", Paraphrase), ("misheard", Misheard) })
            foreach (var (say, want) in set)
                foreach (var w in want)
                {
                    var m = Regex.Match(w, @"^(.+) (\d+):(\d+)$");
                    var book = m.Success ? Books.All.FirstOrDefault(b => b.Name == m.Groups[1].Value) : null;
                    if (book == null) { bad.Add($"{cat}: '{w}' is not a book name the app uses"); continue; }
                    if (bible?.GetVerse(book.Number, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)) == null)
                        bad.Add($"{cat}: '{w}' not found in {bible?.Abbrev}");
                }
        // Copyright guard: a test line must be KJV wording or our own. Warn when the line shares a longer run of words
        // with a modern version's text of the wanted verse than with the KJV's (6+ words). Prints numbers only.
        static int Run(string[] a, string[] b)
        {
            int best = 0;
            for (int i = 0; i < a.Length; i++)
                for (int j = 0; j < b.Length; j++)
                {
                    int n = 0;
                    while (i + n < a.Length && j + n < b.Length && a[i + n] == b[j + n]) n++;
                    if (n > best) best = n;
                }
            return best;
        }
        foreach (var (cat, set) in new[] { ("short", Short), ("brief", Brief), ("paraphrase", Paraphrase), ("misheard", Misheard) })
            foreach (var (say, want) in set)
            {
                // Longest run with the KJV over all wanted verses, against the longest with each other version.
                var heard = SpokenText.Words(say);
                var refs = want.Select(w => Regex.Match(w, @"^(.+) (\d+):(\d+)$")).Where(m => m.Success)
                    .Select(m => (Book: Books.All.FirstOrDefault(b => b.Name == m.Groups[1].Value), Ch: int.Parse(m.Groups[2].Value), Vs: int.Parse(m.Groups[3].Value), Name: m.Value))
                    .Where(r => r.Book != null).ToList();
                int Len(BibleVersion v) => refs.Select(r => v.GetVerseOrJoined(r.Book!.Number, r.Ch, r.Vs) is { } t ? Run(heard, SpokenText.Words(t.Text)) : 0).DefaultIfEmpty(0).Max();
                int kjv = bible == null ? 0 : Len(bible);
                foreach (var v in lib.Versions.Where(v => v != bible))
                {
                    int r = Len(v);
                    if (r >= 6 && r > kjv) bad.Add($"{cat}: \"{say}\" shares {r} words in a row with {v.Abbrev} (KJV: {kjv})");
                }
            }
        foreach (var (say, _) in Short)
        {
            int n = SpokenText.Words(say).Length;
            if (n < 2 || n > 8) bad.Add($"short: \"{say}\" is {n} words");
        }
        var all = Short.Concat(Brief).Concat(Paraphrase).Concat(Misheard).Select(c => c.Say).Concat(Negatives);
        foreach (var g in all.GroupBy(s => s.ToLowerInvariant()).Where(g => g.Count() > 1)) bad.Add($"repeated line: \"{g.Key}\"");
        Console.WriteLine($"  test set: {Short.Length} short, {Brief.Length} brief, {Paraphrase.Length} paraphrase, {Misheard.Length} misheard, {Negatives.Length} negatives");
        foreach (var b in bad) Console.WriteLine("  WARNING " + b);
    }

    // Floors a few points under today's scores (short 62/65, brief 48/52, misheard 25/28, paraphrase 48/77,
    // 1 wrong verse, 1 stray card alone, 2 as one sermon), so small tuning passes but losing a matcher fails.
    static readonly Dictionary<string, int> Floor = new() { ["short"] = 58, ["brief"] = 44, ["paraphrase"] = 46, ["misheard"] = 22 };

    // Returns pass/fail checks for Program to count; the details above them are printed as a report.
    public static List<(string Label, bool Ok)> Run(BibleLibrary lib, QuoteMatcher quotes, KeywordMatcher keys)
    {
        var checks = new List<(string Label, bool Ok)>();
        try
        {
            Console.WriteLine("\n=== HARD CASES ===");
            SelfCheck(lib);
            var scores = new List<string>();
            int wrongAll = 0;

            foreach (var (cat, set) in new[] { ("short", Short), ("brief", Brief), ("paraphrase", Paraphrase), ("misheard", Misheard) })
            {
                int right = 0, extra = 0;
                var missed = new List<string>(); var wrong = new List<string>(); var extras = new List<string>();
                foreach (var (say, want) in set)
                {
                    var got = Hear(lib, quotes, keys, say);
                    if (got.Count == 0) missed.Add($"\"{say}\" -> nothing   [wanted {string.Join(" / ", want)}]");
                    else if (got.Any(d => Counts(d, want)))
                    {
                        right++;
                        if (got.Any(d => !Counts(d, want))) { extra++; extras.Add($"\"{say}\" -> {Show(got)}"); }
                    }
                    else wrong.Add($"\"{say}\" -> {Show(got)}   [wanted {string.Join(" / ", want)}]");
                }
                Console.WriteLine($"\n--- {cat}: {right} of {set.Length} found right, {missed.Count} missed, {wrong.Count} wrong verse" + (extra > 0 ? $" ({extra} right but with an extra card)" : ""));
                if (missed.Count > 0) { Console.WriteLine("  missed:"); foreach (var x in missed) Console.WriteLine("    " + x); }
                if (wrong.Count > 0) { Console.WriteLine("  wrong verse:"); foreach (var x in wrong) Console.WriteLine("    " + x); }
                if (extras.Count > 0) { Console.WriteLine("  right, plus an extra card:"); foreach (var x in extras) Console.WriteLine("    " + x); }
                wrongAll += wrong.Count;
                checks.Add(($"hard cases, {cat}: {right} of {set.Length} found (need {Floor[cat]})", right >= Floor[cat]));
                scores.Add($"SCORE {cat,-10} {right,3} right / {missed.Count,3} missed / {wrong.Count,3} wrong   of {set.Length} ({100.0 * right / set.Length:F0}% right)");
            }

            // Negatives one at a time, each on a fresh finder.
            var alone = new List<string>();
            int aloneLines = 0;
            foreach (var t in Negatives)
            {
                var got = Hear(lib, quotes, keys, t);
                if (got.Count > 0) aloneLines++;
                foreach (var d in got) alone.Add($"{d.Ref.Display} ({d.KindLabel}{(d.GoesLive ? ", GOES LIVE" : "")}) <- \"{t}\"");
            }
            // ...and in order as one sermon on one finder (sentences can combine with the ones before).
            var sermon = new List<string>();
            {
                var f = new ScriptureFinder(lib, quotes, keys);
                foreach (var t in Negatives)
                    foreach (var s in SentenceEnd.Split(t).Where(s => s.Trim().Length > 0))
                        foreach (var d in f.OnFinal(s)) sermon.Add($"{d.Ref.Display} ({d.KindLabel}{(d.GoesLive ? ", GOES LIVE" : "")}) <- \"{t}\"");
            }
            Console.WriteLine($"\n--- negatives: {Negatives.Length} lines; one at a time: {alone.Count} stray card(s) on {aloneLines} line(s); as one sermon: {sermon.Count} stray card(s)");
            if (alone.Count > 0) { Console.WriteLine("  one at a time:"); foreach (var x in alone) Console.WriteLine("    " + x); }
            if (sermon.Count > 0) { Console.WriteLine("  as one sermon:"); foreach (var x in sermon) Console.WriteLine("    " + x); }
            scores.Add($"SCORE negatives  {Negatives.Length - aloneLines,3} clean / {aloneLines,3} with a stray card (one at a time, {alone.Count} cards); {sermon.Count} stray card(s) as one sermon");

            checks.Add(($"hard cases: {wrongAll} wrong verse(s) (allowed 1)", wrongAll <= 1));
            checks.Add(($"hard cases, ordinary lines one at a time: {alone.Count} stray card(s) (allowed 1)", alone.Count <= 1));
            checks.Add(($"hard cases, ordinary lines as one sermon: {sermon.Count} stray card(s) (allowed 2)", sermon.Count <= 2));
            checks.Add(("hard cases: no ordinary line goes live by itself", !alone.Concat(sermon).Any(x => x.Contains("GOES LIVE"))));

            Console.WriteLine();
            foreach (var s in scores) Console.WriteLine(s);
        }
        catch (Exception e)
        {
            checks.Add(("hard cases could not run: " + e.Message, false));
        }
        return checks;
    }
}
