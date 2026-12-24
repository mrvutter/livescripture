namespace LiveScripture.Core;

/// <summary>One microphone or sound-card input. The Id is Windows' own name for it and stays the same when others come and go;
/// its place in the list does not.</summary>
public sealed record Mic(string Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Which microphone to use when the list changes.</summary>
public static class MicChoice
{
    /// <summary>The operator's own choice whenever it is plugged in; otherwise the one in use, if it is still there;
    /// otherwise the computer's normal one. A microphone nobody chose never takes over by itself. Null when there is none.</summary>
    public static Mic? Pick(IReadOnlyList<Mic> now, Mic? wanted, Mic? inUse, string? normalId) =>
        Find(now, wanted) ?? Find(now, inUse) ?? now.FirstOrDefault(m => m.Id == normalId) ?? now.FirstOrDefault();

    /// <summary>The same microphone in today's list. Moved to another USB socket it gets a new Id, so its name counts too,
    /// but only when a single one has that name.</summary>
    public static Mic? Find(IReadOnlyList<Mic> now, Mic? m)
    {
        if (m == null) return null;
        if (now.FirstOrDefault(x => x.Id == m.Id) is { } same) return same;
        var named = now.Where(x => x.Name == m.Name).Take(2).ToList();
        return named.Count == 1 ? named[0] : null;
    }
}
