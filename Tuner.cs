using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Windows.Media.Control;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Media = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace Earmark;

/// <param name="Much">How far to go towards the balance good records share, 0 to 100.</param>
/// <param name="Volume">same, even or louder.</param>
/// <param name="Low">Fuller sound while the PC's volume is low.</param>
public sealed record Taste(bool On = false, int Much = 70, string Volume = "same", bool Low = true);

/// <summary>Plays the music app's sound in its place, made to fit each song. It installs nothing, and nothing leaves the PC.</summary>
/// <param name="file">Where songs are remembered.</param>
internal sealed class Tuner(string file)
{
    /// <summary>"player|CABLE": follow this program on this output, whatever Windows says is playing. For testing.</summary>
    private static readonly string[]? Only = Environment.GetEnvironmentVariable("EARMARK_SONG")?.Split('|');
    public static bool Testing => Only != null;
    public static string? Where => Only?[1];
    private static bool _guarded;

    private readonly AutoResetEvent _look = new(false);
    private Dictionary<string, Heard>? _songs;
    private volatile Taste _want = new();
    private volatile bool _plain;
    private object? _run;
    private Thread? _thread;
    private volatile Line? _line;
    private string _app = "", _key = "", _title = "", _artist = "", _why = "", _shun = "";
    private long _played, _shunned;
    private int _faults;
    private (string Key, Song Song)? _past;                               // a song that just ended, to be written down
    private bool _known;

    public string? Cover { get; private set; }

    /// <param name="here">Someone has headphones on that this app looks after.</param>
    public void Listen(Taste want, bool here)
    {
        _want = want;
        _line?.Hurry();
        if ((want.On && here) == (_run != null)) return;
        var run = _run = want.On && here ? new object() : null;
        _look.Set();
        if (run == null) return;
        var before = _thread;
        _thread = new Thread(() => { before?.Join(); Run(run); }) { IsBackground = true, Name = "song" };
        _thread.Start();
    }

    /// <summary>Gives the app its own sound back and waits until that is done.</summary>
    public void Stop() { _run = null; _look.Set(); _thread?.Join(3000); }

    /// <summary>Hold to compare: the song as the app plays it.</summary>
    public bool Plain { get => _plain; set { _plain = value; _line?.Hurry(); } }

    /// <summary>The person's own curve for this song, or null for the automatic one again.</summary>
    public void Draw(float[]? hand)
    {
        if (_line is not { } l || hand != null && hand.Length != Song.Bands) return;
        l.Song.Hand = hand?.Select(v => Math.Clamp(v, -6, 6)).ToArray();
        l.Hurry();
        if (_songs is { } all && _key != "") lock (all) all[_key] = l.Song.Keep(Today);
    }

    /// <summary>What the window shows.</summary>
    public string Json(Taste want)
    {
        var l = _line;
        return JsonSerializer.Serialize(new { type = "song", want, app = Nice(_app), title = _title, artist = _artist, on = l is { Sure: true }, why = _why, known = _known,
            seconds = l?.Song.Seconds ?? 0, hand = l?.Song.Hand != null, curve = l?.Curve ?? new float[Song.Bands], gain = l?.Gain ?? 0, loud = l?.Song.Loud ?? 0, now = l?.Song.Now ?? new float[Song.Bands], count = _songs?.Count ?? 0, fault = l?.Fault }, App.Json);
    }

    private static string Nice(string app) => app.ToLowerInvariant() switch { "" => "", "msedge" => "Edge", "vlc" => "VLC", var a => char.ToUpperInvariant(a[0]) + (a == app ? a[1..] : app[1..]) };
    private static int Today => (int)(DateTime.UtcNow - DateTime.UnixEpoch).TotalDays;

