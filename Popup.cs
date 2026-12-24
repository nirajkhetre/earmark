using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Earmark;

/// <summary>Something worth a pop-up. Side: 0 left, 1 right, 2 both, 3 the case; for "move" 0 is this PC and 1 another device. App: the rule that caused it ("" when a rule ended). Also: what else changed with it.</summary>
public sealed record Moment(string Kind, int Side = 2, string? Name = null, int[]? Gains = null, string? App = null, string[]? Also = null);

/// <summary>Compares every look at the buds with the one before it and says what just happened.</summary>
public sealed class Moments
{
    private sealed record Look(bool Here, Ear[] Ears, string? Noise, string? Eq, bool? Game, bool? Space, bool? Bass, Host? On, bool Bare = false);
    private Look _last = new(false, [], null, null, null, null, null, null);
    private readonly int?[] _level = new int?[3]; // kept while a level is unknown: the case only reports with a bud in it

    /// <param name="app">Set after an app rule ran, so everything it changed is told as one moment.</param>
    public List<Moment> Next(State s, string? app = null)
    {
        Look was = _last, now;
        int[]? gains;
        lock (s)
        {
            bool? On(int id) => s.Switches.TryGetValue(id, out var on) ? on : null;
            now = new(s.Connected, [s.Ears[1], s.Ears[2], s.Ears[3]], s.Noise, s.EqName, On(s.Game), On(0x1B), On(0x1D), s.On ?? was.On, s.Bare);
            gains = s.Custom.Find(c => c.Id == s.Eq)?.Gains;
        }
        _last = now;
        int?[] before = [.. _level];
        for (int k = 0; k < 3; k++) _level[k] = now.Ears[k].Level ?? _level[k];
        Ear l = now.Ears[0], r = now.Ears[1];

        if (!was.Here || now.Here && now.Bare != was.Bare) return now.Here ? [new("link", l.Out == r.Out ? 2 : l.Out ? 0 : 1)] : [];
        if (!now.Here) return !was.Bare && (was.Ears[0].Out || was.Ears[1].Out) ? [new("gone")] : []; // whoever pulls a plug knows it. Shutting the lid ends the link too, and "in the case" was already told

        var news = new List<Moment>();
        string? Move(int i) => was.Ears[i].Out && !now.Ears[i].Out ? "case" : now.Ears[i].Out && now.Ears[i].Worn != was.Ears[i].Worn ? (now.Ears[i].Worn ? "in" : "out") : null;
        string? left = Move(0), right = Move(1);
        if (left != null && left == right) news.Add(new(left));
        else { if (left != null) news.Add(new(left, 0)); if (right != null) news.Add(new(right, 1)); }

        // the sound now comes from another device; silence in between doesn't count as a move
        if (was.On != null && now.On != null && was.On.Id != now.On.Id) news.Add(new("move", now.On.ThisPc ? 0 : 1, now.On.Name));

        // full: once, when the last bud in the case gets there
        bool Full(int k) => now.Ears[k] is { Level: 100, Charging: true };
        bool Filled(int k) => Full(k) && before[k] < 100;
        if ((Filled(0) || Filled(1)) && (l.Out || Full(0)) && (r.Out || Full(1))) news.Add(new("full", !l.Out && !r.Out ? 2 : l.Out ? 1 : 0));
        if (Filled(2)) news.Add(new("full", 3));

        // low: at 20 and again at 10; the case once
        bool Low(int k) => now.Ears[k] is { Level: { } v, Charging: false } && ((before[k] > 20 && v <= 20) || (before[k] > 10 && v <= 10));
        if (Low(0) || Low(1)) news.Add(new("low", Low(0) && Low(1) ? 2 : Low(0) ? 0 : 1));
        if (now.Ears[2] is { Level: <= 20, Charging: false } && (before[2] ?? 100) > 20) news.Add(new("low", 3));

        var set = new List<Moment>();
        if (was.Game != null && now.Game != null && was.Game != now.Game) set.Add(new("game"));
        if (was.Noise != null && now.Noise != null && was.Noise != now.Noise) set.Add(new("noise"));
        if (was.Eq != null && now.Eq != null && was.Eq != now.Eq) set.Add(new("eq", Name: now.Eq, Gains: gains));
        if (was.Space != null && now.Space != null && was.Space != now.Space) set.Add(new("space"));
        if (was.Bass != null && now.Bass != null && was.Bass != now.Bass) set.Add(new("bass"));
        if (app != null && set.Count > 0) news.Add(set[0] with { App = app, Also = [.. set.Skip(1).Select(m => m.Name ?? m.Kind)] });
        else news.AddRange(set);
        return s.Neck ? [.. news.Where(n => n.Kind is not ("in" or "out" or "case")).Select(n => n.Kind is "low" or "full" ? n with { Side = 2 } : n)] : news; // a neckband has one battery
    }
}

