using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace Earmark;

public readonly record struct Msg(ushort Cmd, byte Seq, byte[] Data);

/// <summary>OPOv1 framing: AA, varint length, 2 control bytes, command LE, sequence, payload length LE, payload.</summary>
public static class Wire
{
    public static byte[] Frame(ushort cmd, byte seq, params byte[] p)
    {
        if ((cmd & 0x7F00) == 0x0300) throw new InvalidOperationException("Firmware update commands are never sent.");
        int len = 7 + p.Length;
        var f = new List<byte>(len + 3) { 0xAA };
        if (len > 127) { f.Add((byte)(len & 0x7F | 0x80)); f.Add((byte)(len >> 7)); }
        else f.Add((byte)len);
        f.AddRange([0, 0, (byte)cmd, (byte)(cmd >> 8), seq, (byte)p.Length, (byte)(p.Length >> 8)]);
        f.AddRange(p);
        return [.. f];
    }
}

/// <summary>Turns the byte stream back into messages. Survives garbage, split reads and sliced messages.</summary>
public sealed class Reader(bool nt = false, bool sy = false)
{
    private readonly List<byte> _buf = [], _slices = [];

    public List<Msg> Feed(ReadOnlySpan<byte> data)
    {
        _buf.AddRange(data);
        var found = new List<Msg>();
        if (nt) NtWire.Take(_buf, found);
        if (sy) SyWire.Take(_buf, found);
        while (!nt && !sy && _buf.Count > 0)
        {
            if (_buf[0] != 0xAA) { _buf.RemoveAt(0); continue; }
            int len = 0, pre = 1;
            bool whole = false;
            while (pre < _buf.Count && pre <= 3)
            {
                byte b = _buf[pre];
                len |= (b & 0x7F) << (7 * (pre - 1));
                pre++;
                if ((b & 0x80) == 0) { whole = true; break; }
            }
            if (!whole) { if (_buf.Count < 4) break; _buf.RemoveAt(0); continue; }
            if (len is < 3 or > 8192) { _buf.RemoveAt(0); continue; }
            if (_buf.Count < pre + len) break;

            var body = _buf.GetRange(pre, len);
            _buf.RemoveRange(0, pre + len);
            int slice = body[0] & 3; // 0 whole, 1 first, 2 middle, 3 last
            if (slice == 0) { Take(body.GetRange(2, len - 2), found); continue; }
            if (slice == 1) _slices.Clear();
            _slices.AddRange(body.GetRange(3, len - 3));
            if (slice == 3) { Take(_slices, found); _slices.Clear(); }
        }
        return found;
    }

    private static void Take(List<byte> m, List<Msg> found)
    {
        if (m.Count < 5) return;
        int cmd = m[0] | m[1] << 8, over = m.Count - 5 - (m[3] | m[4] << 8);
        if (over != 0 && !(cmd == 0x8100 && over > 0)) return; // some buds send a longer list of commands than they announce
        found.Add(new Msg((ushort)cmd, m[2], [.. m.Skip(5)]));
    }
}

public sealed record Ear(int? Level, bool Charging, bool Worn, bool Out);
/// <param name="At">The frequencies, where they aren't the usual ones.</param>
public sealed record Preset(int Id, string Name, int[] Gains, int[]? At = null);
/// <param name="Cycle">The noise modes it steps through, on buds that keep that per gesture.</param>
public sealed record Gesture(int Dev, int Button, int Act, int Fn, int Cycle = 0);
/// <param name="Id">The Bluetooth address as it is written, in hex.</param>
/// <param name="Main">The buds take their sound from this one.</param>
public sealed record Host(string Id, string Name, bool Connected, bool ThisPc, bool Main, bool Playing);

/// <summary>Google Fast Pair's message stream. Headphones of many makers open it to whoever they are connected to, and tell their battery and sometimes their noise mode. Group, code, length, data.</summary>
public static class FastPair
{
    public static byte[] Frame(byte group, byte code, params byte[] d) => [group, code, (byte)(d.Length >> 8), (byte)d.Length, .. d];

    /// <summary>Takes the whole messages off the front of what has arrived.</summary>
    public static List<(byte Group, byte Code, byte[] Data)> Take(List<byte> from)
    {
        var found = new List<(byte, byte, byte[])>();
        for (int n; from.Count >= 4 && from.Count >= (n = 4 + (from[2] << 8 | from[3])); from.RemoveRange(0, n)) found.Add((from[0], from[1], [.. from.GetRange(4, n - 4)]));
        return found;
    }
}

/// <summary>What the buds last reported. Only replies and pushes change it, never a write.</summary>
/// <param name="any">Headphones of another maker: what they tell is shown, but there is no way to change them.</param>
public sealed partial class State(string called = "OnePlus Nord Buds 4 Pro", bool any = false)
{
    /// <summary>Headphones someone said look different from what the app took them for: true over the ears, false earbuds.</summary>
    public static Dictionary<string, bool> Looks { get; set; } = [];

    private Model _model = any ? new("", called, "-", "", [], []) : Model.Find(null, called);
    private bool _one = any; // one battery, until a second one shows up
    private readonly bool _worn = any && (Model.Find(null, called).Over || !Model.Ours(called) && !new[] { "bud", "pod", "dopes", "tws", "true wireless", "wf-", "ear", "liberty" }.Any(x => called.Contains(x, StringComparison.OrdinalIgnoreCase))); // over the ears, going by the name
    private byte[] _can = [];

