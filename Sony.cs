using System.Buffers.Binary;
using System.Net.NetworkInformation;
using System.Text;

namespace Earmark;

/// <summary>What Sony's headphones speak: 3E, table, turn, length BE, payload, sum, 3C. Every message is confirmed with an empty one. In a payload, x0 asks and x0 + 1 answers, x0 + 2 sets and x0 + 3 comes unasked.</summary>
/// <remarks>Written from what the people behind SonyHeadphonesClient found out, see the credits in README.md.</remarks>
public static class SyWire
{
    /// <summary>A confirmation, as a command of its own.</summary>
    public const ushort Taken = 0x0100;

    /// <summary>All this app ever asks them. The high byte is the table.</summary>
    private static readonly HashSet<ushort> Asked = [0x0C00, 0x0C04, 0x0C06, 0x0C10, 0x0C12, 0x0C18, 0x0C22, 0x0C50, 0x0C56, 0x0C66, 0x0CD0, 0x0CD6, 0x0CE6, 0x0CF0, 0x0CF6, 0x0E06, 0x0E36, 0x0E46];
    public static bool Asks(int cmd) => Asked.Contains((ushort)cmd);

    /// <summary>And all it ever sets. Switching off, forgetting a phone, a factory reset and firmware updates aren't here, so they can't leave.</summary>
    private static bool Sets(ushort cmd, byte[] p) => cmd switch
    {
        0x0C58 or 0x0C68 or 0x0C94 or 0x0C98 or 0x0CE8 => true,
        0x0E48 => p is [1, _] or [1, 1, _], // on and off, but not the language: that is a download
        0x0CD8 => p[0] is >= 0xD1 and <= 0xD4,
        0x0CF8 => p[0] is 1 or 2 or 3 or 5 or 6 or 0x0C or 0x0E or 0x0F, // 9 is the factory reset
        0x0E3C => p is [0 or 2, 0 or 1, ..] && p.Length == 19, // 2 would unpair
        _ => false,
    };

    public static byte[] Frame(ushort cmd, byte turn, params byte[] p) =>
        Asks(cmd) || Sets(cmd, p) ? Pack((byte)(cmd >> 8), turn, [(byte)cmd, .. p]) : throw new InvalidOperationException("Only known settings are ever sent.");

    public static byte[] Receipt(byte turn) => Pack(1, (byte)(1 - turn & 1), []);

    private static byte[] Pack(byte table, byte turn, byte[] p)
    {
        byte[] f = [table, turn, 0, 0, (byte)(p.Length >> 8), (byte)p.Length, .. p];
        return [0x3E, .. f.Append((byte)f.Sum(b => b)).SelectMany(b => b is 0x3C or 0x3D or 0x3E ? new byte[] { 0x3D, (byte)(b & 0xEF) } : [b]), 0x3C];
    }

    /// <summary>Takes the whole messages off the front of what has arrived.</summary>
    public static void Take(List<byte> from, List<Msg> found)
    {
        while (from.IndexOf(0x3C) is >= 0 and var end)
        {
            int start = from.LastIndexOf(0x3E, end);
            var f = new List<byte>();
            for (int i = start + 1; start >= 0 && i < end; i++) f.Add(from[i] == 0x3D && i + 1 < end ? (byte)(from[++i] | 0x10) : from[i]);
            from.RemoveRange(0, end + 1);
            if (f.Count < 7 || (byte)f.SkipLast(1).Sum(b => b) != f[^1] || (f[2] << 24 | f[3] << 16 | f[4] << 8 | f[5]) != f.Count - 7) continue;
            found.Add(new((ushort)(f[0] << 8 | (f.Count > 7 ? f[6] : 0)), f[1], f.Count > 8 ? [.. f.GetRange(7, f.Count - 8)] : []));
        }
        if (from.Count > 8192) from.Clear();
    }
}

/// <summary>One on and off setting of theirs.</summary>
/// <param name="Fn">The number under which they list it; the second table counts from 100.</param>
/// <param name="Head">What stands before the value, in both directions.</param>
/// <param name="Turned">On is 0.</param>
internal sealed record Knob(int Id, int Fn, ushort Get, byte[] Ask, byte[] Head, bool Turned, params byte[] Tail);

