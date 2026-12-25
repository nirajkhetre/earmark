using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace Earmark;

/// <summary>While App is in front the buds use these settings. Null leaves that setting alone. Eq is a name, because the buds renumber curves.</summary>
public sealed record Rule(string App, string? Noise, string? Eq, bool? Game);
/// <param name="Popups">loud, silent or off.</param>
/// <param name="Talk">Switch to transparency while someone near the PC is speaking.</param>
/// <param name="Hush">Pause the music when the headphones it plays in are gone.</param>
public sealed record Settings(List<Rule> Rules, string? Finish = null, string Popups = "loud", List<Tap>? Taps = null, bool Talk = false, List<Habit>? Habits = null, Dictionary<string, bool>? Looks = null, Taste? Song = null, Dictionary<string, bool>? Plugs = null, bool Hush = true, Dictionary<string, Fitted>? Pairs = null);

/// <summary>Something chosen by hand in one app, and in how many visits in a row. What: noise, eq or game.</summary>
public sealed record Habit(string App, string What, string Value, int Times, bool Asked = false)
{
    /// <param name="before">The habit as it was when this visit to the app began, so changing your mind counts once.</param>
    public static Habit Next(Habit? before, string app, string what, string value) =>
        before?.Value == value ? before with { Times = before.Times + 1 } : new(app, what, value, 1);
}

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        switch (args.FirstOrDefault())
        {
            case "--check": return Check.Protocol();
            case "--listen": return Check.Listen();
            case "--hear": return Check.Hear(args[1..]);
            case "--together": return Check.Both(args[1..]);
            case "--song": return Check.Songs(args[1..]);
            case "--guard": return Tuner.Guard(int.Parse(args[1]));
            case "--try": return Check.Live().GetAwaiter().GetResult();
            case "--demo":
                ApplicationConfiguration.Initialize();
                Application.Run(new Demo(args[1..]));
                return 0;
        }
        using var open = new EventWaitHandle(false, EventResetMode.AutoReset, "earmark-open");
        using var one = new Mutex(true, "earmark-one-copy", out bool first);
        if (!first)
        {
            AllowSetForegroundWindow(-1); // opened again while it sits in the tray: the running copy comes to the front
            if (args.Length == 0) open.Set();
            return 0;
        }
        ApplicationConfiguration.Initialize();
        try { CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show("earmark draws its window with Microsoft Edge WebView2, which is missing on this PC.\n\nInstall the Evergreen Runtime from\nhttps://developer.microsoft.com/microsoft-edge/webview2\nand open earmark again.", "earmark", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
        }
        Application.Run(new App(args is ["--shot", _, ..] ? args[1..] : null, args is ["--tray"], open));
        return 0;
    }

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int pid);
}