/// <summary>The see-through window the pop-up card lives in. It never takes the focus, lets the mouse through everywhere but on the card, and sleeps while hidden.</summary>
internal sealed class Popup : Form
{
    private const int Wide = 465, High = 225; // as in pop.html
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Transparent };
    private readonly System.Windows.Forms.Timer _mouse = new() { Interval = 60 };
    private readonly Action _open, _yes, _hidden;
    private readonly List<string> _early = [];
    private Rectangle _card;
    private bool _ready, _over;
    private int _count;

    /// <summary>Raised with a moment's number when its first frame is on screen. For measuring.</summary>
    public event Action<int>? Drawn;
    /// <summary>Raised after hiding: whether the page really fell asleep. For measuring.</summary>
    public event Action<bool>? Rested;

    /// <param name="open">The card was clicked.</param>
    /// <param name="yes">The answer to a question on it.</param>
    public Popup(Action open, Action yes, Action hidden)
    {
        _open = open;
        _yes = yes;
        _hidden = hidden;
        Text = "earmark pop-up";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.Black; // with the glass effect below, painted black means see-through
        Controls.Add(_web);
        _mouse.Tick += (_, _) => Hover(new Rectangle(Left + _card.X, Top + _card.Y, _card.Width, _card.Height).Contains(Cursor.Position));
        CreateHandle();
        _ = Load_();
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= NoActivate | ToolWindow | TopMost_ | Layered | Through; return p; }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Clear(true);
        var none = CreateRectRgn(0, 0, -1, -1);
        var glass = new Glass { Flags = 3, On = 1, Region = none };
        DwmEnableBlurBehindWindow(Handle, ref glass);
        DeleteObject(none);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e) => e.Cancel = true; // Place already sized it for that screen

    private async Task Load_()
    {
        await _web.EnsureCoreWebView2Async(await Web.Environment());
        if (IsDisposed) return;
        var s = _web.CoreWebView2.Settings;
        s.AreDevToolsEnabled = s.AreDefaultContextMenusEnabled = s.IsStatusBarEnabled = s.IsZoomControlEnabled = false;
        _web.CoreWebView2.WebMessageReceived += (_, e) => Heard(e.TryGetWebMessageAsString());
        Web.Open(_web.CoreWebView2, "pop.html");
    }

    private void Heard(string said)
    {
        var part = said.Split(' ');
        switch (part[0])
        {
            case "ready":
                _ready = true;
                foreach (var m in _early) Appear(m);
                _early.Clear();
                break;
            case "card":
                int At(int i) => int.Parse(part[i]) * DeviceDpi / 96;
                _card = new(At(2), At(3), At(4), At(5));
                Clear(false);
                Drawn?.Invoke(int.Parse(part[1]));
                break;
            case "open": _open(); break;
            case "yes": _yes(); break;
            case "gone" when part[1] == $"{_count}": Sleep(); break; // not if a newer moment is already on its way
        }
    }

    /// <summary>Shows moments; with none, only refreshes the numbers on a card that is already up.</summary>
    public int Tell(string state, List<Moment> moments, string? finish, bool loud)
    {
        if (moments.Count == 0 && !Visible) return 0;
        if (moments.Count > 0) _count++;
        var m = $"{{\"n\":{_count},\"state\":{state},\"finish\":{JsonSerializer.Serialize(finish ?? "gray")},\"loud\":{(loud ? "true" : "false")},\"moments\":{JsonSerializer.Serialize(moments, App.Json)}}}";
        if (_ready) Appear(m); else _early.Add(m);
        return _count;
    }

    private void Appear(string m)
    {
        if (!Visible)
        {
            var front = GetForegroundWindow();
            var room = Screen.FromHandle(front).WorkingArea;
            if (GetDpiForMonitor(MonitorFromWindow(front, 2), 0, out uint dpi, out _) != 0) dpi = 96;
            int w = Wide * (int)dpi / 96, h = High * (int)dpi / 96;
            _web.Visible = true;
            SetWindowPos(Handle, -1, room.Left + (room.Width - w) / 2, room.Top, w, h, 0x0010); // on top, without taking the focus
            Visible = true; // this also wakes the page
            SHQueryUserNotificationState(out int busy);
            if (busy != 2) _mouse.Start(); // over a full-screen game or film the card can't be clicked at all
        }
        _web.CoreWebView2.PostWebMessageAsString(m);
    }

    private void Sleep()
    {
        _mouse.Stop();
        Hover(false);
        _web.Visible = false; // Windows Forms doesn't tell a control that its window hid, and the page would keep drawing
        Hide();
        Clear(true);
        _hidden();
        if (!IsDisposed) Rest();
    }

    /// <summary>Fully see-through until the page has drawn: before that, the browser now and then fills the whole window with its own dark or white background for a frame.</summary>
    private void Clear(bool on) => SetLayeredWindowAttributes(Handle, 0, (byte)(on ? 0 : 255), 2);

    private async void Rest()
    {
        try { Rested?.Invoke(await _web.CoreWebView2.TrySuspendAsync()); } // also gives memory back; showing it wakes it
        catch (Exception e) when (e is COMException or InvalidOperationException) { Rested?.Invoke(false); } // it was shown again in the meantime
    }

    private void Hover(bool over)
    {
        if (over == _over) return;
        _over = over;
        SetWindowLongPtr(Handle, -20, over ? GetWindowLongPtr(Handle, -20) & ~Through : GetWindowLongPtr(Handle, -20) | Through);
        _web.CoreWebView2.PostWebMessageAsString($"{{\"over\":{(over ? "true" : "false")}}}");
    }

    /// <summary>False while something else owns the whole screen: an exclusive full-screen game, or a presentation.</summary>
    public static bool Welcome() => SHQueryUserNotificationState(out int s) != 0 || s is not (3 or 4);

    /// <summary>False over a full-screen game or film, where the card can't be clicked: no time for questions.</summary>
    public static bool Clickable() => SHQueryUserNotificationState(out int s) != 0 || s is not (2 or 3 or 4);

    private const int NoActivate = 0x08000000, ToolWindow = 0x80, TopMost_ = 0x8, Layered = 0x80000, Through = 0x20;
    [StructLayout(LayoutKind.Sequential)] private struct Glass { public int Flags, On; public nint Region; public int Max; }
    [DllImport("dwmapi.dll")] private static extern int DwmEnableBlurBehindWindow(nint hwnd, ref Glass g);
    [DllImport("gdi32.dll")] private static extern nint CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint o);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint hwnd, int key, byte alpha, int flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, int flags);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtr(nint hwnd, int i);
    [DllImport("user32.dll")] private static extern nint SetWindowLongPtr(nint hwnd, int i, nint v);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint hwnd, int flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
}