/// <summary>Sony, told in the words the rest of the app already knows. They say themselves what they can do, so there is no table of models.</summary>
public sealed partial class State
{
    public const int Talking = 146, Upscale = 147, Panel = 148, Steady = 149, Prompts = 150, Sidetone = 151, Nods = 152;

    private static readonly Knob[] Newer =
    [
        new(4, 0xF1, 0x0CF6, [1], [1], true), new(Talking, 0xF2, 0x0CF6, [2], [2], true, 1), new(Talking, 0xFC, 0x0CF6, [0x0C], [0x0C], true, 1), new(Nods, 0xFF, 0x0CF6, [0x0F], [0x0F], true),
        new(Upscale, 0xE2, 0x0CE6, [1], [1], false), new(Upscale, 0xED, 0x0CE6, [0x0B], [0x0B], false), new(Steady, 0xE1, 0x0CE6, [0], [0], false), new(Steady, 0xE3, 0x0CE6, [2], [2], false),
        new(Prompts, 0x142, 0x0E46, [1], [1], true),
    ];
    private static readonly Knob[] Older =
    [
        new(4, 0xF3, 0x0CF6, [3], [3, 0], false), new(Talking, 0xF5, 0x0CF6, [5], [5, 1], false), new(Upscale, 0xE2, 0x0CE6, [2], [2, 0], false), new(Steady, 0xE1, 0x0CE6, [1], [1, 0], false),
        new(Prompts, 0x39, 0x0E46, [1, 1], [1, 1], false),
    ];
    // What follows "on" in a report of the noise mode: m cancelling or ambient, t kind of cancelling, n or o cancelling (0 is ambient), v voices, l level, q how it cancels, . left alone
    private static readonly (int Fn, int Kind, string Has)[] NewerNoise = [(0x6D, 0x19, "mvl.."), (0x6B, 0x17, "mvl"), (0x6A, 0x16, "mqvl"), (0x68, 0x15, "mqvl"), (0x65, 0x14, "nvl"), (0x64, 0x13, "ovl"), (0x67, 0x22, "vl"), (0x61, 1, "o")],
        OlderNoise = [(0x62, 2, "tn.vl"), (0x63, 3, ".vl"), (0x61, 1, "to")];
    private static readonly Dictionary<int, string> Called = new()
    {
        [0] = "Off", [1] = "Rock", [2] = "Pop", [3] = "Jazz", [4] = "Dance", [5] = "EDM", [6] = "R&B and Hip-Hop", [7] = "Acoustic", [0x10] = "Bright", [0x11] = "Excited", [0x12] = "Mellow", [0x13] = "Relaxed", [0x14] = "Vocal", [0x15] = "Treble",
        [0x16] = "Bass", [0x17] = "Speech", [0x20] = "Gaming", [0x30] = "Heavy", [0x31] = "Clear", [0x32] = "Hard", [0x33] = "Soft", [0xA0] = "Manual", [0xA1] = "Custom 1", [0xA2] = "Custom 2", [0xA3] = "Custom 3", [0xA4] = "Custom 4", [0xA5] = "Custom 5",
    };
    // their set of touches, and ours
    private static readonly (int Theirs, int Ours)[] Sets = [(0, 8), (0x35, 23), (0x47, 25), (0x20, 20), (0x21, 10), (0x10, 7), (0x36, 24), (0x46, 26), (0x30, 3), (0x31, 21), (0x32, 22), (0xFF, 0)];
    /// <summary>The noise button of a pair of headphones: what it steps through.</summary>
    private static readonly (int Theirs, int Mask)[] Button = [(1, 7), (2, 6), (3, 5), (4, 3)];

    public bool Sy => !Any && _model.Sy;
    /// <summary>Their own curves have a fixed place and name.</summary>
    public bool Fixed => Nt || Sy;
    /// <summary>How far a curve goes, in dB.</summary>
    public int Reach { get; private set; } = 6;
    /// <summary>How much of the room comes in, 1 to 20, and whether voices come first. Null when that can't be set.</summary>
    public int? Ambient { get; private set; }
    public bool? Voices { get; private set; }

    private HashSet<int> _fn = [];
    private bool _old;
    private readonly List<Knob> _extra = [];
    private Tuning[] _tunes = [];
    private int[] _at = [];
    private byte[] _quiet = [], _curve = [], _pads = []; // the last reports as they came
    private List<int[]> _sides = [];