    private void Run(object run)
    {
        _songs ??= Load();
        if (!_guarded) { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--guard {Environment.ProcessId}") { UseShellExecute = false })?.Dispose(); _guarded = true; }
        Manager? all = null;
        long next = 0;
        bool call = false;
        while (_run == run)
        {
            try
            {
                all ??= Wait(Manager.RequestAsync());
                long now = Environment.TickCount64;
                if (now >= next) { call = Only == null && Audio.InCall(); next = now + 2000; } // two people talking don't need tuning, and the buds go to phone quality anyway
                Follow(call ? null : all == null ? null : Pick(all), call);
            }
            catch (Exception e) when (e is COMException or InvalidCastException or InvalidComObjectException or TimeoutException or UnauthorizedAccessException) { Drop(); all = null; _look.WaitOne(700); }
            if (!_look.WaitOne(300) || _run != run || _line is not { Sure: false, Alive: true } line) continue;
            try { Quiet(line); } catch (Exception e) when (e is COMException or InvalidCastException) { } // it starts again after a pause: no time to lose
        }
        try { Drop(); } catch (COMException) { }
        Save();
    }

    /// <summary>The player to follow: the one it already follows while that plays, else whichever plays.</summary>
    private Media? Pick(Manager all)
    {
        var there = all.GetSessions().ToList();
        if (Only != null) return there.Find(m => Fits(m.SourceAppUserModelId, Only[0], ""));
        var usual = all.GetCurrentSession();
        var live = there.Find(m => Plays(m) && Fits(m.SourceAppUserModelId, _app, "")) ?? (Plays(usual) ? usual : there.Find(Plays));
        long now = Environment.TickCount64;
        if (live != null) _played = now;
        return live ?? (now - _played < 60_000 ? there.Find(m => Fits(m.SourceAppUserModelId, _app, "")) : null); // a pause; after a minute the app gets its sound back
    }

    private static bool Plays(Media? m) => m?.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

    /// <summary>Windows names players in its own way. "Chrome" and "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify" name the program; others only their package.</summary>
    public static bool Fits(string media, string app, string path) =>
        app.Length > 2 && media.Contains(app, StringComparison.OrdinalIgnoreCase) || media.Contains('!') && path.Contains(media.Split('_', '!')[0] + "_", StringComparison.OrdinalIgnoreCase);

    private void Follow(Media? media, bool call)
    {
        var output = Audio.Output(Where);
        var there = output == null ? [] : Audio.Sources(output);
        Audio.Source? who = null;
        if (Only != null) who = there.Find(s => s.App == Only[0]);
        else if (media != null)
        {
            var fit = there.FindAll(s => Fits(media.SourceAppUserModelId, s.App, s.Id));
            if (fit.Count == 0) fit = there.FindAll(s => s.Active) is var busy && busy.DistinctBy(s => s.App).Count() == 1 ? busy : []; // Firefox goes by a number
            who = fit.Find(s => s.Pid == _line?.Pid) ?? fit.Find(s => s.Active) ?? fit.FirstOrDefault();
        }
        if (who != null && who.App == _shun && Environment.TickCount64 < _shunned) who = null;
        else { _shun = ""; _why = call ? "call" : ""; }

        if (_line is { Fault: not null } && ++_faults > 3) { Shun("broken"); return; }
        if (_line is { } old && (who == null || !old.Alive || old.Pid != who.Pid || old.Output != Audio.Which(output!))) Drop();
        if (who == null) { if (_why is "" or "call") _app = ""; return; }
        _app = who.App;
        Tell(media);
        if (_line is not { } line) _line = line = new Line(this, output!, who, Known());
        line.Slider = MathF.Max(Audio.Slider(who), .001f);
        line.Level = Audio.Volume(output!);
        line.Trim();
        if (line.Silent > 5 && Audio.Sounds(who)) { Shun("deaf"); return; } // it does play, but nothing of it can be heard here
        Quiet(line);
    }

    /// <summary>The app's own sound has to be gone before ours is let through, or a whisper of it would come out as a shout.</summary>
    private void Quiet(Line line)
    {
        if (line.Sure || !line.Ready) return;                             // until ours can play, the app's own sound stays
        for (int i = 0; i < 5 && Audio.Hold(_app); i++) Thread.Sleep(25);
        line.Leaks = line.Loud ? line.Leaks + 1 : 0;
        line.Loud = false;
        if (line.Leaks <= 8) { line.Sure = true; return; }
        Shun("shut");                                                     // some of its sound can't be turned down
    }

    /// <summary>Leaves an app alone for half a minute, with its own sound.</summary>
    private void Shun(string why)
    {
        (_shun, _shunned, _why, _faults) = (_app, Environment.TickCount64 + 30_000, why, 0);
        Drop();
    }

    /// <summary>Notices the next song. The player says which it is; nobody else is asked.</summary>
    private void Tell(Media? media)
    {
        if (_past is { } p) { Remember(p.Key, p.Song); _past = null; }
        var m = media == null ? null : Wait(media.TryGetMediaPropertiesAsync());
        if (media != null && m == null) return;
        string title = m?.Title ?? "", artist = m?.Artist is { Length: > 0 } a ? a : m?.AlbumArtist ?? "";
        string key = title == "" ? "" : $"{_app}|{artist}|{title}".ToLowerInvariant();
        if (key != _key)
        {
            if (_line is { } l) { _past = (_key, l.Song); _key = key; l.Song = Known(); l.Hurry(); }
            _key = key;
            (_title, _artist, Cover) = (title, artist, null);
        }
        if (Cover == null && m?.Thumbnail is { } picture)
            try
            {
                using var s = Wait(picture.OpenReadAsync())!.AsStreamForRead();
                using var all = new MemoryStream();
                s.CopyTo(all);
                if (all.Length is > 0 and < 4_000_000) Cover = "data:;base64," + Convert.ToBase64String(all.ToArray());
            }
            catch (Exception e) when (e is IOException or COMException or NullReferenceException) { } // players add it a moment later
    }

    private Song Known()
    {
        Heard? was = null;
        float usual = -14;
        if (_songs is { } all) lock (all)
        {
            all.TryGetValue(_key, out was);
            if (all.Where(s => s.Key.StartsWith(_app + "|", StringComparison.OrdinalIgnoreCase)).Select(s => s.Value.Loud).TakeLast(20).ToList() is { Count: > 4 } more) usual = more.Average();
        }
        _known = was != null;
        return new Song(was, usual);
    }

    private void Remember(string key, Song song)
    {
        if (key == "" || _songs is not { } all || song.Seconds < 15 && song.Hand == null) return;
        lock (all) { all.Remove(key); all[key] = song.Keep(Today); }
        Save();
    }

    private void Drop()
    {
        if (_line is not { } l) return;
        if (l.Song.Seconds > 5) _faults = 0;
        _line = null;
        l.Leave = true;
        Thread.Sleep(35);                                                 // what is already on its way plays out, so the two are never heard at once
        Audio.Free();
        l.Stop();
        Remember(_key, l.Song);
        if (_past is { } p) { Remember(p.Key, p.Song); _past = null; }
    }

    /// <summary>earmark --guard: waits for the app to end, however that happens, and then makes sure no player is left silent.</summary>
    public static int Guard(int pid)
    {
        try { using var p = Process.GetProcessById(pid); p.WaitForExit(); } catch (ArgumentException) { }
        Audio.Free();
        return 0;
    }

    private Dictionary<string, Heard> Load()
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, Heard>>(File.ReadAllText(file), App.Json)?.Where(s => s.Value is { Levels.Length: Song.Bands } h && h.Levels.All(float.IsFinite) && h.Hand is null or { Length: Song.Bands }).ToDictionary() ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    private void Save()
    {
        if (_songs is not { } all) return;
        try
        {
            string text;
            lock (all) { foreach (var old in all.Where(s => s.Value.Hand == null).OrderBy(s => s.Value.Day).Take(all.Count - 3000).ToList()) all.Remove(old.Key); text = JsonSerializer.Serialize(all, App.Json); }
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file + ".new", text);
            File.Move(file + ".new", file, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // it only has to listen again
    }

    private static T? Wait<T>(Windows.Foundation.IAsyncOperation<T> op) where T : class { var t = op.AsTask(); return t.Wait(2000) ? t.Result : null; }

    /// <summary>One player's sound on its way to one output, on a thread of its own that never waits for anything else.</summary>
    private sealed class Line
    {
        private const float Leak = 2.2e-5f;                               // louder than anything that was turned down can be
        private readonly Desk _desk = new();
        private readonly Thread _thread;
        private readonly Tuner _of;
        private IAudioClockAdjustment? _clock;
        private volatile bool _stop, _hurry;
        private float _fill = Cushion;
        private int _cushion = Cushion;
        private const int Cushion = 1200;                                 // 25 ms, and more if that turns out to be too little

        public readonly uint Pid;
        public readonly string Output;
        public volatile bool Alive = true, Ready, Sure, Loud, Leave;
        public volatile string? Fault;
        public int Leaks;
        public volatile Song Song;
        public volatile float Slider = 1, Level, Silent;                  // Silent: for how many seconds it has heard nothing
        public volatile float[] Curve = new float[Song.Bands];
        public volatile float Gain;

        public Line(Tuner of, IMMDevice output, Audio.Source who, Song song)
        {
            (_of, Pid, Output, Song) = (of, who.Pid, Audio.Which(output), song);
            _thread = new Thread(() => Work(output)) { IsBackground = true, Name = "sound", Priority = ThreadPriority.Highest };
            _thread.Start();
        }

        public void Stop() { _stop = true; _thread.Join(1000); }
        public void Hurry() => _hurry = true;

        /// <summary>Two clocks never agree. This keeps the wait between them the same length, by a few millionths.</summary>
        public void Trim() { try { _clock?.SetSampleRate(Song.Rate * (1 + Math.Clamp((_fill - _cushion) * 5e-7f, -3e-4f, 3e-4f))); } catch (Exception e) when (e is COMException or InvalidComObjectException) { } }

        private void Work(IMMDevice output)
        {
            using var ready = new AutoResetEvent(false);
            IAudioClient? hear = null, play = null;
            int task = 0;
            nint first = AvSetMmThreadCharacteristics("Pro Audio", ref task);
            try
            {
                (hear, var capture) = Audio.Take(Pid, ready);
                (play, var render, _clock) = Audio.Play(output);
                play.GetBufferSize(out int room);
                hear.Start();
                Ready = true;
                _of._look.Set();
                var x = new float[960];
                bool playing = false;
                int quiet = 0, since = 0, e;
                float fade = 0;
                long quick = 0;
                while (!_stop)
                {
                    ready.WaitOne(200);
                    while ((e = capture.GetBuffer(out var data, out int n, out int flags, out _, out _)) == 0 && n > 0)
                    {
                        if (x.Length != 2 * n) x = new float[2 * n];
                        if ((flags & 2) == 0) Marshal.Copy(data, x, 0, 2 * n); else Array.Clear(x);
                        capture.ReleaseBuffer(n);

                        float top = 0;
                        foreach (var v in x) top = MathF.Max(top, MathF.Abs(v));
                        quiet = top > 0 ? 0 : quiet + n;
                        Silent = quiet / (float)Song.Rate;
                        if (quiet > .3f * Song.Rate) Sure = false;        // it may come back on another output, or as a new session
                        if (top > Leak) { Sure = false; Loud = true; }
                        if (!Sure && top > 0) _of._look.Set();
                        if (quiet > 3 * Song.Rate && playing) { play.Stop(); play.Reset(); playing = false; } // lets the buds go to another device
                        if (!Sure && !playing) continue;

                        if (Sure || quiet > 0)
                        {
                            float up = 1 / (Audio.Held * Slider);         // as the app made it, whatever its own slider says
                            foreach (ref var v in x.AsSpan()) v *= up;
                            var song = Song;
                            song.Hear(x);
                            bool hurry = _hurry;
                            long now = Environment.TickCount64;
                            if (hurry) { _hurry = false; quick = now + 800; }
                            if (hurry || (since += n) > .1f * Song.Rate) { since = 0; Decide(song, now < quick); }
                            _desk.Run(x);
                            float down = Slider;
                            for (int i = 0; i < x.Length; i++) { x[i] *= down * fade; if ((i & 1) == 1) fade = Math.Clamp(fade + (Leave ? -.004f : .001f), 0, 1); }
                        }
                        else { Array.Clear(x); fade = 0; }

                        play.GetCurrentPadding(out int pad);
                        if (!playing || pad == 0)
                        {
                            if (playing) _cushion = Math.Min(_cushion + 480, 2880); // this PC needs more time
                            render.GetBuffer(_cushion, out _);
                            render.ReleaseBuffer(_cushion, 2);            // 2: silence
                            _fill = pad = _cushion;
                            if (!playing) play.Start();
                            playing = true;
                        }
                        _fill += .003f * (pad - _fill);
                        if (pad + n > room) continue;
                        render.GetBuffer(n, out var to);
                        Marshal.Copy(x, 0, to, 2 * n);
                        render.ReleaseBuffer(n, 0);
                    }
                    if (e < 0) Marshal.ThrowExceptionForHR(e);
                }
            }
            catch (Exception e) when (e is COMException or InvalidCastException or UnauthorizedAccessException) { Fault = e.Message; } // the output went away; the next look finds the new one
            finally
            {
                Alive = false;
                try { hear?.Stop(); play?.Stop(); } catch (COMException) { }
                if (first != 0) AvRevertMmThreadCharacteristics(first);
                _of._look.Set();
            }
        }

        private void Decide(Song song, bool quick)
        {
            var want = _of._want;
            song.Peak = MathF.Max(song.Peak, 20 * MathF.Log10(_desk.TakePeak() + 1e-6f));
            var fit = song.Hand ?? song.Fit(want.Much / 100f);
            var low = want.Low ? Song.Low(Level) : new float[Song.Bands];
            Gain = song.Gain(want.Volume, song.Lift(fit));
            Curve = fit;
            bool plain = _of._plain;
            _desk.Curve = plain ? new float[Song.Bands] : [.. fit.Zip(low, (a, b) => a + b)];
            _desk.Gain = plain ? 0 : Gain;
            _desk.Pace = quick ? 40 : song.Seconds < 3 ? 12 : 1.5f;       // nobody should hear it work
        }

        [DllImport("avrt.dll", CharSet = CharSet.Unicode)] private static extern nint AvSetMmThreadCharacteristics(string task, ref int index);
        [DllImport("avrt.dll")] private static extern bool AvRevertMmThreadCharacteristics(nint handle);
    }
}
