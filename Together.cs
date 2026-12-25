using System.Runtime.InteropServices;

namespace Earmark;

/// <summary>The far end of a line: plays what it is given on one output, with a short cushion so nothing tears.</summary>
internal sealed class Outlet
{
    private const int Cushion = 1200;                                     // 25 ms, and more if that turns out to be too little
    private readonly IAudioClient _play;
    private readonly IAudioRenderClient _render;
    private readonly IAudioClockAdjustment _clock;
    private readonly int _room;
    private int _cushion = Cushion;
    private float _fill = Cushion;

    public Outlet(IMMDevice output)
    {
        (_play, _render, _clock) = Audio.Play(output);
        _play.GetBufferSize(out _room);
    }

    public bool Playing { get; private set; }

    /// <param name="x">Left and right in turn, 48 kHz.</param>
    public void Put(float[] x)
    {
        int n = x.Length / 2;
        _play.GetCurrentPadding(out int pad);
        if (!Playing || pad == 0)
        {
            if (Playing) _cushion = Math.Min(_cushion + 480, 2880);       // this PC needs more time
            _render.GetBuffer(_cushion, out _);
            _render.ReleaseBuffer(_cushion, 2);                           // 2: silence
            _fill = pad = _cushion;
            if (!Playing) _play.Start();
            Playing = true;
        }
        _fill += .003f * (pad - _fill);
        if (pad + n > _room) return;
        _render.GetBuffer(n, out var to);
        Marshal.Copy(x, 0, to, 2 * n);
        _render.ReleaseBuffer(n, 0);
    }

    /// <summary>Nothing to play for now, which lets the buds go to another device.</summary>
    public void Rest() { if (!Playing) return; _play.Stop(); _play.Reset(); Playing = false; }

    /// <summary>Two clocks never agree. This keeps the wait between them the same length, by a few millionths.</summary>
    public void Trim() { try { _clock.SetSampleRate(Song.Rate * (1 + Math.Clamp((_fill - _cushion) * 5e-7f, -3e-4f, 3e-4f))); } catch (Exception e) when (e is COMException or InvalidComObjectException) { } }

    public void Stop() { try { _play.Stop(); } catch (COMException) { } }
}

/// <summary>Plays whatever this PC plays on a second output as well, for a second pair of ears.</summary>
/// <param name="ended">It stopped by itself: their pair left, or Windows now plays to it directly.</param>
internal sealed class Together(Action ended)
{
    private object? _run;

    /// <summary>The second output, or null while nobody shares.</summary>
    public string? To { get; private set; }
    /// <summary>How loud it is this moment, 0 to 1. For the picture.</summary>
    public float Now { get; private set; }

    public void Start(string to)
    {
        if (to == To) return;
        To = to;
        var run = _run = new object();
        new Thread(() => Work(run, to)) { IsBackground = true, Name = "together", Priority = ThreadPriority.Highest }.Start();
    }

    public void Stop() { _run = To = null; Now = 0; }

    private void Work(object run, string to)
    {
        int faults = 0;
        while (_run == run && faults < 4)
        {
            IAudioClient? hear = null;
            Outlet? theirs = null;
            using var ready = new AutoResetEvent(false);
            try
            {
                if (Audio.Output(Tuner.Where) is not { } from || Audio.Which(from) is var mine && mine == to || Audio.Find(to) is not { } device) break; // it would hear itself
                (hear, var capture) = Audio.Overhear(from, ready);
                theirs = new Outlet(device);
                hear.Start();
                var x = new float[960];
                float fade = 0;
                long heard = 0, look = Environment.TickCount64;
                while (_run == run)
                {
                    ready.WaitOne(10);
                    long now = Environment.TickCount64;
                    int e;
                    while ((e = capture.GetBuffer(out var data, out int n, out int flags, out _, out _)) == 0 && n > 0)
                    {
                        if (x.Length != 2 * n) x = new float[2 * n];
                        if ((flags & 2) == 0) Marshal.Copy(data, x, 0, 2 * n); else Array.Clear(x);
                        capture.ReleaseBuffer(n);
                        float top = 0;
                        for (int i = 0; i < x.Length; i++) { top = MathF.Max(top, MathF.Abs(x[i])); x[i] *= fade; if ((i & 1) == 1) fade = MathF.Min(fade + .001f, 1); }
                        Now = MathF.Max(top, Now * .9f);
                        if (top > 0) heard = now;
                        if (top > 0 || theirs.Playing) theirs.Put(x);
                    }
                    if (e < 0) Marshal.ThrowExceptionForHR(e);
                    if (now - heard > 400) { theirs.Rest(); fade = Now = 0; } // Windows sends nothing while nothing plays
                    if (now - look < 300) continue;
                    look = now;
                    theirs.Trim();
                    if (Audio.Output(Tuner.Where) is { } usual && Audio.Which(usual) != mine) break; // the first pair is another one now
                    faults = 0;
                }
            }
            catch (Exception e) when (e is COMException or InvalidCastException or UnauthorizedAccessException) { faults++; Thread.Sleep(300); }
            finally { try { hear?.Stop(); } catch (COMException) { } theirs?.Stop(); }
            if (!Audio.There(to)) break;
        }
        if (_run != run) return;
        Stop();
        ended();
    }
}