    public string Name => _model.Id == "" ? called : _model.Name;
    /// <summary>The app has a 3D model of exactly these.</summary>
    public bool Own => _model.Id == Model.Own;
    public bool Any { get; } = any;
    /// <summary>On a cable or a USB stick. They tell nothing at all, and are here for as long as Windows plays to them.</summary>
    public bool Bare { get; init; }
    /// <summary>The output Windows plays to while no headphones are here. It may be a pair that Windows takes for speakers.</summary>
    public string? Maybe { get; set; }
    /// <summary>One battery for the whole of it.</summary>
    public bool Neck => _model.Neck || _one;
    /// <summary>Drawn as a pair of headphones instead of two buds.</summary>
    public bool Over => called == "" || _model.Over || _one && Looks.GetValueOrDefault(called, _worn);
    public bool Wears => _model.Wears;
    public int Game => _model.Game;
    public IEnumerable<string> Modes => Sy ? _model.Modes.Select(m => m.Name).Where(Hears) : (Nt ? Noise != null : Can(0x0404)) ? _model.Modes.Select(m => m.Name) : [];
    public Stop[] Stops => (Nt ? Noise != null : Sy ? Cycle > 0 : Can(0x0404)) ? _model.Stops : [];
    public Tuning[] Sounds => Sy ? _tunes : (Nt ? Eq != null : Can(0x0406)) ? _model.Sounds(int.TryParse(Firmware?.Split('.')[0], out int v) ? v : 0) : [];
    public int[] Bands => Sy ? _at : _model.Bands;
    /// <summary>How many own curves fit. 0 until the buds have shown that they keep any.</summary>
    public int Room { get; private set; }
    public int[][] Touches => Sy ? Slots : _model.Touches;
    public bool Rings => Streams || Sy || Can(0x0400) && !_model.Noise.Contains('q');
    /// <summary>Headphones of another maker have opened their Fast Pair stream.</summary>
    public bool Streams { get; set; }
    /// <summary>They answer under a number of their own instead of the one they were asked with.</summary>
    public bool Loose => _model.Noise.Contains('s');
    /// <summary>Other devices can be connected and let go from here.</summary>
    public bool Links => Sy ? !_old : Can(0x0429);
    /// <summary>The buds tell this PC about touches.</summary>
    public bool Taps { get; set; }

    public bool Connected { get; set; }
    public string? Product { get; set; }
    public string? Firmware { get; set; }
    public Dictionary<int, Ear> Ears { get; } = new() { [1] = new(null, false, false, false), [2] = new(null, false, false, false), [3] = new(null, false, false, false) };
    public string? Noise { get; set; }
    public string? SmartLevel { get; set; }
    public int Cycle { get; set; }
    public int? Eq { get; set; }
    /// <summary>The curve by name, because the buds renumber curves.</summary>
    public string? EqName => Eq is { } id ? Custom.Find(c => c.Id == id)?.Name ?? Array.Find(Sounds, x => x.Id == id)?.Name : null;
    public List<Preset> Custom { get; set; } = [];
    /// <summary>These three are null until the buds have shown that they have them.</summary>
    public int? Bass { get; set; }
    public Dictionary<int, bool> Switches { get; } = [];
    public string? Codec { get; set; }
    public int? GameSound { get; set; }
    public int? PromptVolume { get; set; }
    public List<Gesture> Gestures { get; set; } = [];
    public List<Host> Hosts { get; set; } = [];
    /// <summary>The device that goes first: "" when the buds decide by themselves, else its id. Null until they have said.</summary>
    public string? Prefer { get; set; }
    /// <summary>The device the sound comes from right now.</summary>
    public Host? On => Hosts.Where(h => h.Connected && (h.Main || h.Playing)).MaxBy(h => (h.Main ? 2 : 0) + (h.Playing ? 1 : 0));

    /// <summary>Whether the buds know a command, by the list they gave on connecting. The Nord Buds 4 Pro were tried one command at a time instead.</summary>
    public bool Can(ushort cmd) => Nt || Sy || cmd switch
    {
        0x0105 => Has(0), 0x0108 or 0x0401 => Has(3), 0x0109 => Has(4), 0x0400 => Has(5), 0x0403 => Has(7), 0x010C or 0x0404 => Has(8), 0x010F or 0x0406 => Has(10),
        0x0114 => Has(17) && Has(37), // buds without the newer codec command answer this one wrongly
        0x0205 => Has(22), 0x0112 => Has(29), 0x0122 or 0x0418 => Has(34), 0x0124 or 0x041B => Has(38), 0x012B or 0x0423 => Has(49), 0x0130 or 0x0427 => Has(57), 0x0132 or 0x0429 => Has(59),
        _ => true,
    };
    private bool Has(int bit) => Own || bit / 8 < _can.Length && (_can[bit / 8] >> bit % 8 & 1) != 0;

    /// <summary>The switches worth asking for. Head tracking for 3D audio needs a phone on buds that don't do it by themselves.</summary>
    public byte[] Switchable() => [.. _model.Switches.Where(id => id != 0x1B || Has(43))];
    public int? Bit(string mode) => _model.Modes.Where(m => m.Name == mode).Select(m => (int?)m.Bit).FirstOrDefault();

