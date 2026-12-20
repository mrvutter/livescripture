namespace LiveScripture;

/// <summary>One physical screen, measured in real pixels (the app is per-monitor DPI aware).</summary>
public sealed class DisplayInfo
{
    public int Number { get; init; }
    public string DeviceName { get; init; } = "";
    internal Native.RECT Bounds { get; init; }
    public bool IsPrimary { get; init; }

    /// <summary>The number Windows itself uses (\\.\DISPLAY4 is "Display 4"), so it matches Windows Settings and other programs.</summary>
    public string WindowsName
    {
        get
        {
            var digits = new string(DeviceName.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
            return digits.Length > 0 ? $"Display {digits}" : DeviceName;
        }
    }

    public string Label =>
        $"Screen {Number} ({WindowsName}{(IsPrimary ? ", main screen" : "")})";

    public override string ToString() => Label;

    public static List<DisplayInfo> GetAll()
    {
        var found = new List<(string dev, Native.RECT rect, bool primary)>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref Native.RECT _, IntPtr _) =>
        {
            var info = new Native.MONITORINFOEX { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFOEX>() };
            if (Native.GetMonitorInfo(hMon, ref info))
                found.Add((info.szDevice, info.rcMonitor, (info.dwFlags & 1) != 0));
            return true;
        }, IntPtr.Zero);

        // Number screens left-to-right, then top-to-bottom, the way people see them on the desk.
        return found
            .OrderBy(f => f.rect.Left).ThenBy(f => f.rect.Top)
            .Select((f, i) => new DisplayInfo { Number = i + 1, DeviceName = f.dev, Bounds = f.rect, IsPrimary = f.primary })
            .ToList();
    }
}