public sealed class App : ApplicationContext
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "earmark");
    private static readonly string File_ = Path.Combine(Home, "settings.json");
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly Buds _buds = new();
    private readonly NotifyIcon _tray;
    private readonly Control _ui = new(); // marshals calls onto the UI thread
    private readonly Hotkey _hotkey;
    private readonly System.Windows.Forms.Timer _settle = new() { Interval = 1200 };
    private readonly WinEvent _onFront; // held so the delegate outlives the hook
    private readonly string[]? _shot;
    private Settings _settings = Load();
    private Window? _window;
    private Rule? _active;
    private (string? Noise, string? Eq, bool Game) _before;
    private Popup? _popup;
    private readonly Moments _moments = new();
    private string? _ruled; // the app whose rule just ran, until that has been told
    private bool _settling, _here;
    private readonly Voice _voice;
    private string? _calm; // the noise mode to go back to when nobody is speaking any more
    private bool _heard;   // someone spoke and that just changed the noise mode, until it has been told
    private (int Dev, int Act, long At) _touch;
    private readonly System.Windows.Forms.Timer _habit = new() { Interval = 4000 }; // someone stepping through the levels hasn't chosen yet
    private readonly HashSet<string> _chose = [];
    private readonly Dictionary<string, Habit?> _visit = [];
    private string? _front; // the app the person is in; earmark itself doesn't count
    private Habit? _offer;
    private readonly Tuner _song = new(Path.Combine(Home, "songs.json"));
    private readonly System.Windows.Forms.Timer _beat = new() { Interval = 80 }; // runs only while the window shows the music
    private string? _cover;
    private int _beats;
    private string? _watch;     // what the window shows: song, fit or both
    private readonly Together _both;
    private Trial? _trial;      // a listening test that is going on
    private int _side;          // and which of the two they are hearing
    private (string Name, Fitted? Set, string? Model, float[] Curve) _even = ("", null, null, new float[Song.Bands]);

    public App(string[]? shot, bool tray, WaitHandle open)
    {
        _shot = shot;
        _ = _ui.Handle;
        State.Looks = _settings.Looks ?? [];
        Audio.Said = _settings.Plugs ?? [];
        _tray = new NotifyIcon { Icon = Mark(SystemInformation.SmallIconSize), Text = "earmark: nothing connected yet", Visible = shot == null, ContextMenuStrip = Menu() };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Show(); };
        _buds.Changed += () => { var json = _buds.State.Json(); _ui.BeginInvoke(() => Refresh(json)); };
        _buds.Tapped += (dev, act) => _ui.BeginInvoke(() => Touched(dev, act));
        _voice = new Voice(on => _ui.BeginInvoke(() => Heard(on)), why => _ui.BeginInvoke(() => Say(why)));
        _both = new Together(() => _ui.BeginInvoke(() => { Say("Only one pair is playing again."); Outs(); }));
        _habit.Tick += (_, _) => { _habit.Stop(); foreach (var what in _chose.ToList()) Learn(what); _chose.Clear(); };
        _beat.Tick += (_, _) => { if (Form.ActiveForm is Window || ++_beats % 6 == 0) Beat(); };
        if (_settings.Song is { On: true }) Task.Run(Audio.Free); // in case the PC went off in the middle of a song
        SystemEvents.SessionEnding += (_, _) => _song.Stop();
        _buds.Start();
        if (shot == null) Audio.Watch(() => { if (_settings.Hush) Tuner.Pause(); });

        _hotkey = new Hotkey(() => Do(() => _buds.Noise(_buds.State.Noise == "clear" ? "max" : "clear")));
        _settle.Tick += async (_, _) => { _settle.Stop(); await Settle(); };
        _onFront = (_, _, _, _, _, _, _) => { _settle.Stop(); _settle.Start(); };
        SetWinEventHook(3, 3, 0, _onFront, 0, 0, 0); // EVENT_SYSTEM_FOREGROUND
        ThreadPool.RegisterWaitForSingleObject(open, (_, _) => _ui.BeginInvoke(Show), null, -1, false);
        if (!tray) Show();
    }

    private void Refresh(string json)
    {
        _window?.Post($"{{\"type\":\"state\",\"state\":{json}}}");
        var s = _buds.State;
        if (s.Connected && !_here) { _active = null; _settle.Start(); } // the app may have been in front already
        _here = s.Connected;
        if (!_settling && s.Noise != "clear") _calm = null; // changed by hand in the meantime, and that wins
        _voice.Listen(_shot == null && _settings.Talk && s.Connected && (s.Wears ? s.Ears[1].Worn || s.Ears[2].Worn : s.Ears[1].Out || s.Ears[2].Out) && (_calm != null || Cancels(s.Noise)));
        Even();
        _song.Listen(_settings.Song ?? new(), Here);
        _tray.Text = s.Connected ? string.Join("  ", new[] { (s.Neck ? "Battery" : "Left", 1), ("Right", 2) }.Where(p => s.Ears[p.Item2].Level != null).Select(p => $"{p.Item1} {s.Ears[p.Item2].Level}%").DefaultIfEmpty("earmark: connected")) : "earmark: nothing connected";
        Tell(json);
    }

    /// <summary>Pops up what just happened, unless earmark's own window is in front and already showing it.</summary>
    private void Tell(string json)
    {
        if (_shot != null || _settling) return; // a rule changes several things in a row; they are told as one when it is done
        var news = _moments.Next(_buds.State, _ruled);
        foreach (var n in news.Where(n => !_buds.State.Any && n.App == null && n.Kind is "noise" or "eq" or "game" && _front != null)) { _chose.Add(n.Kind); _habit.Stop(); _habit.Start(); }
        if (_heard) news = [.. news.Select(n => n.Kind == "noise" ? n with { Kind = "talk", App = null } : n)];
        _ruled = null;
        _heard = false;
        Pop(json, news);
    }

    private void Pop(string json, List<Moment> news)
    {
        if (_shot != null || _settings.Popups == "off") return;
        if (!Popup.Welcome()) news.Clear();
        if (Form.ActiveForm is Window) news.RemoveAll(n => n.Kind != "mic"); // the window shows everything else itself
        if (Talks || _buds.Linked && news.Count > 0) _popup ??= NewPopup(); // loads while the buds are still answering, so the first pop-up is instant
        _popup?.Tell(json, news, _settings.Finish, Loud);
        if (!_buds.Linked && _popup is { Visible: false }) Drop();
    }

    private Popup NewPopup() => new(Show, Keep, () => { if (!Talks) Drop(); });
    /// <summary>They have more to tell than that they are here.</summary>
    private bool Talks => _buds.Linked && !_buds.State.Bare;

    /// <summary>Silent while the sound comes from another device: a chime from here would pull the buds away from it.</summary>
    private bool Loud => _settings.Popups == "loud" && _buds.State.On is not { ThisPc: false };

    /// <summary>Without buds there is nothing to tell, so the pop-up's browser goes away.</summary>
    private void Drop() { _popup?.Dispose(); _popup = null; }

    private void Show()
    {
        if (_window is { IsDisposed: false }) { _window.WindowState = FormWindowState.Normal; _window.Activate(); return; }
        _window = new Window(Handle, _shot);
        _window.FormClosed += (_, _) => { _beat.Stop(); _song.Plain = false; _trial = null; Even(); };
        _window.Show();
    }

    private ContextMenuStrip Menu()
    {
        var m = new ContextMenuStrip();
        m.Items.Add("Open earmark", null, (_, _) => Show());
        m.Items.Add(new ToolStripSeparator());
        foreach (var (label, mode) in new[] { ("Noise cancelling", "max"), ("Transparency", "clear"), ("Off", "off") })
            m.Items.Add(new ToolStripMenuItem(label, null, (_, _) => Do(() => _buds.Noise(mode))) { Tag = mode });
        m.Items.Add(new ToolStripSeparator());
        var login = new ToolStripMenuItem("Start with Windows") { CheckOnClick = true };
        login.Click += (_, _) =>
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (login.Checked) k.SetValue("earmark", $"\"{Environment.ProcessPath}\" --tray"); else k.DeleteValue("earmark", false);
        };
        m.Items.Add(login);
        m.Items.Add("Quit", null, async (_, _) => { _tray.Visible = false; Drop(); _settling = true; _beat.Stop(); _song.Stop(); if (_calm is { } calm) await _buds.Noise(calm); await Undo(); _hotkey.DestroyHandle(); _buds.Dispose(); ExitThread(); });
        m.Opening += (_, _) =>
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            login.Checked = k?.GetValue("earmark") != null;
            var now = Cancels(_buds.State.Noise) ? "max" : _buds.State.Noise;
            foreach (var i in m.Items.OfType<ToolStripMenuItem>().Where(i => i.Tag != null)) { i.Checked = (string)i.Tag! == now; i.Enabled = _buds.State.Connected && _buds.State.Bit((string)i.Tag!) != null; }
        };
        return m;
    }

    /// <summary>A touch on a bud, which may be set to do something on this PC.</summary>
    private void Touched(int dev, int act)
    {
        long now = Environment.TickCount64;
        if (_touch.Dev == dev && _touch.Act == act && now - _touch.At < 700) return; // the buds can report one double tap twice
        _touch = (dev, act, now);
        if (_settings.Taps?.Find(t => t.Dev == dev && t.Act == act) is not { } tap) return;
        try { if (Pc.Run(tap) is { } m) Pop(_buds.State.Json(), [m]); }
        catch (Exception e) when (e is COMException or System.ComponentModel.Win32Exception or InvalidCastException) { Say("Windows wouldn't do that: " + e.Message); }
    }

    /// <summary>Someone near the PC started speaking, or has been quiet for a while.</summary>
    private async void Heard(bool on)
    {
        if (_settling || !_buds.State.Connected) return;
        var back = _calm;
        if (on ? !Cancels(_buds.State.Noise) : back == null) return;
        _calm = on ? _buds.State.Noise : null;
        _settling = true;
        try { await _buds.Noise(on ? "clear" : back!); }
        finally { _settling = false; _heard = on; _ruled = ""; Refresh(_buds.State.Json()); }
    }

    private static bool Cancels(string? noise) => noise is "low" or "mid" or "max" or "smart" or "adaptive";

    /// <summary>Counts what was just chosen by hand in this app, and the third visit in a row offers to remember it. Asks once, never again.</summary>
    private void Learn(string what)
    {
        var value = what switch { "noise" => _buds.State.Noise, "eq" => _buds.State.EqName, _ => Game() ? "on" : "off" };
        if (_front is not { } app || value == null) return;
        var rule = _settings.Rules.Find(r => r.App.Equals(app, StringComparison.OrdinalIgnoreCase));
        if (value == what switch { "noise" => rule?.Noise, "eq" => rule?.Eq, _ => rule?.Game switch { true => "on", false => "off", _ => null } }) return;
        var rest = (_settings.Habits ?? []).ToList();
        var old = rest.Find(h => h.App == app && h.What == what);
        if (!_visit.TryGetValue(what, out var before)) _visit[what] = before = old;
        var now = Habit.Next(before, app, what, value);
        bool ask = now is { Times: >= 3, Asked: false } && _settings.Popups != "off" && Form.ActiveForm is not Window && Popup.Clickable();
        if (old != null) rest.Remove(old);
        Save(_settings with { Habits = [.. rest, now with { Asked = now.Asked || ask }] });
        if (!ask) return;
        _offer = now;
        Pop(_buds.State.Json(), [new("ask", Name: value, App: app, Also: [what])]);
    }

    /// <summary>They said yes: the habit becomes a rule.</summary>
    private void Keep()
    {
        if (_offer is not { } h) return;
        _offer = null;
        int at = _settings.Rules.FindIndex(r => r.App.Equals(h.App, StringComparison.OrdinalIgnoreCase));
        var was = at < 0 ? new Rule(h.App, null, null, null) : _settings.Rules[at];
        var made = h.What switch { "noise" => was with { Noise = h.Value }, "eq" => was with { Eq = h.Value }, _ => was with { Game = h.Value == "on" } };
        Save(_settings with { Rules = at < 0 ? [.. _settings.Rules, made] : [.. _settings.Rules.Select((r, i) => i == at ? made : r)] });
        SendRules();
        _settle.Start();
        Pop(_buds.State.Json(), [new("kept", App: h.App)]);
    }

    private void Say(string text) { if (text != "") _window?.Post(JsonSerializer.Serialize(new { type = "said", text })); }

    private async void Do(Func<Task<string?>> action)
    {
        string? said;
        try { said = await action(); }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or FormatException or JsonException) { said = "That request didn't make sense."; }
        if (said != null) Say(said);
        Refresh(_buds.State.Json()); // puts a refused control back where the buds really are
    }

    /// <summary>One request from the window.</summary>
    private void Handle(string message)
    {
        using var doc = JsonDocument.Parse(message);
        var m = doc.RootElement.Clone();
        int I(string k) => m.GetProperty(k).GetInt32();
        bool B(string k) => m.GetProperty(k).GetBoolean();
        switch (m.GetProperty("op").GetString())
        {
            case "hello":
                Refresh(_buds.State.Json());
                SendRules();
                break;
            case "noise": Do(() => _buds.Noise(m.GetProperty("mode").GetString()!)); break;
            case "ambient": Do(() => _buds.Ambient(I("level"), B("voices"))); break;
            case "cycle": Do(() => _buds.HoldCycle(I("mask"), I("dev"), I("act"))); break;
            case "switch": Do(() => _buds.Switch(I("id"), B("on"))); break;
            case "eq": Do(() => _buds.SelectEq(I("id"))); break;
            case "curve": Do(() => _buds.SaveEq(m.GetProperty("preset").Deserialize<Preset>(Json)!)); break;
            case "forget": Do(() => _buds.DeleteEq(I("id"))); break;
            case "space": Do(() => _buds.Spatial(m.GetProperty("name").GetString()!)); break;
            case "bass": Do(() => _buds.BassLevel(I("level"))); break;
            case "gameSound": Do(() => _buds.GameSound(I("kind"))); break;
            case "prompt": Do(() => _buds.PromptVolume(I("level"))); break;
            case "gesture": // back to something the buds do by themselves
                SetTap(I("dev"), I("act"), null);
                Do(() => _buds.SetGesture(I("dev"), I("act"), I("fn")));
                break;
            case "tap":
                SetTap(I("dev"), I("act"), m.GetProperty("tap").Deserialize<Tap>(Json));
                Do(() => _buds.SetGesture(I("dev"), I("act"), Buds.Hush)); // or the buds would do their own thing as well
                break;
            case "programs": Task.Run(() => { var all = Pc.Apps(); _ui.BeginInvoke(() => _window?.Post(JsonSerializer.Serialize(new { type = "programs", programs = all }, Json))); }); break;
            case "prefer": Do(() => _buds.Prefer(m.GetProperty("id").GetString()!)); break;
            case "link": Do(() => _buds.Link(m.GetProperty("id").GetString()!, B("on"))); break;
            case "connect": Task.Run(() => { bool ok = Audio.Connect(_buds.State.Any ? _buds.State.Name : null); _ui.BeginInvoke(() => Say(ok ? _buds.State.Over ? "Looking for them. Are they switched on?" : "Looking for them. Is the case open?" : "Pair them with this PC first, in Windows Bluetooth settings.")); }); break;
            case "talk":
                Save(_settings with { Talk = B("on") });
                if (!_settings.Talk) Heard(false);
                Refresh(_buds.State.Json());
                break;
            case "hush": Save(_settings with { Hush = B("on") }); break;
            case "ring": Do(() => _buds.Ring(B("on"))); break;
            case "rules":
                Save(_settings with { Rules = m.GetProperty("rules").Deserialize<List<Rule>>(Json)! });
                _settle.Start();
                break;
            case "look":
                State.Looks = new(State.Looks) { [_buds.State.Name] = B("over") };
                Save(_settings with { Looks = State.Looks });
                Refresh(_buds.State.Json());
                break;
            case "plug": // whether what Windows plays to right now is a pair of headphones
                if (Audio.Plugged() is not { } plug) break;
                Audio.Said = new(Audio.Said) { [plug.Key] = B("on") };
                Save(_settings with { Plugs = Audio.Said });
                break;
            case "finish": Save(_settings with { Finish = m.GetProperty("name").GetString() }); break;
            case "popups":
                Save(_settings with { Popups = m.GetProperty("mode").GetString()! });
                if (_settings.Popups == "off") { Drop(); break; }
                if (!_buds.Linked) break;
                _popup ??= NewPopup();
                _popup.Tell(_buds.State.Json(), [new("link", _buds.State.Ears[1].Out == _buds.State.Ears[2].Out ? 2 : _buds.State.Ears[1].Out ? 0 : 1)], _settings.Finish, Loud); // a taste of it
                break;
            case "apps": SendRules(); break;
            case "song":
                var want = m.GetProperty("want").Deserialize<Taste>(Json)!;
                Save(_settings with { Song = want with { Much = Math.Clamp(want.Much, 0, 100) } });
                _song.Listen(_settings.Song!, Here);
                Beat();
                break;
            case "pair": Pair(m); break;
            case "both": // null: only one pair again
                if (m.GetProperty("id").GetString() is { } to) _both.Start(to); else _both.Stop();
                Outs();
                break;
            case "theirs": Audio.Share(m.GetProperty("id").GetString()!, I("level") / 100f); break;
            case "watch":
                _cover = null;
                _watch = m.GetProperty("what").GetString();
                if (_watch != "fit" && _trial != null) { _trial = null; Even(); }
                if (_watch == "both") Outs();
                _beat.Enabled = _watch != null;
                if (_beat.Enabled) Beat();
                break;
            case "plain": _song.Plain = B("on"); break;
            case "draw": _song.Draw(m.GetProperty("gains").Deserialize<float[]>()); break;
        }
    }

    private bool Here => Tuner.Testing || _shot == null && _buds.State.Connected;

    /// <summary>Tells the window what is playing and what is being done to it.</summary>
    private void Beat()
    {
        if (_watch == "both")
        {
            if (_beats % 12 == 0) Outs();
            _window?.Post(JsonSerializer.Serialize(new { type = "level", now = _both.Now }, Json));
            return;
        }
        var cover = _song.Cover ?? "";
        if (cover != _cover) { _cover = cover; _window?.Post(JsonSerializer.Serialize(new { type = "cover", url = cover }, Json)); }
        _window?.Post(_song.Json(_settings.Song ?? new()));
    }

    /// <summary>Tells the window what else this PC can play to.</summary>
    private void Outs() => Task.Run(() =>
    {
        try
        {
            var all = Audio.Others().Select(o => new { id = o.Id, name = o.Name, worn = o.Worn, level = (int)MathF.Round(Audio.Share(o.Id) * 100) }).ToList();
            _ui.BeginInvoke(() => _window?.Post(JsonSerializer.Serialize(new { type = "both", to = _both.To, all }, Json)));
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { } // something was unplugged just now; it asks again in a second
    });

    /// <summary>Evens out the pair that is here: as the listening test found, as the measured headphones someone chose, or by its name.</summary>
    private void Even()
    {
        if (_settings.Song is not { On: true } && _window is not { IsDisposed: false }) return;
        var s = _buds.State;
        var set = _settings.Pairs?.GetValueOrDefault(s.Name);
        if (s.Name != _even.Name || !s.Connected && !Tuner.Testing) _trial = null;
        if (s.Name != _even.Name || set != _even.Set)
        {
            var model = set?.Model ?? Measured.Match(s.Name);
            _even = (s.Name, set, model, set?.Own ?? Measured.Curve(model) ?? new float[Song.Bands]);
        }
        _song.Even(_trial?.Side(_side) ?? (set?.Off == true ? new float[Song.Bands] : _even.Curve), _trial != null);
        _window?.Post(JsonSerializer.Serialize(new { type = "pair", model = _even.Model, auto = set?.Model == null, own = set?.Own != null, off = set?.Off == true, curve = _even.Curve, test = _trial is { } t ? new { round = t.Round, of = Trial.Rounds, area = t.Area, side = _side } : null }, Json));
    }

    /// <summary>One request about the pair's own sound.</summary>
    private void Pair(JsonElement m)
    {
        void Set(Fitted? f)
        {
            var all = new Dictionary<string, Fitted>(_settings.Pairs ?? []);
            if (f == null) all.Remove(_even.Name); else all[_even.Name] = f;
            Save(_settings with { Pairs = all });
        }
        var now = _settings.Pairs?.GetValueOrDefault(_even.Name) ?? new();
        switch (m.GetProperty("do").GetString())
        {
            case "find": _window?.Post(JsonSerializer.Serialize(new { type = "found", names = Measured.Search(m.GetProperty("text").GetString()!) }, Json)); return;
            case "model" when Measured.Curve(m.GetProperty("name").GetString()) != null: Set(new(m.GetProperty("name").GetString())); break;
            case "off": Set(now with { Off = !m.GetProperty("on").GetBoolean() }); break;
            case "forget": Set(null); break;
            case "test": (_trial, _side) = (new Trial(_even.Curve), 0); break;
            case "hear": _side = m.GetProperty("side").GetInt32() == 1 ? 1 : 0; break;
            case "pick" when _trial is { } t:
                t.Pick(m.GetProperty("side").GetInt32());
                _side = 0;
                if (t.Done) { _trial = null; Set(now with { Own = [.. t.Curve.Select(v => MathF.Round(v, 1))], Off = false }); }
                break;
            case "stop": _trial = null; break;
        }
        Even();
    }

    private void SetTap(int dev, int act, Tap? tap)
    {
        var rest = (_settings.Taps ?? []).Where(t => t.Dev != dev || t.Act != act);
        Save(_settings with { Taps = tap == null ? [.. rest] : [.. rest, tap with { Dev = dev, Act = act }] });
        SendRules();
    }

    private void SendRules()
    {
        var open = System.Diagnostics.Process.GetProcesses().Where(p => p.MainWindowHandle != 0 && p.Id != Environment.ProcessId)
            .Select(p => p.ProcessName).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);
        _window?.Post(JsonSerializer.Serialize(new { type = "rules", rules = _settings.Rules, apps = open, finish = _settings.Finish, popups = _settings.Popups, taps = _settings.Taps ?? [], talk = _settings.Talk, hush = _settings.Hush }, Json));
    }

    private void Save(Settings s)
    {
        _settings = s;
        Directory.CreateDirectory(Home);
        File.WriteAllText(File_, JsonSerializer.Serialize(s, Json));
    }

    private static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_), Json) is { Rules: not null } s ? s : new([]); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new([]); }
    }

    /// <summary>Runs 1.2 s after the front app stops changing, so Alt+Tab doesn't flick the buds back and forth.</summary>
    private async Task Settle()
    {
        if (_settling || !_buds.State.Connected) return;
        GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
        if (pid == 0 || pid == Environment.ProcessId) return; // looking at earmark itself changes nothing
        string app;
        try { app = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; }
        catch (ArgumentException) { return; }
        if (_calm != null) { _settle.Start(); return; } // someone is speaking: rules wait until the room is shut out again
        if (app != _front && app != "explorer" && !app.EndsWith("Host")) { _front = app; _visit.Clear(); _chose.Clear(); _habit.Stop(); }
        else if (app != _front) _front = null; // the desktop and the Start menu aren't apps anyone sets the buds up for
        var rule = _settings.Rules.Find(r => r.App.Equals(app, StringComparison.OrdinalIgnoreCase));
        if (rule == _active) return;

        _settling = true;
        try
        {
            await Undo();
            _active = rule;
            if (rule == null) return;
            _before = (_buds.State.Noise, _buds.State.EqName, Game());
            if (rule.Noise != null) await _buds.Noise(rule.Noise);
            if (rule.Eq != null) await PickEq(rule.Eq);
            if (rule.Game is { } on) await _buds.Switch(_buds.State.Game, on);
        }
        finally { _settling = false; _ruled = rule?.App ?? ""; Refresh(_buds.State.Json()); }
    }

    /// <summary>Puts back what the active rule set, except anything the person has changed since.</summary>
    private async Task Undo()
    {
        if (_active is not { } was) return;
        _active = null;
        if (was.Noise != null && was.Noise == _buds.State.Noise && _before.Noise != null) await _buds.Noise(_before.Noise);
        if (was.Eq != null && was.Eq == _buds.State.EqName && _before.Eq != null) await PickEq(_before.Eq);
        if (was.Game != null && was.Game == Game()) await _buds.Switch(_buds.State.Game, _before.Game);
    }

    private bool Game() => _buds.State.Switches.GetValueOrDefault(_buds.State.Game);
    private async Task PickEq(string name)
    {
        int id = _buds.State.Custom.Find(c => c.Name == name)?.Id ?? Array.Find(_buds.State.Sounds, x => x.Name == name)?.Id ?? -1;
        if (id >= 0) await _buds.SelectEq(id);
    }

    /// <summary>The left bud, photographed from the app's own 3D model.</summary>
    public static Icon Mark(Size size) => new(Path.Combine(AppContext.BaseDirectory, "earmark.ico"), size);

    private delegate void WinEvent(nint hook, uint ev, nint hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint min, uint max, nint mod, WinEvent f, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
}

