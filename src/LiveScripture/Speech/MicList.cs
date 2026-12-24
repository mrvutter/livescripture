using System.Runtime.InteropServices;
using LiveScripture.Core;
using NAudio.Wave;

namespace LiveScripture.Speech;

/// <summary>The microphones plugged in right now, in Windows' order, and the one Windows treats as normal.</summary>
public sealed record MicList(IReadOnlyList<Mic> Mics, string? NormalId)
{
    const uint IdOf = 0x0811, IdSizeOf = 0x0812, NormalOf = 0x2015;   // DRV_QUERYFUNCTIONINSTANCEID, DRV_QUERYFUNCTIONINSTANCEIDSIZE, DRVM_MAPPER_PREFERRED_GET

    [DllImport("winmm.dll")] static extern int waveInMessage(IntPtr device, uint message, IntPtr p1, IntPtr p2);

    public static MicList Read()
    {
        var mics = new List<Mic>();
        int count = WaveInEvent.DeviceCount;
        for (int i = 0; i < count; i++)
        {
            string name;
            try { name = WaveInEvent.GetCapabilities(i).ProductName; }
            catch (NAudio.MmException) { continue; }   // pulled out while the list was being read; the next look has it right
            mics.Add(new Mic(IdAt(i) ?? $"{name}#{i}", name));
        }
        return new MicList(mics, NormalIndex() is >= 0 and var n && n < count ? IdAt(n) : null);
    }

    /// <summary>Where this microphone is in Windows' list at this moment, or -1.</summary>
    public static int IndexOf(Mic mic)
    {
        int count = WaveInEvent.DeviceCount;
        for (int i = 0; i < count; i++) if (IdAt(i) == mic.Id) return i;
        for (int i = 0; i < count; i++) if (IdAt(i) == null && mic.Id == $"{WaveInEvent.GetCapabilities(i).ProductName}#{i}") return i;
        return -1;
    }

    static string? IdAt(int index)
    {
        IntPtr size = Marshal.AllocHGlobal(8), text = IntPtr.Zero;
        try
        {
            Marshal.WriteInt64(size, 0);
            if (waveInMessage(index, IdSizeOf, size, IntPtr.Zero) != 0) return null;
            int bytes = Marshal.ReadInt32(size);
            if (bytes is <= 2 or > 4096) return null;
            text = Marshal.AllocHGlobal(bytes);
            return waveInMessage(index, IdOf, text, bytes) == 0 ? Marshal.PtrToStringUni(text) : null;
        }
        finally { Marshal.FreeHGlobal(size); Marshal.FreeHGlobal(text); }
    }

    static int NormalIndex()
    {
        IntPtr index = Marshal.AllocHGlobal(4), flags = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.WriteInt32(index, -1); Marshal.WriteInt32(flags, 0);
            return waveInMessage(-1, NormalOf, index, flags) == 0 ? Marshal.ReadInt32(index) : -1;
        }
        finally { Marshal.FreeHGlobal(index); Marshal.FreeHGlobal(flags); }
    }
}