    /// <summary>Applies one reply (0x81xx, status byte first) or push. False when the message says nothing we show.</summary>
    public bool Apply(ushort cmd, byte[] d)
    {
        lock (this)
        try { return Read(cmd, d); }
        catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException or ArgumentException) { return false; } // short message
    }

    /// <summary>JSON for the window, taken while no message is being applied.</summary>
    public string Json() { lock (this) return System.Text.Json.JsonSerializer.Serialize(this, App.Json); }

    private bool Read(ushort cmd, byte[] d)
    {
        if (d.Length == 0) return false;
        if (Nt) return ReadNt(cmd, d);
        if (Sy) return ReadSy(cmd, d);
        if (cmd == 0x0204)
            return d[0] switch
            {
                1 => Battery(d.AsSpan(1)),
                2 => Wear(d.AsSpan(1)),
                3 => Anc(d.AsSpan(1)),
                5 when _model.Game == 0x06 => Set(() => Switches[0x06] = d[_model.Id is "062410" or "062810" or "063010" or "063410" ? 3 : 1] != 0),
                6 => Devices(d.AsSpan(1)),
                0x0F when (d[1] & 1) != 0 => Set(() => PromptVolume = d[3]),
                0x0F when (d[1] & 4) != 0 => First(d.AsSpan(3)),
                _ => false,
            };
        if (cmd == 0x0503) return Pairs(d);
        if (cmd == 0x0504) return Set(() => Eq = d[0]);
        if (cmd == 0x0506) return Presets(d);
        if (cmd == 0x0508) return Set(() => Bass = (sbyte)d[2]);
        if ((cmd & 0xFF00) != 0x8100 || d[0] != 0) return false;
        var r = d.AsSpan(1);
        switch (cmd & 0x7FFF)
        {
            case 0x0100: _can = r.ToArray(); return true;
            case 0x0103: Product = $"{r[2]:X2}{r[1]:X2}{r[0]:X2}"; _model = Model.Find(Product, called); if (Neck) foreach (int k in new[] { 1, 2 }) Ears[k] = Ears[k] with { Out = true }; return true;
            case 0x0105:
                var t = Encoding.UTF8.GetString(r[1..]).Split(',');
                Firmware = string.Join('.', t.Chunk(3).Where(c => c.Length == 3 && c[1] == "2").Select(c => c[2]));
                return true;
            case 0x0106: return Battery(r);
            case 0x0109: return Wear(r);
            case 0x010C: return Anc(r);
            case 0x010D: return Pairs(r);
            case 0x010F: Eq = r[0]; return true;
            case 0x0122: return Presets(r);
            case 0x0124: Bass = (sbyte)r[2]; return true;
            case 0x0114: Codec = r[0] switch { 1 => "SBC", 2 => "AAC", 3 => "LDAC", 7 or 8 => "LHDC", _ => null }; return true;
            case 0x012B: GameSound = r[0]; return true;
            case 0x0130: PromptVolume = r[0]; return true;
            case 0x0112: return Devices(r);
            case 0x0132: return r[0] == 2 && First(r[1..]);
            case 0x0108:
                if (r[0] == 0) return false;
                var g = new List<Gesture>();
                for (int i = 0; i < r[0]; i++) g.Add(new(r[1 + i * 4], r[2 + i * 4], r[3 + i * 4], r[4 + i * 4]));
                Gestures = g;
                return true;
        }
        return false;
    }

    private static bool Set(Action a) { a(); return true; }

    /// <summary>Applies one message of the Fast Pair stream.</summary>
    public bool Hear(byte group, byte code, byte[] d)
    {
        lock (this)
        {
            if ((group, code) == (3, 3) && d.Length > 0) // left, right, case. The spec has no word on headphones with one battery, so take one byte or one known number as that
            {
                if (d.Length > 1 && (!_worn || d.Skip(1).Any(b => (b & 0x7F) <= 100))) _one = false;
                return _one ? One(d[0]) : Battery([(byte)Math.Min(d.Length, 3), .. d.Take(3).SelectMany((b, i) => new[] { (byte)(i + 1), b })]);
            }
            if ((group, code) == (8, 0x13) && d.Length > 3 && (d[3] switch { 0x80 => "clear", 0x40 => "adaptive", 0x20 => "off", 0x08 => "max", _ => null }) is { } mode) { Noise = mode; return true; }
            return false;
        }
    }
    /// <summary>The one number Windows keeps for a headset.</summary>
    public bool Hear(int percent) { lock (this) return _one && percent != Ears[1].Level && One((byte)percent); }
    private bool One(byte raw) { Ears[2] = Ears[2] with { Out = true }; return Battery([1, 1, raw]); }

    private bool Battery(ReadOnlySpan<byte> r)
    {
        for (int i = 0; i < r[0]; i++)
        {
            int part = r[1 + i * 2], raw = r[2 + i * 2], level = raw & 0x7F;
            // Level 0 means "not known" (the case with its lid shut), so the last reading stays.
            if (level is > 0 and <= 100 && Ears.TryGetValue(part, out var e)) Ears[part] = e with { Level = level, Charging = (raw & 0x80) != 0, Out = Neck || (Can(0x0109) ? e.Out : part < 3 && raw < 0x80) }; // some never say whether they are in the case; charging is as good as a yes
        }
        return r[0] > 0;
    }

    private bool Wear(ReadOnlySpan<byte> r)
    {
        for (int i = 0; i < r[0]; i++)
        {
            int part = r[1 + i * 2], bits = r[2 + i * 2];
            if (Ears.TryGetValue(part, out var e)) Ears[part] = e with { Out = (bits & 3) != 0, Worn = Wears && (bits & 2) != 0 };
        }
        return r[0] > 0;
    }

    private bool Anc(ReadOnlySpan<byte> r)
    {
        int mask = r[2] | (r.Length > 3 ? r[3] << 8 : 0);
        if (r[0] == 1 && r[1] == 1) { Noise = _model.Mode(mask) ?? Noise; return true; }
        if (r[0] == 2 && r[1] == 1) { Cycle = mask; return true; }
        if (r[0] == 4 && r[1] == 1) { SmartLevel = _model.Mode(mask & -mask); return true; }
        return false;
    }

    private bool Pairs(ReadOnlySpan<byte> r)
    {
        for (int i = 0; i < r[0]; i++) Switches[r[1 + i * 2]] = r[2 + i * 2] != 0;
        return true;
    }

    private bool Presets(ReadOnlySpan<byte> r)
    {
        var list = new List<Preset>();
        int at = 1;
        for (int i = 0; i < r[0]; i++)
        {
            int id = r[at + 3], n = r[at + 4];
            var name = Encoding.UTF8.GetString(r.Slice(at + 5, n));
            at += 5 + n;
            var gains = new int[r[at++]];
            for (int b = 0; b < gains.Length; b++, at += 3) gains[b] = (sbyte)r[at + 2];
            list.Add(new(id, name, gains));
        }
        Custom = list;
        Room = _model.Curves;
        return true;
    }

    private bool Devices(ReadOnlySpan<byte> r)
    {
        var list = new List<Host>();
        int at = 1;
        for (int i = 0; i < r[0]; i++)
        {
            int len = r[at + 6], state = r[at + 7], flags = r[at + 8], n = r[at + 9];
            list.Add(new(Id(r.Slice(at, 6), true), Encoding.UTF8.GetString(r.Slice(at + 10, n)), state == 2, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0));
            at += 7 + len;
        }
        if (list.SequenceEqual(Hosts)) return false; // asked for every other second, so only a change is news
        Hosts = list;
        return true;
    }

    private static string Id(ReadOnlySpan<byte> mac, bool turn) { var a = mac.ToArray(); if (turn) Array.Reverse(a); return Convert.ToHexString(a); }

    private bool First(ReadOnlySpan<byte> r)
    {
        // The two messages that carry this write the address in opposite orders, so take the one that names a device we know.
        string there = r[0] == 0 ? "" : Id(r.Slice(1, 6), false), back = r[0] == 0 ? "" : Id(r.Slice(1, 6), true);
        Prefer = Hosts.Any(h => h.Id == back) ? back : there;
        return true;
    }
}