/// <summary>Ctrl+Alt+N flips between noise cancelling and transparency from any app.</summary>
internal sealed class Hotkey : NativeWindow
{
    private readonly Action _pressed;
    public Hotkey(Action pressed)
    {
        _pressed = pressed;
        CreateHandle(new CreateParams());
        RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.N); // Alt + Ctrl, no repeat
    }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x0312) _pressed(); base.WndProc(ref m); }
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint hwnd, int id, uint mods, uint key);
}

/// <summary>A frameless window around ui.html and its 3D stage. Closing it frees the browser; the tray icon keeps running.</summary>
internal sealed class Window : Form
{
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(0xEC, 0xEE, 0xEF) };
    private readonly Action<string> _handle;
    private readonly string[]? _shot;
    private bool _ready;

    public Window(Action<string> handle, string[]? shot)
    {
        _handle = handle;
        _shot = shot;
        Text = "earmark";
        Icon = App.Mark(SystemInformation.IconSize);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _web.DefaultBackgroundColor;
        ClientSize = new Size(1120 * DeviceDpi / 96, 720 * DeviceDpi / 96);
        Controls.Add(_web);
        Load += async (_, _) => await Open();
        Activated += (_, _) => Front(true);
        Deactivate += (_, _) => Front(false); // the scene settles and stops drawing until you come back
    }

    protected override bool ShowWithoutActivation => _shot != null;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, 4); // rounded corners and a shadow
    }

    private async Task Open()
    {
        await _web.EnsureCoreWebView2Async(await Web.Environment());
        var s = _web.CoreWebView2.Settings;
        s.IsNonClientRegionSupportEnabled = true; // lets the page's header drag the window
        s.AreDevToolsEnabled = s.AreDefaultContextMenusEnabled = s.IsStatusBarEnabled = s.IsZoomControlEnabled = false;
        _web.CoreWebView2.WebMessageReceived += (_, e) =>
        {
            if (!_ready) { _ready = true; Front(ActiveForm == this); } // the page listens before it says hello, which is earlier than NavigationCompleted
            var m = e.TryGetWebMessageAsString();
            if (m == "close") Close();
            else if (m == "min") WindowState = FormWindowState.Minimized;
            else _handle(m);
        };
        _web.CoreWebView2.NavigationCompleted += async (_, _) => { if (_shot != null) await Shoot(); };
        Web.Open(_web.CoreWebView2, "ui.html");
    }

    private void Front(bool on) { if (_shot == null) Post($"{{\"type\":\"front\",\"on\":{(on ? "true" : "false")}}}"); }

    public void Post(string json) { if (_ready && !IsDisposed) _web.CoreWebView2.PostWebMessageAsString(json); }

    /// <summary>--shot out.png [script]: saves a picture of the real window, then quits. For checking the look.</summary>
    private async Task Shoot()
    {
        await Task.Delay(5000);
        if (_shot!.Length > 1) { await _web.ExecuteScriptAsync(_shot[1]); await Task.Delay(3000); }
        using (var f = File.Create(_shot[0])) await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
        Application.Exit();
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int value, int size);
}