    private Knob[] Knobs => [.. (_old ? Older : Newer).Where(k => _fn.Contains(k.Fn)), .. _extra];
    internal Knob? Turns(int id) => Array.Find(Knobs, k => k.Id == id && Switches.ContainsKey(id));
    private (int Fn, int Kind, string Has) Quiets => (_old ? OlderNoise : NewerNoise).FirstOrDefault(n => _fn.Contains(n.Fn));
    internal byte Hush => (byte)Quiets.Kind;
    internal bool Old => _old;
    private bool Hears(string mode) => _quiet.Length > 0 && Quiets.Has is { } h && (mode == "off" || (mode == "clear" ? h.Contains('v') : mode == "max" && h.IndexOfAny(['m', 'n', 'o']) >= 0));
    private byte Bend => _old ? (byte)1 : _fn.Contains(0x50) ? (byte)0 : _fn.Contains(0x57) ? (byte)4 : _fn.Contains(0x53) ? (byte)3 : (byte)2;
    private byte Assigns => (byte)(_fn.Contains(0xFE) ? 0x0E : 3);
    private byte Peers => (byte)(_old ? 1 : _fn.Contains(0x132) || _fn.Contains(0x133) ? 2 : 0);

    /// <summary>What to ask, going by what they say they have. One nobody answers for costs a second and a half.</summary>
    internal List<(ushort Cmd, byte[] P)> Questions()
    {
        var q = new List<(ushort, byte[])>();
        void Add(bool has, int cmd, params byte[] p) { if (has) q.Add(((ushort)cmd, p)); }
        q.AddRange(Batteries());
        Add(Quiets.Has != null, 0x0C66, (byte)Quiets.Kind);
        Add(!_old && _fn.Contains(0x69), 0x0C66, 0x30);
        if (_old ? _fn.Contains(0x51) : new[] { 0x50, 0x52, 0x53, 0x57 }.Any(_fn.Contains)) { Add(true, 0x0C50, Bend, 1); Add(true, 0x0C56, Bend); }
        Add(_fn.Contains(_old ? 0x13 : 0x12), _old ? 0x0C18 : 0x0C12, (byte)(_old ? 0 : 2));
        foreach (byte n in new byte[] { 0xD1, 0xD2, 0xD3, 0xD4 }) if (_fn.Contains(n)) { Add(true, 0x0CD0, n, 1); Add(true, 0x0CD6, n); }
        foreach (var k in Knobs) Add(true, k.Get, k.Ask);
        if (!_old && (_fn.Contains(0xF3) || _fn.Contains(0xFE))) { Add(true, 0x0CF0, Assigns); Add(true, 0x0CF6, Assigns); }
        Add(_old ? _fn.Contains(0x38) : new[] { 0x130, 0x132, 0x133 }.Any(_fn.Contains), 0x0E36, Peers);
        return q;
    }
    internal List<(ushort Cmd, byte[] P)> Batteries() => [.. (_old ? new[] { (0x11, 0), (0x15, 1), (0x18, 2) } : [(0x20, 0), (0x21, 1), (0x22, 2), (0x28, 8), (0x29, 9), (0x2A, 10)]).Where(x => _fn.Contains(x.Item1)).Select(x => (_old ? (ushort)0x0C10 : (ushort)0x0C22, new[] { (byte)x.Item2 }))];

