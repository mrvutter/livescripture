namespace LiveScripture.Core;

public sealed record ScriptureRef(int Book, int Chapter, int VerseFrom, int VerseTo)
{
    public bool WholeChapter => VerseFrom == 0;
    public string Display
    {
        get
        {
            var b = Books.Get(Book).Name;
            if (WholeChapter) return $"{b} {Chapter}";
            return VerseTo > VerseFrom ? $"{b} {Chapter}:{VerseFrom}-{VerseTo}" : $"{b} {Chapter}:{VerseFrom}";
        }
    }
    public override string ToString() => Display;
}

public enum DetectionKind { SaidReference, SameChapter, Quoted, SoundsLike }

public sealed record Detection(ScriptureRef Ref, DetectionKind Kind, double Confidence, string Heard)
{
    /// <summary>The reference runs to the last word heard, so more numbers may still be coming ("Romans eight twenty…").</summary>
    public bool AtEnd { get; init; }

    /// <summary>How many verses to move: "next verse" (+1), "previous verse" (-1), "go back two verses" (-2). 0 when a verse was named.</summary>
    public int Step { get; init; }

    /// <summary>"Back to verse two": asked for again, even if it was already named in the same breath.</summary>
    public bool Return { get; init; }

    /// <summary>Said before something that is already on the screen, and only made out now: listed, never put up.</summary>
    public bool Past { get; init; }

    /// <summary>For a quote: the version whose wording is closest to what was heard (null if several tie).</summary>
    public string? HeardVersion { get; init; }

    /// <summary>The pastor named this verse ("John three sixteen", "now verse seventeen"), so it may go straight to the
    /// screen. A chapter on its own ("turn to Psalm 23") waits for the verse; quotes are the app's judgement and wait for a person.</summary>
    public bool GoesLive => !Past && Kind is DetectionKind.SaidReference or DetectionKind.SameChapter && !Ref.WholeChapter;

    public string KindLabel => Kind switch
    {
        DetectionKind.SaidReference => "said",
        DetectionKind.SameChapter => "same chapter",
        DetectionKind.Quoted => "quoted",
        _ => "sounds like",
    };
}
