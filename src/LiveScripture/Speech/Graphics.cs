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
    public static bool IsStrong { get; } = Cards().Any(c => Strong.Any(s => c.Contains(s, StringComparison.OrdinalIgnoreCase)));
}