    private bool ReadSy(ushort cmd, byte[] d)
    {
        int ask = SyWire.Asks(cmd - 1) && !(_old && cmd == 0x0C13) ? cmd - 1 : cmd - 3; // an answer, or the same unasked
        if (Array.Find(Knobs, k => k.Get == ask && d.AsSpan().StartsWith(k.Head)) is { } knob) return Set(() => Switches[knob.Id] = d[knob.Head.Length] == 1 != knob.Turned);
        switch (ask)
        {
            case 0x0C00: _old = d.Length < 5; return false;
            case 0x0C04: return d[0] == 2 && Set(() => Firmware = Encoding.ASCII.GetString(d, 2, d[1]));
            case 0x0C06 or 0x0E06:
                int table = ask == 0x0E06 ? 0x100 : 0, step = _old ? 1 : 2; // the newer ones put a priority behind each
                for (int i = 0; i < d[1]; i++) _fn.Add(table | d[2 + i * step]);
                return true;
            case 0x0C10 or 0x0C22:
                if ((d[0] & 7) == 0) { _one = true; Cell(1, d[1], d[2]); }
                if ((d[0] & 7) == 1) { Cell(1, d[1], d[2]); Cell(2, d[3], d[4]); }
                if ((d[0] & 7) == 2) Cell(3, d[1], d[2]);
                return true;
            case 0x0C12 or 0x0C18: return Set(() => Codec = d[1] switch { 1 => "SBC", 2 => "AAC", 0x10 => "LDAC", 0x20 => "aptX", 0x21 => "aptX HD", 0x30 => "LC3", _ => null });
            case 0x0C66: return d[0] == 0x30 && !_old ? Presses(d[1]) : Hushed(d);
            case 0x0C50: return Tunes(d);
            case 0x0C56: return Bent(d);
            case 0x0CD0: return Named(d);
            case 0x0CF0 when d[0] == Assigns: return Pads(d);
            case 0x0CF6 when d[0] == Assigns && !_old: _pads = d; return Touched();
            case 0x0E36: return Paired(d, Peers == 2 ? 3 : 0);
        }
        return false;
    }

    /// <summary>A level of 0 means that nothing is known: a bud that is off, or a shut case. They don't say whether a bud is in an ear.</summary>
    private void Cell(int k, int level, int charging)
    {
        bool on = charging is 1 or 3, known = level is > 0 and <= 100;
        Ears[k] = Ears[k] with { Level = known ? level : Ears[k].Level, Charging = on, Out = Neck || k < 3 && known && !on };
        if (Neck) Ears[2] = Ears[2] with { Out = true };
    }

    private bool Hushed(byte[] d)
    {
        var (_, kind, has) = Quiets;
        int at = _old ? 2 : 3;
        if (has == null || d[0] != kind || d.Length < at + has.Length) return false;
        int Of(char c) => has.IndexOf(c) is >= 0 and var i ? d[at + i] : -1;
        _quiet = d;
        Noise = d[at - 1] == 0 ? "off" : (Of('m') is >= 0 and var m ? m == 1 : Of('n') is >= 0 and var n ? n == 0 : Of('o') is not > 0) ? "clear" : "max";
        if (Of('v') >= 0) Voices = Of('v') == 1;
        if (Of('l') >= 0) Ambient = Of('l') is > 0 and <= 20 and var l ? l : Ambient ?? 20; // the older ones say 0 while they cancel
        return true;
    }

    /// <summary>The message that sets a noise mode: their last report with only that changed. Null when they can't do it.</summary>
    internal byte[]? Quiet(string mode, int? level = null, bool? voices = null)
    {
        if (!Hears(mode)) return null;
        var d = _quiet.ToArray();
        int at = _old ? 2 : 3;
        bool on = mode != "off", clear = mode == "clear";
        d[1] = (byte)(!_old ? 1 : on ? 0x11 : 0); // done changing
        if (!_old) d[2] = (byte)(on ? 1 : 0);
        var has = Quiets.Has;
        for (int i = 0; i < has.Length; i++)
            d[at + i] = has[i] switch
            {
                'm' when on => (byte)(clear ? 1 : 0),
                'n' or 'o' when on => (byte)(clear ? 0 : (_old ? d[at + i - 1] == 2 : has[i] == 'n') ? 2 : 1), // 2 is with both microphones
                'q' => d[at + i] == 0 ? (byte)2 : d[at + i],
                'v' => (byte)((voices ?? Voices) == true ? 1 : 0),
                'l' => (byte)(_old && !clear ? 0 : Math.Clamp(level ?? Ambient ?? 20, 1, 20)),
                _ => d[at + i],
            };
        return d;
    }

    private bool Tunes(byte[] d)
    {
        int at = d[0] == 3 ? 4 : 3; // one more number on the ones with an ULT button
        Reach = Math.Max(1, (d[2] - 1) / 2);
        _at = d[1] switch { 10 => [31, 63, 125, 250, 500, 1000, 2000, 4000, 8000, 16000], 6 => [400, 1000, 2500, 6300, 16000], _ => [] };
        var all = new List<Tuning>();
        for (int i = 0, p = at + 1; i < d[at]; p += 2 + d[p + 1], i++)
            if ((d[p + 1] > 0 ? Encoding.UTF8.GetString(d, p + 2, d[p + 1]) : Called.GetValueOrDefault(d[p])) is { } name) all.Add(new(d[p], name));
        _tunes = [.. all.Where(t => t.Id < 0xA0)];
        if (d[0] != 2) Custom = [.. all.Where(t => t.Id is >= 0xA0 and < 0xB0 && _at.Length > 0).Select(t => new Preset(t.Id, t.Name, Custom.Find(c => c.Id == t.Id)?.Gains ?? [], _at))];
        Room = Custom.Count;
        return true;
    }

