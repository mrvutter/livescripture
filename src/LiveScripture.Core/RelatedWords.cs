namespace LiveScripture.Core;

/// <summary>
/// The glossary: words people say in place of the Bible's ("bow" for "fall down", "salary" for "wages", "torch" for "lamp").
/// Written by hand, from our own knowledge of English; nothing in it is taken from any Bible version.
/// One line is one idea; a word may stand in several lines. Every form of a word counts (bow, bowed, boweth), so only one is listed.
/// To teach the app a new word, add it to the line it belongs to.
/// </summary>
public static class RelatedWords
{
    const string Lines = """
        bow kneel fall worship prostrate
        kneel knee bow
        fall collapse tumble crash drop crumble
        fall fell stumble slip
        throw cast hurl toss fling dump
        salary wages pay payment reward
        reward prize recompense payment
        price cost ransom
        reply answer respond response
        gentle soft meek mild humble tender
        calm quiet still peace turn
        anger wrath angry fury rage mad furious temper
        jealous envy envieth covet
        giant philistine goliath
        cry weep wept tears sob mourn wail
        cry shout call scream yell
        shout voice loud
        sad sorrow grief sorrowful mourning grieve
        joy happy glad rejoice merry cheerful gladness delight
        happy blessed
        happy please pleased pleasing
        laugh laughter mock scorn
        dance dancing leap
        start begin beginning first
        make create form fashion
        made created formed
        sky heaven firmament
        world earth
        top above high upon
        water sea waters
        sea ocean lake
        river stream brook flood
        storm wind tempest whirlwind flood
        boat ship ark vessel
        smart wise clever subtil cunning crafty subtle
        wise wisdom prudent understanding discerning sensible
        foolish fool stupid folly silly
        snake serpent viper dragon
        animal beast creature cattle
        creature beast
        sheep flock lamb fold
        goat kid
        pig swine hog
        rooster cock
        crow crew
        donkey ass colt
        horse chariot
        lion lions
        bird fowl dove eagle
        fish fishes net fisher fisherman
        whale fish
        deer hart hind
        cow ox calf bull cattle
        ant ants
        grasshopper locust
        dirt dust ground clay soil
        ground land earth field
        land country nation
        mountain hill
        rock stone
        desert wilderness
        road path way street highway
        gate door entrance
        close shut lock
        open opened
        wall walls
        house home dwelling tent tabernacle
        mansion room dwelling
        temple house sanctuary
        curtain veil
        roof housetop
        town city village
        farm field land
        farmer sower husbandman
        plant sow plow
        harvest reap crop gather
        harvest harvesters labourers
        crop fruit harvest
        fruit produce
        seed grain corn wheat
        weed tares thorns
        tree wood
        branch branches vine
        root stem
        garden eden
        bread loaf loaves food
        food meat eat provision
        eat devour consume swallow
        drink cup wine
        thirst thirsty pant long
        long desire crave yearn
        hungry hunger famine starve
        feast banquet supper dinner
        dinner supper meal
        dine sup eat
        oil ointment perfume anoint
        clothes garment raiment robe coat apparel vesture dress
        dress clothe gird wear
        shoe sandal
        edge hem border
        belt girdle
        ring crown
        torch lamp light candle lantern
        bright shine light glory
        dark darkness night gloom
        shadow shade
        morning day dawn daybreak
        early morning
        evening night
        midnight night
        moment twinkling instant
        quick quickly swift fast haste hastily
        slow slack
        always continually ever forever
        forever eternal everlasting ever
        eternal everlasting
        never ending everlasting eternal
        old ancient aged elder
        old gray hoary
        young youth
        child baby infant babe
        baby conceive bear son
        pregnant conceive child
        kid child children
        pikin child
        son daughter child
        boy lad child
        girl maid damsel maiden
        wife woman bride
        husband man bridegroom
        marry wife married marriage wedding
        parent father mother
        family house household
        brother brethren
        friend friends companion company neighbour
        neighbour neighbor
        stranger foreigner alien
        king ruler prince
        boss master lord
        master lord teacher
        ruler governor authority power
        servant slave bondservant
        slave bondage captive servant
        prisoner captive bound prison
        jail prison
        jailer keeper prison
        soldier army host warrior
        army host
        enemy foe adversary
        enemy adversary devil
        devil satan demon
        demon spirit devil unclean
        thief robber steal
        steal rob
        liar lie false
        lie deceive false
        trick wile wiles deceive scheme
        lazy sluggard slothful idle
        sleep slumber slept
        rest sleep
        wake awake arise
        rise arise raise risen
        raise lift exalt
        humble abase lowly
        proud pride haughty arrogant
        downfall destruction fall ruin
        ruin destroy corrupt destruction spoil
        destroy perish ruin
        die death dead perish
        kill slay slew murder
        kill smite smote strike
        hit smite strike slap beat
        slap smite
        beat scourge stripes
        wound stripes bruise
        hurt harm wound
        harm evil hurt
        blood bleed
        sick disease sickness infirmity ill illness
        sick plague disease pestilence
        heal cure whole healed
        medicine healing
        blind sight
        lame walk cripple
        deaf hear
        body flesh
        body temple
        heart soul spirit
        mind heart thought
        think thought meditate
        reason thought
        remember forget remembrance
        forget forsake
        ear hear listen
        hear listen hearken heard heareth
        obey keep hearken listen
        obey submit subject
        command commandment law order
        law commandment statutes
        rule law commandment
        word words saying
        word voice speech
        talk speak
        speak spake tell say
        tell declare proclaim
        announce proclaim preach declare publish
        preach gospel tidings
        news tidings gospel
        witness testify testimony
        promise covenant oath swear vow
        agreement covenant
        write written tablet
        book scroll
        teach instruct train learn
        train teach instruction
        discipline chasten correct correction rebuke
        correct right
        scold rebuke
        learn know consider
        understand understanding know
        realise know
        recognise know knew
        see behold saw look
        look eyes behold
        eye sight see
        watch keep guard
        guard keep protect
        protect keep shield defend
        protection shield refuge fortress
        hide hid hidden secret
        hiding secret refuge
        shelter refuge tabernacle
        safe safety secure
        save deliver rescue
        rescue deliver save
        salvation save saved
        saviour redeemer deliverer
        free liberty deliver loose freedom
        freedom liberty
        release loose
        tie bind bound
        untie loose
        forgive pardon remission
        pity mercy compassion
        mercy compassion mercies
        kind kindness goodness
        patient longsuffering patience suffereth endure
        bear endure suffer
        suffer affliction tribulation pain
        trouble tribulation affliction distress
        problem trouble affliction
        pain sorrow travail
        difficult hard strait narrow
        easy light
        easier easy
        heavy burden laden load
        load burden yoke
        tired weary faint
        exhausted weary faint
        weak weakness feeble infirmities
        strong strength mighty strengthen
        power strength might
        powerful mighty
        brave courage bold
        courage bold courageous
        fear afraid dread terror
        scared afraid
        worry anxious care careful
        discouraged dismayed
        hope trust wait
        wait patiently
        trust believe faith
        believe faith
        sure assurance substance confident
        confident confidence persuaded
        proof evidence
        see seen
        doubt unbelief waver
        true truth faithful
        truth word
        honest upright just
        good righteous
        righteous upright just godly
        holy sanctify saint
        holy pure clean
        clean wash purge cleanse
        wash washed cleanse
        dirty unclean filthy
        sin iniquity transgression trespass
        sinner wicked ungodly
        wicked evil ungodly
        evil bad wicked
        bad evil
        ruin corrupt
        character manners
        wrong iniquity trespass
        crime offence
        judge condemn judgment
        condemn judge condemnation
        punish punishment chasten
        punishment judgment
        blame fault
        accuse accusation
        deny denied
        betray deliver sold
        betrayed delivered covenanted
        sell sold
        buy bought purchase
        money mammon silver riches
        money price
        coin penny silver
        rich wealthy riches wealth
        poor needy
        treasure riches
        gain profit
        profit gain win
        lose lost loss
        win gain overcome
        victory overcome conquer
        conquer overcome subdue
        fight war battle wrestle
        fight wrestle strive contend
        war battle
        weapon sword arms
        armour armor shield
        shield buckler
        spear sword
        sling stone
        stab pierce
        nail nails print
        cross crucify tree
        gamble lots cast
        share part divide
        divide part split
        split divide divided part cleave
        torn rent tear
        tear rend rent
        break broken
        crush broken contrite bruise
        broken contrite
        build built builder
        foundation rock ground
        carry bear bare
        lift raise bear
        hold keep
        hug embrace neck
        kiss kissed
        touch handle
        follow after
        follower disciple disciples
        disciple follower
        leave depart forsake
        abandon forsake leave
        go depart
        leave forsaken
        run ran flee
        run race press
        flee escape
        escape flee deliver
        chase pursue drive
        chase rebuke
        goal mark prize
        finish end complete accomplish
        complete perfect perform finish
        perfect complete
        finished accomplished ended
        come came enter
        enter go
        arrive come came
        return turn back
        turn return
        change turn transform renew
        transform change changed
        new fresh renew
        fresh new
        travel journey went
        walk walked go
        step steps feet footsteps
        foot feet
        stand stood
        sit sat
        jump leap
        climb ascend
        ascend heaven
        descend down
        stretch hand
        hand arm
        finger hand
        mouth lips tongue
        tongue language tongues
        face countenance
        cheek face
        hair head
        head chief
        chief head ruler
        tail beneath
        big great large
        large great multitude
        huge great
        great mighty
        crowd multitude people
        plenty abundance plenteous abundantly
        abundance overflow plenteous
        overflow run over
        full filled
        small little least
        few small
        extra more
        enough sufficient suffice
        sufficient enough
        lack want
        empty void
        provide supply give
        supply provide
        gift present give
        give gave given
        free freely
        receive accept take
        take took
        accept receive
        refuse reject deny
        reject despise refused
        despise hate
        hate hatred
        love charity beloved
        charity love
        beautiful fair beauty comely
        beautiful lovely
        ugly
        ruby rubies jewel
        jewel precious rubies
        precious valuable
        valuable worth precious
        worthy worth
        gold golden
        clothes linen
        sharp sharpen
        speck mote
        log beam
        plank beam
        pearls pearl
        count number numbered
        number count
        divide portion
        portion inheritance
        inherit heir inheritance
        possession inheritance goods
        property goods substance
        goods possessions
        waste wasted squander
        wild riotous
        spend waste
        borrow lend
        debt owe debtor
        pray prayer supplication
        beg beseech ask
        ask request petition
        ask seek
        search seek look
        look seek
        find found
        thank thanksgiving thanks
        sing song sang psalm praises
        sing praise
        music harp song
        trumpet sound
        sound noise blow
        throne seat
        elder elders
        angel messenger
        messenger angel sent
        send sent
        prophet seer
        priest priests
        church congregation assembly
        congregation assembly
        gather assemble together
        together accord unity
        unity accord
        baptise baptize baptized baptism
        spit spue
        vomit spue
        hot fervent
        cold coldness
        fire flame burning
        burn fire flame
        smoke cloud
        cloud clouds
        rain shower
        lightning light
        thunder voice
        star stars
        sun sunrise
        salt salty
        pillar pillars
        pit den
        cave den
        cage den
        hole pit
        grave tomb sepulchre hell
        tomb sepulchre grave
        bury buried
        hell pit grave
        naked nakedness
        shame ashamed
        disgrace shame reproach
        insult upbraid reproach
        curse cursed
        bless blessed blessing
        favour favor grace
        grace favour
        glory honour
        honour honor respect
        majesty glory
        appoint ordain
        choose chosen elect
        pick choose chosen
        chosen elect peculiar
        belong peculiar own
        special peculiar
        unique only begotten
        plan purpose counsel thought
        purpose will
        future end expected
        advice counsel
        advise counsel
        guide lead direct
        lead led guide
        direct order guide
        shepherd pastor
        vision dream
        dream vision
        sign wonder miracle
        miracle sign wonder
        wonderful marvellous
        amazed astonished marvel
        surprised amazed astonished marvelled
        strange wonderful
        impossible possible
        job work labour
        work labour deed
        worker labourer
        effort work
        action deed
        busy labour
        season time
        year years
        week sabbath
        sabbath rest
        stay abide dwell remain
        live dwell abide
        remain abide
        lives liveth
        alive live quickened
        life live
        breath breathed spirit
        soul life
        near nigh nearer
        close nigh near
        far afar distant
        inside within
        front before
        behind back
        separate cut sever
        separate depart
        join cleave
        stick cleave
        cling cleave
        drown overflow
        safe dwell
        sharpen sharpeneth
        jump leaped
        wander stray astray
        stray astray lost
        lost astray
        crooked perverse
        straight strait
        simple plain
        plain clear
        secret mystery
        mystery hidden
        gossip talebearer whisperer
        quarrel strife contention
        argue strife contend
        fight quarrel strife
        greedy covetous
        greed covetousness
        stingy sparingly
        generous liberal bountifully
        cheat false deceit
        balance scale weight
        prostitute harlot whore
        adultery adulterer
        drunk drunken wine
        alcohol wine strong
        test prove tempt try
        temptation tempted
        try prove test
        obstacle stumblingblock
        victory triumph
        king reign
        rule reign dominion
        dominion rule
        kingdom reign
        """;

    static readonly Dictionary<string, HashSet<string>> _of = Build();

    static Dictionary<string, HashSet<string>> Build()
    {
        var d = new Dictionary<string, HashSet<string>>();
        foreach (var line in Lines.Split('\n'))
        {
            var terms = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(KeywordMatcher.Term).OfType<string>().Distinct().ToList();
            // The first word is the one said; the rest are what the Bible may have. It works the other way round too.
            foreach (var t in terms.Skip(1))
            {
                if (!d.TryGetValue(terms[0], out var a)) d[terms[0]] = a = new();
                if (!d.TryGetValue(t, out var b)) d[t] = b = new();
                a.Add(t); b.Add(terms[0]);
            }
        }
        return d;
    }

    static readonly HashSet<string> None = new();
    /// <summary>Search terms (see <see cref="KeywordMatcher.Term"/>) that mean nearly the same as this one.</summary>
    public static IReadOnlySet<string> Of(string term) => _of.TryGetValue(term, out var s) ? s : None;
    public static int Count => _of.Count;
}
