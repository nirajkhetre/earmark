using System.Numerics;
using System.Runtime.InteropServices;

namespace Earmark;

/// <summary>Tells speech from typing, fans, knocks and beeps, without a model: a voice is a tone between 75 and 400 Hz that keeps gliding and comes in syllables.</summary>
public sealed class Speech
{
    public const int Rate = 16000;
    private const int Hop = 256, Look = 512, Short = 40, Long = 213; // 16 ms steps, 32 ms at a time, 400 down to 75 Hz
    private const int Memory = 110;                                  // hops: about 1.8 s

    private readonly float[] _x = new float[Look + Long];
    private readonly (bool Voiced, float Glide)[] _past = new (bool, float)[Memory];
    private int _fill, _at, _run;
    private float _floor = -50, _pitch, _lo, _hi, _hi2;
    private readonly float[] _levels = [-99, -99, -99];             // of the last three steps, newest first

    /// <summary>Someone is speaking, judged over the last two seconds.</summary>
    public bool Now { get; private set; }

    public void Feed(ReadOnlySpan<short> pcm)
    {
        foreach (var s in pcm)
        {
            float v = s / 32768f;
            _lo += .05f * (v - _lo); v -= _lo;       // most of a fan is below 130 Hz, most hiss above 1300
            _hi += .4f * (v - _hi); _hi2 += .4f * (_hi - _hi2);
            _x[_x.Length - Hop + _fill] = _hi2;
            if (++_fill < Hop) continue;
            _fill = 0;
            Step();
            Array.Copy(_x, Hop, _x, 0, _x.Length - Hop);
        }
    }

    private void Step()
    {
        float e = 1e-9f;
        for (int i = Long; i < _x.Length; i++) e += _x[i] * _x[i];
        float level = 10 * MathF.Log10(e / Look);
        _floor = level < _floor ? _floor + .25f * (level - _floor) : MathF.Min(_floor + .03f, level); // falls at once, climbs 2 dB a second

        float pitch = level > _floor + 6 && level > -72 ? Pitch() : 0, glide = 0;
        bool goes = pitch > 0 && _pitch > 0 && MathF.Abs(glide = MathF.Log2(pitch / _pitch)) < .14f;
        _run = goes ? _run + 1 : 0;
        _pitch = pitch;
        _past[_at] = (_run >= 2 && level > _levels[0] - 2 && level > _levels[2] - 2, MathF.Abs(glide)); // a knock rings too, but it only ever fades
        (_levels[2], _levels[1], _levels[0]) = (_levels[1], _levels[0], level);
        _at = (_at + 1) % Memory;

        int voiced = 0, parts = 0, moving = 0;
        bool was = false;
        for (int k = 0; k < Memory; k++)
        {
            var (v, g) = _past[(_at + k) % Memory];
            if (v) { voiced++; if (g > .004f) moving++; if (!was) parts++; }
            was = v;
        }
        // Known limit: tuned on synthetic voices and noises. A room that sets it off wrongly needs more voiced time here.
        Now = voiced >= 18 && parts >= 2 && moving > voiced * .25f;
    }

    /// <summary>The pitch in hertz when the last 32 ms repeat themselves the way a voice does, else 0.</summary>
    private float Pitch()
    {
        Span<float> match = stackalloc float[Long + 1];
        var now = _x.AsSpan(Long, Look);
        float own = Dot(now, now), best = 0;
        for (int lag = Short; lag <= Long; lag++)
        {
            var then = _x.AsSpan(Long - lag, Look);
            match[lag] = Dot(now, then) / MathF.Sqrt(own * Dot(then, then) + 1e-12f);
            best = MathF.Max(best, match[lag]);
        }
        if (best < .46f) return 0;
        for (int lag = Short + 1; lag < Long; lag++) // the first strong peak, or the pitch would jump an octave down
            if (match[lag] > .88f * best && match[lag] >= match[lag - 1] && match[lag] >= match[lag + 1])
            {
                float a = match[lag - 1], b = match[lag], c = match[lag + 1], d = a - 2 * b + c;
                return Rate / (lag + (d == 0 ? 0 : .5f * (a - c) / d));
            }
        return 0;
    }

    private static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        var sum = Vector<float>.Zero;
        for (int i = 0; i + Vector<float>.Count <= a.Length; i += Vector<float>.Count) sum += new Vector<float>(a[i..]) * new Vector<float>(b[i..]); // 512 fits any vector size
        return Vector.Sum(sum);
    }
}

/// <summary>Listens to the PC's own microphone for someone speaking. The sound is looked at and dropped: nothing is kept or sent.</summary>
/// <param name="talking">True when someone starts, false when nobody has spoken for a while.</param>
/// <param name="failed">Why it can't listen.</param>
internal sealed class Voice(Action<bool> talking, Action<string> failed)
{
    private const int Quiet = 6000; // people pause; the room stays open this long after the last word
    private object? _run;

    public void Listen(bool on)
    {
        if (on == (_run != null)) return;
        _run = on ? new object() : null;
        if (on) new Thread(() => Run(_run)) { IsBackground = true, Name = "voice" }.Start();
    }

    private void Run(object? run)
    {
        bool open = false, complained = false;
        while (run != null && _run == run)
            try
            {
                if (Audio.Microphone() is not { } mic) throw new COMException("This PC has no microphone of its own to listen with.");
                var (client, capture) = Audio.Listen(mic);
                try
                {
                    var speech = new Speech();
                    long heard = 0, busy = 0;
                    while (_run == run)
                    {
                        Thread.Sleep(80);
                        int e;
                        while ((e = capture.GetBuffer(out var data, out int n, out int flags, out _, out _)) == 0 && n > 0)
                        {
                            var pcm = new short[n];
                            if ((flags & 2) == 0) Marshal.Copy(data, pcm, 0, n); // else the buffer is meant as silence
                            speech.Feed(pcm);
                            capture.ReleaseBuffer(n);
                        }
                        if (e < 0) Marshal.ThrowExceptionForHR(e);
                        long now = Environment.TickCount64;
                        if (speech.Now) heard = now;
                        if (!open && speech.Now && now > busy)
                        {
                            if (Audio.InCall()) busy = now + 3000; // your own voice in a meeting isn't someone wanting you
                            else talking(open = true);
                        }
                        if (open && now - heard > Quiet) talking(open = false);
                    }
                }
                finally { client.Stop(); Marshal.ReleaseComObject(capture); Marshal.ReleaseComObject(client); }
            }
            catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidCastException)
            {
                if (!complained) failed(e is UnauthorizedAccessException ? "Windows doesn't let apps use the microphone. Allow it in Settings, Privacy, Microphone." : e.HResult == unchecked((int)0x88890004) ? "" : e.Message);
                complained = true;
                for (int i = 0; i < 30 && _run == run; i++) Thread.Sleep(100); // unplugged, or taken away for a moment
            }
        if (open) talking(false);
    }
}
