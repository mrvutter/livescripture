using System.Runtime.InteropServices;

namespace LiveScripture.Speech;

/// <summary>Says whether this computer has a separate graphics card, to pick a speech model it can keep up with.</summary>
static class Graphics
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevicesW(string? device, uint index, ref DisplayDevice dd, uint flags);

    public static IEnumerable<string> Cards()
    {
        for (uint i = 0; i < 32; i++)
        {
            var d = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            if (!EnumDisplayDevicesW(null, i, ref d, 0)) yield break;
            yield return d.Description;
        }
    }

    static readonly string[] Strong = { "RTX", "GTX", "Quadro", "Radeon RX", "Radeon Pro W", "Arc(TM) A", "Arc(TM) B", "Arc A", "Arc B" };
    /// <summary>True for a separate graphics card that runs speech well. Tests can pretend there is none (LIVESCRIPTURE_TEST_NO_CARD=1).</summary>
    public static bool IsStrong { get; } = Environment.GetEnvironmentVariable("LIVESCRIPTURE_TEST_NO_CARD") != "1"
        && Cards().Any(c => Strong.Any(s => c.Contains(s, StringComparison.OrdinalIgnoreCase)));

    [DllImport("ucrtbase.dll", CharSet = CharSet.Ansi)]
    static extern int _putenv_s(string name, string value);

    /// <summary>
    /// Without a strong card the speech engine must not touch the graphics chip at all. On built-in Intel graphics it
    /// otherwise picks that chip, and there the standard model crashed the app on load and the large one ran 4–5 times
    /// slower than speech (measured on UHD 630). The processor reads the standard model at about a seventh of real time.
    /// Call before the engine starts its backends; the engine reads this setting from the C runtime, so both copies are set.
    /// </summary>
    public static void KeepEngineOffWeakGraphics()
    {
        if (IsStrong) return;
        Environment.SetEnvironmentVariable("GGML_VK_VISIBLE_DEVICES", "none");
        try { _putenv_s("GGML_VK_VISIBLE_DEVICES", "none"); } catch { }
    }
}