/// <summary>Keeps one control link to the buds and turns requests into writes that are read back.</summary>
public sealed partial class Buds : IDisposable
{
    /// <summary>The function a gesture gets while the PC answers it: nothing on the buds themselves.</summary>
    public const int Hush = 0;

    /// <summary>Before the first connection it goes by the pair Windows knows, so the right buds are on screen from the start.</summary>
    public State State { get; private set; } = Usual();
    private static State Usual() => Bt.Paired(false) is [var (_, name), ..] ? new(name, !Bt.Ours(name)) : new("");
    public event Action? Changed;
    /// <summary>A bud was touched: which one (1 left, 2 right) and how (1 to 3 taps, 4 a hold).</summary>
    public event Action<int, int>? Tapped;
    /// <summary>They are here, though they may still be answering.</summary>
    public bool Linked { get; private set; }

    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private nuint _socket = Bt.None;
    private byte _seq;
    private sealed record Pending(ushort Cmd, byte Seq, TaskCompletionSource<byte[]> Done);
    private volatile Pending? _waiting;
    private volatile bool _mute, _heard; // mute: the link opened, but it isn't one that answers us

    public void Start() => new Thread(Run) { IsBackground = true, Name = "buds" }.Start();

    private void Run()
    {
        int missed = 0; // buds without a control service, or busy with another app: ask less and less often, it costs their battery
        while (!_stop.IsCancellationRequested)
        {
            var here = Tuner.Testing ? [] : Bt.Paired(true);
            if (here.Count == 0) Plugged();
            missed = here.Count == 0 ? 0 : missed + 1;
            // Only dial buds that are already connected: dialling absent ones would page them away from the phone.
            foreach (var (address, name) in here)
            {
                var s = Bt.Ours(name) ? Bt.Open(address, name) : Bt.None;
                _mute = false;
                _address = address;
                if (s != Bt.None) Serve(s, name);
                else if (Bt.Ours(name) && missed <= 10) continue;
                if (s == Bt.None || _mute) Listen(address, name); // the battery at least
                missed = 0;
                break;
            }
            _stop.Token.WaitHandle.WaitOne(missed > 10 ? 15_000 : 1000); // asks Windows, not the radio
        }
    }

    /// <summary>Headphones on a cable or a USB stick. A Bluetooth pair goes first while it is connected, because that one has something to tell.</summary>
    private void Plugged()
    {
        var now = Audio.Plugged();
        if (now is { Worn: true })
        {
            State = new State(now.Name, true) { Bare = true, Connected = true };
            foreach (int k in new[] { 1, 2 }) State.Ears[k] = State.Ears[k] with { Out = true };
            Linked = true;
            Changed?.Invoke();
            while (!_stop.Token.WaitHandle.WaitOne(1000) && (Tuner.Testing || Bt.Paired(true).Count == 0) && Audio.Plugged() == now) { }
            Linked = false;
            State = Usual();
            Changed?.Invoke();
        }
        else if (State.Maybe != now?.Key) { State.Maybe = now?.Key; Changed?.Invoke(); }
    }

    internal void Serve(nuint s, string name)
    {
        _socket = s;
        Linked = true;
        _heard = false;
        State = new State(name);
        _seq = 0; // Sony's start counting at nought on every link
        var reader = new Reader(State.Nt, State.Sy);
        var chunk = new byte[2048];
        _ = Task.Run(ReadAll);
        _ = Task.Run(() => Watch(s));
        for (int n; (n = Bt.recv(s, chunk, chunk.Length, 0)) > 0;)
            foreach (var m in reader.Feed(chunk.AsSpan(0, n))) { _heard = true; Receive(m); }
        _waiting?.Done.TrySetCanceled();
        Leave();
    }

    private void Leave()
    {
        var s = _socket;
        _socket = Bt.None;
        if (s != Bt.None) Bt.closesocket(s);
        Linked = State.Connected = false;
        Changed?.Invoke();
    }