    /// <summary>The chosen sound and its curve. They only tell the curve of the one that is on.</summary>
    private bool Bent(byte[] d)
    {
        int at = d[0] == 3 ? 3 : 2, bass = d[at] == 6 ? 1 : 0;
        var v = d.AsSpan(at + 1, d[at]).ToArray().Select(b => Math.Clamp(b - Reach, -Reach, Reach)).ToArray();
        _curve = d;
        Eq = d[1];
        bool mine = Custom.Any(c => c.Id == Eq) && v.Length == _at.Length + bass;
        Bass = mine && bass == 1 ? v[0] : null;
        if (mine) Custom = [.. Custom.Select(c => c.Id == Eq ? c with { Gains = v[bass..] } : c)];
        return true;
    }

    /// <summary>The message that chooses a sound, or gives a curve of one's own its points.</summary>
    internal byte[] Shape(int id, int[]? gains = null, int bass = 0)
    {
        byte[] v = gains == null ? [] : [.. (_at.Length == 5 ? gains.Prepend(bass) : gains).Select(g => (byte)(Math.Clamp(g, -Reach, Reach) + Reach))];
        return [Bend, _old && gains != null ? (byte)0xFF : (byte)id, .. Bend == 3 && _curve.Length > 2 ? new[] { _curve[2] } : Bend == 3 ? [0] : [], (byte)v.Length, .. v]; // the older ones shape whichever is on
    }

    /// <summary>Settings that differ from model to model come with a name.</summary>
    private bool Named(byte[] d)
    {
        int at = _old ? 2 : 3, n = d[at], kind = _old ? d[at + 2 + n + d[at + 1 + n]] : d[1];
        int id = Encoding.ASCII.GetString(d, at + 1, n) switch { "MULTIPOINT_SETTING" => 17, "TOUCH_PANEL_SETTING" => Panel, "SIDETONE_SETTING" => Sidetone, _ => 0 };
        if (id == 0 || kind != (_old ? 1 : 0) || _extra.Any(k => k.Id == id)) return false;
        _extra.Add(new(id, d[0], 0x0CD6, [d[0]], [d[0], (byte)kind], !_old));
        return true;
    }

    /// <summary>What each side can be set to. No recording of a real pair has this one, so anything unexpected leaves the touches out of sight.</summary>
    private bool Pads(byte[] d)
    {
        var sides = new List<int[]>();
        int p = d[0] == 0x0E ? 2 : 1, keys = d[p++];
        for (int k = 0; k < keys; k++)
        {
            int presets = d[p + 3];
            var can = new List<int>();
            p += 4;
            for (int i = 0; i < presets; i++) { can.Add(d[p]); p += 2 + d[p + 1] * 2; }
            sides.Add([.. can]);
        }
        if (p != d.Length || keys is 0 or > 2) return false;
        _sides = sides;
        return Touched();
    }

    private bool Touched()
    {
        Gestures.RemoveAll(g => g.Act == 1);
        if (_sides.Count > 0 && _pads.Length == 2 + _sides.Count && _pads[1] == _sides.Count)
            for (int i = 0; i < _sides.Count; i++) Gestures.Add(new(i + 1, 1, 1, Sets.Where(s => s.Theirs == _pads[2 + i]).Select(s => s.Ours).Append(100 + _pads[2 + i]).First()));
        return true;
    }

    private bool Presses(byte what)
    {
        Cycle = Button.FirstOrDefault(b => b.Theirs == what).Mask;
        Gestures.RemoveAll(g => g.Act == 2);
        if (Over && Cycle > 0) Gestures.Add(new(1, 2, 2, 8));
        return true;
    }

    private int[][] Slots => [Gestures.Any(g => g.Act == 1) ? [.. Sets.Where(s => _sides.Any(x => x.Contains(s.Theirs))).Select(s => s.Ours)] : [], Gestures.Any(g => g.Act == 2) ? [8] : []];

