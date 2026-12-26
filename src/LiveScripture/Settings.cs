using System.IO;
using System.Text.Json;

namespace LiveScripture;

public sealed class Settings
{
    public string Version { get; set; } = "NKJV";
    /// <summary>The chosen microphone. Null until one is chosen by hand.</summary>
    public string? MicId { get; set; }
    public string? MicName { get; set; }
    /// <summary>Only read, from settings saved before 1.3.4: its place in the list, which changes as microphones come and go.</summary>
    public int MicIndex { get; set; } = 0;
    public string? ModelPath { get; set; }
    /// <summary>Where the Bible files are, when not in the usual folder.</summary>
    public string? BibleFolder { get; set; }
    public string? OutputDevice { get; set; }
    public bool LowerThird { get; set; } = false;
    public bool KeepOnTop { get; set; } = true;
    /// <summary>Verses the pastor names go straight to the screen. On unless switched off. (Named differently from the
    /// older "AutoShow", which was off by default, so an old settings file doesn't keep it off.)</summary>
    public bool AutoLive { get; set; } = true;
    /// <summary>Dark, Light, or System (match Windows).</summary>
    public string Appearance { get; set; } = "Dark";
    /// <summary>Ask about once a day whether a newer version is out.</summary>
    public bool LookForUpdates { get; set; } = true;
    public DateTime? LastUpdateCheck { get; set; }
    /// <summary>The first-time tour was taken or turned down: it is not offered again.</summary>
    public bool TourSeen { get; set; }
    public bool ShowTips { get; set; } = true;
    /// <summary>How many of the tips have been read.</summary>
    public int TipsRead { get; set; }
    public bool SaveTranscript { get; set; } = true;
    public SlideStyle Style { get; set; } = new();
    /// <summary>1 = the projected font has been moved from the old standard (Segoe UI) to Tahoma. Done once, so a font
    /// chosen afterwards in Screen look, Segoe UI included, stays.</summary>
    public int LookVersion { get; set; }

    internal static string FilePath => Path.Combine(App.DataDir, "settings.json");

    public static Settings Load()
    {
        Settings s = new();
        try { if (File.Exists(FilePath)) s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        if (s.LookVersion < 1)
        {
            if (s.Style.FontFamily == "Segoe UI") s.Style.FontFamily = "Tahoma";
            if (s.Style.RefFontFamily == "Segoe UI") s.Style.RefFontFamily = "Tahoma";
            s.LookVersion = 1;
        }
        // The built-in picture lives in the app's own folder, which moves when the app is updated: point at today's copy.
        if (s.Style.BackgroundImage is { } bg && !File.Exists(bg)
            && bg.EndsWith(Path.Combine("Backgrounds", "Deep blue.jpg"), StringComparison.OrdinalIgnoreCase))
            s.Style.BackgroundImage = SlideStyle.StandardBackground;
        return s;
    }

    /// <summary>Set in every test mode (--snapshot): tests read the operator's settings but must never write them.</summary>
    public static bool ReadOnly { get; set; }

    public void Save()
    {
        if (ReadOnly) return;
        try
        {
            Directory.CreateDirectory(App.DataDir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
