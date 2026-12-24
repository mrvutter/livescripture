namespace LiveScripture.Speech;

/// <summary>
/// Decides, for each 30 ms of sound, whether somebody is speaking: down to a whisper, and over a fan, a generator or a crowd.
///  * Rumble and hum are taken out before measuring (a whisper is all breath, high up; a generator is mostly low down).
///  * The room's own noise is the quiet end of the last three seconds. Speech always has gaps in it, so this holds while
///    somebody is speaking too, and a fan switched on halfway is learnt within seconds.
///  * Speaking has to last a few frames to begin (a click does not), and less loudness keeps it going than starts it, so soft
///    word endings are not cut off.
/// </summary>
public sealed class VoiceGate
{
    const int Memory = 100;            // frames of 30 ms: three seconds
    const float Least = 0.0007f;       // below this is electrical hiss, not a voice
    const float ToStart = 2.2f, ToGoOn = 1.6f;          // how far a voice stands out of a quiet or ordinary room
    const float ToStartLoud = 1.35f, ToGoOnLoud = 1.15f; // and of a room as loud as the preacher, where it hardly can

    readonly float[] _last = new float[Memory];
    readonly float[] _sorted = new float[Memory];
    int _count, _next;
    int _recentLoud;                   // one bit a frame: loud enough to start
    float _x1, _x2, _y1, _y2;
    // High-pass at 250 Hz (second-order Butterworth, 16 kHz).
    const float B0 = 0.93293f, A1 = -1.86136f, A2 = 0.87035f;

    /// <summary>The room's noise, as last measured.</summary>
    public float Noise { get; private set; }

    public void Reset() { _count = _next = _recentLoud = 0; _x1 = _x2 = _y1 = _y2 = 0; Noise = 0; }

    /// <summary>Measures one frame. Starts: a voice has begun. GoesOn: loud enough to be part of a phrase already begun.</summary>
    public (bool Starts, bool GoesOn, float Loudness) Next(float[] frame)
    {
        double sum = 0;
        foreach (var x in frame)
        {
            float y = B0 * (x - 2 * _x1 + _x2) - A1 * _y1 - A2 * _y2;
            _x2 = _x1; _x1 = x; _y2 = _y1; _y1 = y;
            sum += y * y;
        }
        float loud = (float)Math.Sqrt(sum / frame.Length);
        _last[_next] = loud; _next = (_next + 1) % Memory; if (_count < Memory) _count++;
        Array.Copy(_last, _sorted, _count); Array.Sort(_sorted, 0, _count);
        Noise = _sorted[_count / 8];
        // In a very loud room, let more through: the speech model tells words from a crowd better than loudness does.
        float roar = Math.Clamp((Noise - 0.02f) / 0.03f, 0, 1);
        bool start = loud > Math.Max(Least, Noise * (ToStart + (ToStartLoud - ToStart) * roar));
        _recentLoud = (_recentLoud << 1 | (start ? 1 : 0)) & 0b11111;
        return (System.Numerics.BitOperations.PopCount((uint)_recentLoud) >= 3, loud > Math.Max(Least, Noise * (ToGoOn + (ToGoOnLoud - ToGoOn) * roar)), loud);
    }
}