    /// <summary>All sides as they want them, with one changed. Null when that side can't do it.</summary>
    internal byte[]? Pad(int dev, int fn) =>
        Sets.Where(s => s.Ours == fn).Select(s => (int?)s.Theirs).FirstOrDefault() is { } to && _sides.ElementAtOrDefault(dev - 1)?.Contains(to) == true && _pads.Length == 2 + _sides.Count ? [.. _pads.Select((b, i) => i == dev + 1 ? (byte)to : b)] : null;

    internal byte[]? Step(int mask) => Button.Where(b => b.Mask == mask).Select(b => new byte[] { 0x30, (byte)b.Theirs }).FirstOrDefault();

    // The PC's own Bluetooth address, as Windows shows it on the network card that comes with it.
    private static readonly Lazy<string> Here = new(() => NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Description.StartsWith("Bluetooth", StringComparison.OrdinalIgnoreCase))?.GetPhysicalAddress().ToString() ?? "");

    private bool Paired(byte[] d, int kind)
    {
        var list = new List<Host>();
        int p = 2, plays = d[^1];
        for (int i = 0; i < d[1]; i++)
        {
            var id = Encoding.ASCII.GetString(d, p, 17).Replace(":", "").ToUpperInvariant();
            int slot = d[p + 17], n = d[p + 18 + kind];
            var name = new string([.. Encoding.UTF8.GetString(d, p + 19 + kind, n).Where(c => !char.IsControl(c))]); // one real list has a name of zeros
            list.Add(new(id, name, slot != 0, id == Here.Value || name.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase), slot != 0 && slot == plays, false));
            p += 19 + kind + n;
        }
        if (list.SequenceEqual(Hosts)) return false;
        Hosts = list;
        return true;
    }

    /// <summary>The message that connects them to a paired device, or lets go of it. The older ones were never seen doing it, so they aren't asked to.</summary>
    internal byte[] Peer(string id, bool on) => [Peers, (byte)(on ? 1 : 0), .. Encoding.ASCII.GetBytes(string.Join(':', id.Chunk(2).Select(c => new string(c))))];

    /// <summary>Whether a question of theirs is about something this app just set, and not about their firmware.</summary>
    internal bool Minor(int question) => _old ? question is 1 or 2 or >= 5 and <= 8 : question is 0 or 1 or >= 5 and <= 0x18 or 0x1C;
    internal byte[]? Questioned => _old ? [1, 0] : _fn.Contains(0x90) ? [0, 0] : null;
}

public sealed partial class Buds
{
    private volatile TaskCompletionSource<bool>? _taken;
    private long _asked; // until when a question of theirs is about the last click

    /// <summary>One message to them: sent again until it is confirmed, then the answer if there is one.</summary>
    private async Task<byte[]?> Say(ushort cmd, byte[] p)
    {
        var done = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool asks = SyWire.Asks(cmd);
        var f = SyWire.Frame(cmd, _seq, p);
        _waiting = asks ? new((ushort)(cmd + 1), p[0], done) : null;
        for (int i = 0; i < 3; i++)
        {
            var taken = _taken = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Send(f);
            if (await Task.WhenAny(taken.Task, Task.Delay(700)) == taken.Task) return asks ? await done.Task.WaitAsync(TimeSpan.FromSeconds(1.5)) : [];
        }
        return null;
    }

    private void ReceiveSy(Msg m)
    {
        if (m.Cmd == SyWire.Taken)
        {
            if (m.Seq == _seq) return; // the same confirmation again
            _seq = (byte)(m.Seq & 1);
            _taken?.TrySetResult(true);
            return;
        }
        Send(SyWire.Receipt(m.Seq));
        if (m.Cmd == 0x0C99 && m.Data is [0 or 1, var question, 1, ..] && State.Minor(question) && Environment.TickCount64 < _asked) _ = Ask(0x0C98, m.Data[0], question, 1); // "this will reconnect them, go on?"
        else if (State.Apply(m.Cmd, m.Data)) Changed?.Invoke();
        if (_waiting is { } w && m.Cmd == w.Cmd && m.Data.Length > 0 && m.Data[0] == w.Seq) w.Done.TrySetResult(m.Data);
    }