    /// <summary>Headphones without a control link: hears what they tell by themselves, and else asks Windows for the one number it has. Ends when they leave, or when buds with a control link come.</summary>
    private void Listen(ulong address, string name)
    {
        var state = State = new State(name, true);
        Linked = true;
        var inbox = new List<byte>();
        var chunk = new byte[512];
        long start = Environment.TickCount64, dial = 0, again = _mute ? long.MaxValue : start + 60_000;
        while (!_stop.IsCancellationRequested && Bt.Paired(true) is [var (first, _), ..] && first == address)
        {
            if (_socket == Bt.None && Environment.TickCount64 >= dial)
            {
                _socket = Bt.Open(address, Bt.Stream, out bool offered);
                dial = Environment.TickCount64 + (offered ? 30_000 : 300_000);
                inbox.Clear();
                Send(FastPair.Frame(8, 0x11)); // which noise mode is on; the rest comes unasked
            }
            if (Bt.Ours(name) && Environment.TickCount64 >= again)
            {
                again = Environment.TickCount64 + 60_000;
                if (Bt.Open(address, name) is var s && s != Bt.None) { Leave(); Serve(s, name); return; } // their own link works after all
            }
            bool heard = false, open = _socket != Bt.None;
            state.Streams = open;
            if (!open) heard = Bt.Battery(address) is { } percent && state.Hear(percent);
            else if (Bt.Ready(_socket, 1000))
            {
                int n = Bt.recv(_socket, chunk, chunk.Length, 0);
                if (n <= 0) { Bt.closesocket(_socket); _socket = Bt.None; continue; }
                inbox.AddRange(chunk.AsSpan(0, n));
                foreach (var (group, code, data) in FastPair.Take(inbox))
                    if (group == 0xFF) _ack?.TrySetResult(code == 1);
                    else heard |= state.Hear(group, code, data);
            }
            if (!state.Connected && (state.Ears.Values.Any(e => e.Level != null) || Environment.TickCount64 - start > 4000)) heard = state.Connected = true; // a moment, so that the first picture has the numbers
            if (heard) Changed?.Invoke();
            if (!open) _stop.Token.WaitHandle.WaitOne(1000);
        }
        Leave();
    }

    private volatile TaskCompletionSource<bool>? _ack;