/// <summary>What the window and the pop-up share: one browser, and the files next to the exe.</summary>
internal static class Web
{
    private static Task<CoreWebView2Environment>? _one;

    public static Task<CoreWebView2Environment> Environment() => _one ??= CoreWebView2Environment.CreateAsync(null,
        Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "earmark"),
        new("--autoplay-policy=no-user-gesture-required")); // the pop-up makes its sound without having been clicked

    public static void Open(CoreWebView2 web, string page)
    {
        // .example is reserved, so this never leaves the PC
        web.SetVirtualHostNameToFolderMapping("earmark.example", AppContext.BaseDirectory, CoreWebView2HostResourceAccessKind.Deny);
        web.Navigate("https://earmark.example/" + page);
    }
}

/// <summary>earmark --demo [moment...]: plays the pop-ups with made-up buds, and prints how fast each one appeared.</summary>
internal sealed class Demo : ApplicationContext
{
    /// <param name="Quick">Follows while the one before is still up, the way someone steps through levels.</param>
    private sealed record Step(string Name, Action<State> Set, Moment Tell, bool Quick = false);
    private static readonly Step[] All =
    [
        new("link", s => { }, new("link")),
        new("link-left", s => Ears(s, 84, 61, "out", "case"), new("link", 0)),
        new("link-right", s => Ears(s, 84, 61, "case", "out"), new("link", 1)),
        new("in-left", s => Ears(s, 84, 61, "worn", "out"), new("in", 0)),
        new("in-right", s => { }, new("in", 1)),
        new("in", s => { }, new("in")),
        new("out-left", s => Ears(s, 84, 61, "out", "worn"), new("out", 0)),
        new("out-right", s => Ears(s, 84, 61, "worn", "out"), new("out", 1)),
        new("case-left", s => Ears(s, 84, 61, "case", "worn"), new("case", 0)),
        new("case-right", s => Ears(s, 84, 61, "case", "case"), new("case", 1)),
        new("full", s => Ears(s, 100, 100, "case", "case"), new("full")),
        new("low", s => Ears(s, 20, 58, "worn", "worn"), new("low", 0)),
        new("low-case", s => { Ears(s, 84, 61, "case", "case"); s.Ears[3] = new(18, false, false, false); }, new("low", 3)),
        .. new[] { "low", "mid", "max", "smart", "clear", "off" }.Select((n, k) => new Step($"noise-{n}", s => s.Noise = n, new("noise"), k > 0)),
        new("game-on", s => s.Switches[0x28] = true, new("game")),
        new("game-off", s => { }, new("game")),
        new("game-app", s => s.Switches[0x28] = true, new("game", App: "valorant", Also: ["noise", "Bass"])),
        new("eq-bass", s => { }, new("eq", Name: "Bass")),
        new("eq-serenade", s => { }, new("eq", Name: "Serenade"), true),
        new("eq-mine", s => { }, new("eq", Name: "Night bus", Gains: [5, 4, 2, 0, -2, -1, 1, 3, 4, 2]), true),
        new("space", s => s.Switches[0x1B] = true, new("space")),
        new("bass", s => s.Switches[0x1D] = true, new("bass")),
        new("move-phone", s => { }, new("move", 1, "Phone")),
        new("move-pc", s => { }, new("move", 0, "Laptop"), true),
        new("talk", s => s.Noise = "clear", new("talk")),
        new("talk-over", s => s.Noise = "max", new("noise", App: ""), true),
        new("mic-off", s => { }, new("mic", Name: "off")),
        new("mic-on", s => { }, new("mic", Name: "on"), true),
        new("ask", s => { }, new("ask", Name: "max", App: "Spotify", Also: ["noise"])),
        new("ask-kept", s => { }, new("kept", App: "Spotify"), true),
        new("gone", s => { }, new("gone")),
    ];