    private async Task ReadAllSy()
    {
        if (await Ask(0x0C00, 0) == null) await Ask(0x0C00, 0); // this one tells the two generations apart
        if (Deaf()) return;
        await Ask(0x0C06, 0);
        if (!State.Old) await Ask(0x0E06, 0);
        await Ask(0x0C04, 2);
        var asked = new HashSet<string>();
        while (State.Questions().Find(q => asked.Add(q.Cmd + Convert.ToHexString(q.P))) is { P: not null } next) await Ask(next.Cmd, next.P);
        State.Connected = _socket != Bt.None;
        Changed?.Invoke();
    }

    /// <summary>Some changes need a yes first, and they only ask an app that says it listens.</summary>
    private async Task Listening()
    {
        if (State.Questioned is { } q) await Ask(0x0C94, q);
        _asked = Environment.TickCount64 + 6000;
    }

    private async Task<string?> SwitchSy(int id, bool on)
    {
        if (State.Turns(id) is not { } k) return "That switch isn't available.";
        await Listening();
        var e = await Put((ushort)(k.Get + 2), [.. k.Head, (byte)(on != k.Turned ? 1 : 0), .. k.Tail]);
        await Ask(k.Get, k.Ask);
        for (int i = 0; e == null && id != 17 && i < 3 && State.Switches.GetValueOrDefault(id) != on; i++) { await Task.Delay(500); await Ask(k.Get, k.Ask); } // two devices: they may restart for it, and come back by themselves
        return e ?? (id == 17 || State.Switches.GetValueOrDefault(id) == on ? null : "They accepted it but didn't change.");
    }

    /// <summary>How much of the room comes in, and whether voices come first.</summary>
    public async Task<string?> Ambient(int level, bool voices)
    {
        if (!State.Sy || State.Quiet("clear", level, voices) is not { } p) return "They can't do that.";
        var e = await Put(0x0C68, p);
        await ReadNoise();
        return e;
    }

    private async Task<string?> SelectSy(int id)
    {
        if (!State.Sounds.Any(s => s.Id == id) && !State.Custom.Any(c => c.Id == id)) return "That preset no longer exists.";
        var e = await Put(0x0C58, State.Shape(id));
        await ReadEq();
        if (e == null && State.Eq != id) { await Task.Delay(400); await ReadEq(); }
        return e ?? (State.Eq == id ? null : "They can't change the sound right now.");
    }

    private async Task<string?> SaveSy(int id, int[] gains, int? bass = null)
    {
        if (!State.Custom.Any(c => c.Id == id) || gains.Length != State.Bands.Length) return "That curve no longer exists.";
        if (State.Eq != id && await SelectSy(id) is { } no) return no;
        var e = await Put(0x0C58, State.Shape(id, gains, bass ?? State.Bass ?? 0));
        await ReadEq();
        return e;
    }

    private async Task<string?> TouchSy(int dev, int fn)
    {
        if (State.Pad(dev, fn) is not { } p) return "That side can't do that.";
        await Listening();
        var e = await Put(0x0CF8, p);
        await Ask(0x0CF6, p[0]);
        return e ?? (State.Gestures.Any(g => g.Dev == dev && g.Act == 1 && g.Fn == fn) ? null : "They didn't keep that.");
    }

    private nuint _bell = Bt.None;
    private ulong _address;

    /// <summary>Their own language has no word for ringing, but many know Google's, on a link of its own.</summary>
    private Task<string?> RingSy(bool on) => Task.Run(() =>
    {
        if (on && _bell == Bt.None) _bell = Bt.Open(_address, Bt.Stream, out _);
        bool rang = false;
        if (_bell != Bt.None)
        {
            var f = FastPair.Frame(4, 1, (byte)(!on ? 0 : State.Neck ? 1 : 3), 30);
            Bt.send(_bell, f, f.Length, 0);
            var inbox = new List<byte>();
            var chunk = new byte[256];
            for (int n; !rang && Bt.Ready(_bell, 1500) && (n = Bt.recv(_bell, chunk, chunk.Length, 0)) > 0;)
            {
                inbox.AddRange(chunk.AsSpan(0, n));
                rang = FastPair.Take(inbox).Any(x => x is { Group: 0xFF, Code: 1 });
            }
            if (!on || !rang) { Bt.closesocket(_bell); _bell = Bt.None; }
        }
        return on && !rang ? "They didn't answer. Not every pair can ring." : null;
    });
}