    private void Receive(Msg m)
    {
        if (State.Sy) { ReceiveSy(m); return; }
        if (_waiting is { } w && m.Cmd == w.Cmd && (m.Seq == w.Seq || State.Loose))
        {
            if (State.Apply(m.Cmd, m.Data)) Changed?.Invoke();
            w.Done.TrySetResult(m.Data);
            return;
        }
        if (State.Nt)
        {
            if (m.Cmd == 0xE002) _ = Ask(0xC00A); // it only tells one bud right
            else if (m.Cmd == 0xE00E) _ = ReadHosts();
            else if (State.Apply(m.Cmd, m.Data)) Changed?.Invoke();
            return;
        }
        // The buds ask for the time on connect, and some firmware drops the link when nobody answers.
        if (m.Cmd == 0x0500)
        {
            var now = new byte[5];
            BinaryPrimitives.WriteUInt32LittleEndian(now.AsSpan(1), (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            Send(Wire.Frame(0x8500, m.Seq, now));
        }
        else if (m.Cmd == 0x050C) Send(Wire.Frame(0x850C, m.Seq, 0, 1, 0));
        else if (m.Cmd == 0x0204 && m.Data is [0xF1, var dev, not 6, > 0 and < 5 and var act, ..]) Tapped?.Invoke(dev, act);
        else if (State.Apply(m.Cmd, m.Data)) Changed?.Invoke();
    }

    /// <summary>These buds don't announce that the sound moved to another device, so ask while two are connected and a bud is in use.</summary>
    private async Task Watch(nuint s)
    {
        while (_socket == s && !_stop.IsCancellationRequested)
        {
            await Task.Delay(1500);
            if (State.Sy) { await Task.Delay(60_000); if (_socket == s) foreach (var (cmd, p) in State.Batteries()) await Ask(cmd, p); }
            else if (State.Nt) { await Task.Delay(1500); if (State is { Connected: true, Seated: true }) await Ask(0xC00A); }
            else if (State.Connected && State.Hosts.Count(h => h.Connected) != 1 && (State.Ears[1].Out || State.Ears[2].Out)) await Ask(0x0112);
        }
    }

    private void Send(byte[] f) { if (_socket != Bt.None) Bt.send(_socket, f, f.Length, 0); }

    private async Task<byte[]?> Ask(ushort cmd, params byte[] p)
    {
        await _turn.WaitAsync();
        try
        {
            if (_socket == Bt.None || State.Any || !State.Can(cmd)) return null; // other makers' headphones never get one of our commands
            if (State.Sy) return await Say(cmd, p);
            _seq = (byte)(_seq % 0xBF + 1);
            var done = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiting = new((ushort)(State.Nt ? cmd & 0x7FFF : cmd | 0x8000), _seq, done);
            Send(State.Nt ? NtWire.Frame(cmd, _seq, p) : Wire.Frame(cmd, _seq, p));
            return await done.Task.WaitAsync(TimeSpan.FromSeconds(1.5));
        }
        catch (Exception e) when (e is TimeoutException or TaskCanceledException) { return null; }
        finally { _waiting = null; _turn.Release(); }
    }

    /// <summary>The link opened, but nobody on it answers: hang up.</summary>
    private bool Deaf()
    {
        if (_heard || _socket is var s && s == Bt.None) return false;
        _mute = true;
        Bt.closesocket(s);
        return true;
    }

    public async Task ReadAll()
    {
        if (State.Nt) { await ReadAllNt(); return; }
        if (State.Sy) { await ReadAllSy(); return; }
        if (await Ask(0x0100) == null) await Ask(0x0100); // everything else hangs on it
        await Ask(0x0103);
        var offered = await Ask(0x0200);
        if (Deaf()) return;
        if (offered is { Length: > 2 })
        {
            byte[] codes = [.. offered.Skip(2).Where(c => c is 1 or 2 or 3 or 0xF1)];
            State.Taps = codes.Contains((byte)0xF1);
            if (State.Can(0x0205)) await Ask(0x0205, [(byte)codes.Length, .. codes]);
            else foreach (var c in codes) await Ask(0x0201, c);
        }
        await Ask(0x0105);
        await Ask(0x0106);
        await Ask(0x0109);
        await ReadNoise();
        await Ask(0x010C, 4, 1);
        await Ask(0x010C, 2, 1);
        await ReadSwitches();
        await ReadEq();
        await Ask(0x0124);
        await Ask(0x0114);
        await Ask(0x012B);
        await Ask(0x0130);
        await Ask(0x0108);
        await Ask(0x0112);
        await Ask(0x0132, 2);
        State.Connected = _socket != Bt.None;
        Changed?.Invoke();
    }

    private Task ReadNoise() => State.Sy ? Ask(0x0C66, State.Hush) : State.Nt ? Ask(0xC01E, 3) : Ask(0x010C, 1, 1);
    private Task ReadSwitches()
    {
        var ids = State.Switchable(); // only what this model has: a long list drops the link on some
        return Ask(0x010D, [(byte)(ids.Length + 1), 0x05, .. ids]); // 05 is always asked first
    }
    private async Task ReadEq() { if (State.Nt) { await ReadEqNt(); return; } if (State.Sy) { await Ask(0x0C56, State.Shape(0)[0]); return; } await Ask(0x010F); await Ask(0x0122); }

    /// <returns>Null when the buds accepted it, else a sentence for the person.</returns>
    private async Task<string?> Write(ushort cmd, params byte[] p)
    {
        if (!State.Connected) return "The buds aren't connected to this PC.";
        if (!State.Can(cmd)) return "These buds can't do that.";
        var r = await Ask(cmd, p);
        return r is not { Length: > 0 } ? "The buds didn't answer. Try again."
            : r[0] switch
            {
                0 => null,
                0x02 => "The buds can't do that right now.",
                0x0E => "Put a bud in your ear first.",
                _ => $"The buds refused (code {r[0]:X2}).",
            };
    }

    public async Task<string?> Noise(string mode)
    {
        if (State.Bit(mode) is not { } bit) return "These buds don't have that noise mode.";
        if (State.Sy && State.Quiet(mode) == null) return "They don't have that noise mode.";
        var e = State.Sy ? await Put(0x0C68, State.Quiet(mode)!) : State.Nt ? await Put(0xF00F, 1, (byte)bit, 0) : await Write(0x0404, [1, 1, .. Mask(1 << bit)]);
        await ReadNoise();
        if (e == null && State.Noise != mode) { await Task.Delay(300); await ReadNoise(); } // some still report the old mode for a moment
        return e;
    }

    private static byte[] Mask(int bits) => bits > 0xFF ? [(byte)bits, (byte)(bits >> 8)] : [(byte)bits];

    /// <summary>Which modes a long hold steps through. Nothing's buds keep that for each hold by itself.</summary>
    public async Task<string?> HoldCycle(int mask, int dev, int act)
    {
        mask &= State.Stops.Sum(s => s.Bit);
        if (int.PopCount(mask) < 2) return "Keep at least two modes.";
        if (State.Nt) return await TouchNt(dev, act, 8, mask);
        if (State.Sy) { var no = await Put(0x0C68, State.Step(mask)!); await Ask(0x0C66, 0x30); return no; }
        var e = await Write(0x0404, [2, 1, .. Mask(mask)]);
        await Ask(0x010C, 2, 1);
        return e;
    }

    public async Task<string?> Switch(int id, bool on)
    {
        if (State.Nt) return await SwitchNt(id, on);
        if (State.Sy) return await SwitchSy(id, on);
        if (!State.Switchable().Contains((byte)id)) return "That switch isn't available.";
        var e = await Write(0x0403, (byte)id, (byte)(on ? 1 : 0));
        await ReadSwitches();
        if (e == null && State.Switches.GetValueOrDefault(id) != on)
        {
            await Task.Delay(1100); // game mode lands about a second after its reply
            await ReadSwitches();
            if (State.Switches.GetValueOrDefault(id) != on) e = "The buds accepted it but didn't change.";
        }
        return e;
    }

    public async Task<string?> SelectEq(int id)
    {
        if (State.Nt) return await SelectNt(id);
        if (State.Sy) return await SelectSy(id);
        var e = State.Custom.Find(c => c.Id == id) is { } mine
            ? await Write(0x0418, Curve(2, mine))
            : State.Sounds.Any(s => s.Id == id) ? await Write(0x0406, (byte)id) : "That preset no longer exists.";
        await ReadEq();
        return e;
    }

    /// <summary>Saves a curve on the buds and selects it. Id 0 makes a new one.</summary>
    public async Task<string?> SaveEq(Preset p)
    {
        if (State.Nt) return await SaveNt(p);
        if (State.Sy) return await SaveSy(p.Id, p.Gains);
        if (p.Gains.Length != State.Bands.Length) return $"A curve needs {State.Bands.Length} points.";
        if (p.Id == 0 && State.Custom.Count >= State.Room) return $"The buds hold {(State.Room == 2 ? "two" : "three")} curves. Delete one first.";
        var before = State.Custom.Select(c => c.Id).ToHashSet();
        var e = await Write(0x0418, Curve((byte)(p.Id == 0 ? 1 : 2), p));
        await ReadEq();
        // Creating doesn't always select, so select the new one.
        if (e == null && p.Id == 0 && State.Custom.Find(c => !before.Contains(c.Id)) is { } made && State.Eq != made.Id) return await SelectEq(made.Id);
        return e;
    }

    public async Task<string?> DeleteEq(int id)
    {
        if (State.Custom.Find(c => c.Id == id) is not { } p) return "That curve no longer exists.";
        var e = await Write(0x0418, Curve(3, p));
        await ReadEq(); // the buds renumber the rest
        return e;
    }

    public static byte[] Curve(byte action, Preset p)
    {
        // 20 bytes is the longest name the buds keep; cut on a character, not inside one.
        var name = p.Name.Trim();
        if (name.Length == 0) name = "My curve";
        while (Encoding.UTF8.GetByteCount(name) > 20) name = name[..^1];
        var n = Encoding.UTF8.GetBytes(name);
        var o = new List<byte> { action, 0xFA, 6, (byte)(action == 1 ? 0 : p.Id), (byte)n.Length };
        o.AddRange(n);
        o.Add((byte)p.Gains.Length);
        var bands = p.Gains.Length == 10 ? Model.Ten : Model.Six;
        for (int i = 0; i < p.Gains.Length; i++)
            o.AddRange([(byte)bands[i], (byte)(bands[i] >> 8), (byte)(sbyte)Math.Clamp(p.Gains[i], -6, 6)]);
        return [.. o];
    }

    public async Task<string?> BassLevel(int level)
    {
        if (State.Sy) return State.Custom.Find(c => c.Id == State.Eq) is { } c ? await SaveSy(c.Id, c.Gains, level) : "Pick one of your own curves first.";
        if (State.Nt)
        {
            var said = await Put(0xF051, (byte)(State.Switches.GetValueOrDefault(29) ? 1 : 0), Raw(Math.Clamp(level, 1, State.BassRange[1])));
            await ReadSwitch(29);
            return said;
        }
        var e = await Write(0x041B, 0xFB, 5, (byte)(sbyte)Math.Clamp(level, -5, 5));
        await Ask(0x0124);
        return e;
    }

    public async Task<string?> GameSound(int type)
    {
        var e = await Write(0x0423, (byte)(type == 0 ? 0 : 3), 1);
        await Ask(0x012B);
        await ReadSwitches();
        return e;
    }

    public async Task<string?> PromptVolume(int level)
    {
        var e = await Write(0x0427, (byte)Math.Clamp(level, 1, 10));
        await Ask(0x0130);
        return e;
    }

    /// <summary>The buds take the whole gesture table at once, so the other entries are sent back unchanged.</summary>
    public async Task<string?> SetGesture(int dev, int act, int fn)
    {
        if (State.Nt) return await TouchNt(dev, act, fn);
        if (State.Sy) return act == 1 ? await TouchSy(dev, fn) : null;
        await Ask(0x0108);
        var table = State.Gestures.Select(g => g.Dev == dev && g.Act == act && g.Button != 6 ? g with { Fn = fn } : g).ToList();
        if (table.SequenceEqual(State.Gestures)) return null;
        var e = await Write(0x0401, [(byte)table.Count, .. table.SelectMany(g => new[] { (byte)g.Dev, (byte)g.Button, (byte)g.Act, (byte)g.Fn })]);
        await Ask(0x0108);
        return e ?? (State.Gestures.Any(g => g.Dev == dev && g.Act == act && g.Button != 6 && g.Fn == fn) ? null : "The buds didn't keep that gesture.");
    }

    /// <summary>Which device goes first; "" leaves it to the buds.</summary>
    public async Task<string?> Prefer(string id)
    {
        var e = id == "" ? await Write(0x0429, 4, 0) : Address(id) is { } mac ? await Write(0x0429, [4, 1, .. mac]) : "That device is no longer paired.";
        await Ask(0x0132, 2);
        return e;
    }

    /// <summary>Connects the buds to another paired device, or lets go of it.</summary>
    public async Task<string?> Link(string id, bool on)
    {
        if (Address(id) is not { } mac) return "That device is no longer paired.";
        var e = State.Sy ? await Put(0x0E3C, State.Peer(id, on)) : State.Nt ? await Put(0xF01B, [(byte)(on ? 1 : 0), .. mac]) : await Write(0x0429, [(byte)(on ? 1 : 2), .. mac]);
        for (int i = 0; e == null && i < 12 && State.Hosts.Find(h => h.Id == id)?.Connected != on; i++) { await Task.Delay(500); if (State.Sy) await Ask(0x0E36, State.Peer(id, on)[0]); else if (State.Nt) await ReadHosts(); else await Ask(0x0112); }
        return e ?? (State.Hosts.Find(h => h.Id == id)?.Connected == on ? null : on ? "It didn't answer. Is its Bluetooth on?" : "The buds are still connected to it.");
    }

    private byte[]? Address(string id) => State.Hosts.Any(h => h.Id == id) ? Convert.FromHexString(id) : null;

    /// <summary>The ring is loud, so it never starts while a bud is in an ear.</summary>
    public async Task<string?> Ring(bool on)
    {
        if (State.Any)
        {
            var ack = _ack = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Send(FastPair.Frame(4, 1, (byte)(!on ? 0 : State.Neck ? 1 : 3), 30)); // it stops by itself after half a minute
            return await Task.WhenAny(ack.Task, Task.Delay(1500)) == ack.Task && await ack.Task ? null : on ? "They didn't answer. Not every pair can ring." : null;
        }
        if (State.Sy) return await RingSy(on);
        if (on)
        {
            await Ask(State.Nt ? (ushort)0xC00A : (ushort)0x0109);
            if (State.Ears[1].Worn || State.Ears[2].Worn) return $"Take {(State.Over ? "them off" : "both buds out")} first. The ring is loud.";
        }
        if (State.Nt) return await RingNt(on);
        return await Write(0x0400, (byte)(on ? 1 : 0));
    }

    public void Dispose()
    {
        _stop.Cancel();
        if (_socket != Bt.None) Bt.closesocket(_socket);
    }
}

/// <summary>Windows Bluetooth: finds connected buds and opens the RFCOMM socket by service id. .NET has no Bluetooth socket.</summary>
internal static class Bt
{
    public static readonly nuint None = nuint.MaxValue;
    private static readonly Guid Control = new("0000079A-D102-11E1-9B23-00025B00A5A5"), Older = new("00001107-D102-11E1-9B23-00025B00A5A5"), Nothing = new("AEAC4A03-DFF5-498F-843A-34487CF133EB"), Sony = new("956C7B26-D49A-4BA8-B03F-B17D393CB6E2"), SonyOlder = new("96CC203E-5068-46AD-B32D-E316F5E069BA"), Serial = new("00001101-0000-1000-8000-00805F9B34FB");
    public static readonly Guid Stream = new("DF21FE2C-2515-4FDB-8886-F12C4D67927C");
    // Known limit: matched by name; renamed buds need EARMARK_NAME set, or only show their battery.
    private static readonly string? Name = Environment.GetEnvironmentVariable("EARMARK_NAME") is { Length: > 0 } n ? n : null;
    /// <summary>Whether a device, or its sound as Windows names it, belongs to buds this app can control.</summary>
    public static bool Ours(string name) => Name is { } n ? name.Contains(n, StringComparison.OrdinalIgnoreCase) : Model.Ours(name);

    static Bt() => WSAStartup(0x0202, new byte[512]);

    /// <summary>The buds this app can control first, then headphones of any other maker.</summary>
    public static List<(ulong Address, string Name)> Paired(bool connected)
    {
        var found = new List<(ulong, string)>();
        var q = new Search { Size = Marshal.SizeOf<Search>(), Authenticated = 1, Remembered = 1, Connected = 1 };
        var d = new Device { Size = Marshal.SizeOf<Device>(), Name = "" };
        var h = BluetoothFindFirstDevice(ref q, ref d);
        if (h == 0) return found;
        do if ((d.Connected != 0 || !connected) && (d.Class >> 8 & 31) == 4 && (Ours(d.Name) || (d.Class >> 2 & 63) is 1 or 6)) found.Add((d.Address, d.Name)); // class 4 is sound: a OnePlus phone isn't buds. 1 and 6 in it are worn on the head, the others are speakers and cars
        while (BluetoothFindNextDevice(h, ref d));
        BluetoothFindDeviceClose(h);
        return [.. found.OrderBy(x => !Ours(x.Item2))];
    }

    /// <summary>The control link. Some realme buds have it under another number; on other makes the plain one belongs to the chip.</summary>
    public static nuint Open(ulong address, string name)
    {
        foreach (var service in Model.Find(null, name) is { Sy: true } ? [Sony, SonyOlder] : Model.Find(null, name).Nt ? [Nothing] : name.Contains("realme", StringComparison.OrdinalIgnoreCase) ? new[] { Control, Older, Serial } : [Control])
            if (Open(address, service, out bool offered) is var s && (s != None || offered)) return s;
        return None;
    }

    /// <param name="offered">False when they said that they have no such service.</param>
    public static nuint Open(ulong address, Guid service, out bool offered)
    {
        offered = true;
        var s = socket(32, 1, 3); // AF_BTH, SOCK_STREAM, BTHPROTO_RFCOMM
        if (s == None) return None;
        var to = new byte[30]; // SOCKADDR_BTH: family, address, service id, port 0 = look it up
        BinaryPrimitives.WriteUInt16LittleEndian(to, 32);
        BinaryPrimitives.WriteUInt64LittleEndian(to.AsSpan(2), address);
        service.TryWriteBytes(to.AsSpan(10));
        if (connect(s, to, to.Length) == 0) return s;
        offered = Marshal.GetLastPInvokeError() != 10049;
        closesocket(s);
        return None;
    }

    /// <summary>Whether something has arrived, or the link has ended, within this time.</summary>
    public static bool Ready(nuint s, int ms) { var p = new Poll { Socket = s, Wanted = 0x0100 }; return WSAPoll(ref p, 1, ms) != 0; }

    /// <summary>The battery Windows itself has heard of, from headsets that tell it over the hands-free link.</summary>
    public static int? Battery(ulong address)
    {
        if (CM_Get_Device_ID_List_Size(out int n, "BTHENUM", 1) != 0) return null;
        var all = new char[n];
        if (CM_Get_Device_ID_List("BTHENUM", all, n, 1) != 0) return null;
        var key = new PropertyKey { Set = new("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), Id = 2 };
        foreach (var id in new string(all).Split('\0').Where(x => x.Contains($"{address:X12}", StringComparison.OrdinalIgnoreCase)))
        {
            var level = new byte[1];
            int size = 1;
            if (CM_Locate_DevNode(out uint node, id, 0) == 0 && CM_Get_DevNode_Property(node, ref key, out _, level, ref size, 0) == 0 && level[0] is > 0 and <= 100) return level[0];
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Poll { public nuint Socket; public short Wanted, Got; }
    [StructLayout(LayoutKind.Sequential)] private struct PropertyKey { public Guid Set; public int Id; }
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_List_SizeW")] private static extern int CM_Get_Device_ID_List_Size(out int len, string filter, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_ListW")] private static extern int CM_Get_Device_ID_List(string filter, [Out] char[] all, int len, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")] private static extern int CM_Locate_DevNode(out uint node, string id, int flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW")] private static extern int CM_Get_DevNode_Property(uint node, ref PropertyKey key, out int type, byte[] value, ref int size, int flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct Search { public int Size, Authenticated, Remembered, Unknown, Connected, Inquire; public byte Timeout; public nint Radio; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Device
    {
        public int Size; public ulong Address; public uint Class; public int Connected, Remembered, Authenticated;
        public long Seen1, Seen2, Used1, Used2;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name;
    }

    [DllImport("bluetoothapis.dll", CharSet = CharSet.Unicode)] private static extern nint BluetoothFindFirstDevice(ref Search q, ref Device d);
    [DllImport("bluetoothapis.dll", CharSet = CharSet.Unicode)] private static extern bool BluetoothFindNextDevice(nint h, ref Device d);
    [DllImport("bluetoothapis.dll")] private static extern bool BluetoothFindDeviceClose(nint h);
    [DllImport("ws2_32.dll")] private static extern int WSAPoll(ref Poll p, int n, int ms);
    [DllImport("ws2_32.dll")] private static extern int WSAStartup(ushort v, byte[] data);
    [DllImport("ws2_32.dll")] private static extern nuint socket(int af, int type, int proto);
    [DllImport("ws2_32.dll", SetLastError = true)] private static extern int connect(nuint s, byte[] to, int len);
    [DllImport("ws2_32.dll")] public static extern int send(nuint s, byte[] b, int len, int flags);
    [DllImport("ws2_32.dll")] public static extern int recv(nuint s, byte[] b, int len, int flags);
    [DllImport("ws2_32.dll")] public static extern int closesocket(nuint s);
}