    private static void Ears(State s, int l, int r, string left, string right)
    {
        foreach (var (k, level, at) in new[] { (1, l, left), (2, r, right) }) s.Ears[k] = new(level, at == "case", at == "worn", at != "case");
        s.Ears[3] = new(left == "case" || right == "case" ? 72 : null, false, false, false);
    }

    public Demo(string[] wanted)
    {
        bool loud = !wanted.Contains("silent");
        wanted = [.. wanted.Where(w => w != "silent")];
        var show = All.Where(d => wanted.Length == 0 || wanted.Any(w => d.Name == w || d.Name.StartsWith(w + "-"))).ToList();
        int i = 0;
        var watch = new System.Diagnostics.Stopwatch();
        Popup? pop = null;
        void After(int ms) { var t = new System.Windows.Forms.Timer { Interval = ms }; t.Tick += (_, _) => { t.Dispose(); i++; Next(); }; t.Start(); }
        void Next()
        {
            if (i == show.Count) { pop!.Dispose(); ExitThread(); return; }
            var s = new State { Connected = true, Noise = "max", Bass = 2 };
            foreach (var id in new[] { 0x04, 0x28, 0x1B, 0x1D }) s.Switches[id] = id == 0x04;
            Ears(s, 84, 61, "worn", "worn");
            show[i].Set(s);
            watch.Restart();
            pop!.Tell(s.Json(), [show[i].Tell], null, loud);
            if (i + 1 < show.Count && show[i + 1].Quick) After(850);
        }
        pop = new Popup(() => { }, () => { }, () => After(900)); // the pause lets the page fall asleep, as it does in real use
        pop.Drawn += _ => Console.WriteLine($"{show[i].Name,-12} first frame after {watch.ElapsedMilliseconds} ms");
        pop.Rested += asleep => Console.WriteLine(asleep ? "             asleep" : "             still awake");
        Next();
    }
}
