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
public sealed class Reader
{
    private readonly List<byte> _buf = [], _slices = [];

    public List<Msg> Feed(ReadOnlySpan<byte> data)
    {
        _buf.AddRange(data);
        var found = new List<Msg>();
        while (_buf.Count > 0)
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
        if (m.Count < 5 || 5 + (m[3] | m[4] << 8) != m.Count) return;
        found.Add(new Msg((ushort)(m[0] | m[1] << 8), m[2], [.. m.Skip(5)]));
    }
}

public sealed record Ear(int? Level, bool Charging, bool Worn, bool Out);
public sealed record Preset(int Id, string Name, int[] Gains);
public sealed record Gesture(int Dev, int Button, int Act, int Fn);
public sealed record Host(string Name, bool Connected, bool ThisPc);

/// <summary>What the buds last reported. Only replies and pushes change it, never a write.</summary>
public sealed class State
{
    public static readonly string[] BuiltIn = ["Balanced", "Bass", "Serenade"]; // the place is the id; names as HeyMelody shows them for this model
    public static readonly int[] Bands = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    public bool Connected { get; set; }
    public string? Product { get; set; }
    public string? Firmware { get; set; }
    public Dictionary<int, Ear> Ears { get; } = new() { [1] = new(null, false, false, false), [2] = new(null, false, false, false), [3] = new(null, false, false, false) };
    public string? Noise { get; set; }
    public string? SmartLevel { get; set; }
    public int Cycle { get; set; }
    public int? Eq { get; set; }
    /// <summary>The curve by name, because the buds renumber curves.</summary>
    public string? EqName => Eq is { } id ? Custom.Find(c => c.Id == id)?.Name ?? BuiltIn.ElementAtOrDefault(id) : null;
    public List<Preset> Custom { get; set; } = [];
    public int Bass { get; set; }
    public Dictionary<int, bool> Switches { get; } = [];
    public string? Codec { get; set; }
    public int GameSound { get; set; }
    public int PromptVolume { get; set; }
    public List<Gesture> Gestures { get; set; } = [];
    public List<Host> Hosts { get; set; } = [];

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
        if (cmd == 0x0204)
            return d[0] switch
            {
                1 => Battery(d.AsSpan(1)),
                2 => Wear(d.AsSpan(1)),
                3 => Anc(d.AsSpan(1)),
                6 => Devices(d.AsSpan(1)),
                0x0F when (d[1] & 1) != 0 => Set(() => PromptVolume = d[3]),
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
            case 0x0103: Product = $"{r[2]:X2}{r[1]:X2}{r[0]:X2}"; return true;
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

    private bool Battery(ReadOnlySpan<byte> r)
    {
        for (int i = 0; i < r[0]; i++)
        {
            int part = r[1 + i * 2], raw = r[2 + i * 2], level = raw & 0x7F;
            // Level 0 means "not known" (the case with its lid shut), so the last reading stays.
            if (level is > 0 and <= 100 && Ears.TryGetValue(part, out var e)) Ears[part] = e with { Level = level, Charging = (raw & 0x80) != 0 };
        }
        return r[0] > 0;
    }

    private bool Wear(ReadOnlySpan<byte> r)
    {
        for (int i = 0; i < r[0]; i++)
        {
            int part = r[1 + i * 2], bits = r[2 + i * 2];
            if (Ears.TryGetValue(part, out var e)) Ears[part] = e with { Out = (bits & 1) != 0, Worn = (bits & 2) != 0 };
        }
        return r[0] > 0;
    }

    private bool Anc(ReadOnlySpan<byte> r)
    {
        int mask = r[2] | (r.Length > 3 ? r[3] << 8 : 0);
        if (r[0] == 1 && r[1] == 1) { Noise = Mode(mask) ?? Noise; return true; }
        if (r[0] == 2 && r[1] == 1) { Cycle = mask; return true; }
        if (r[0] == 4 && r[1] == 1) { SmartLevel = Mode(mask & -mask); return true; }
        return false;
    }

    private static string? Mode(int raw) => raw switch
    {
        0x01 or 0x08 => "off", 0x02 or 0x10 => "max", 0x20 => "mid", 0x40 => "low", 0x80 => "smart",
        0x04 or 0x100 or 0x200 => "clear", _ => null,
    };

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
        return true;
    }

    private bool Devices(ReadOnlySpan<byte> r)
    {
        var list = new List<Host>();
        int at = 1;
        for (int i = 0; i < r[0]; i++)
        {
            int len = r[at + 6], state = r[at + 7], flags = r[at + 8], n = r[at + 9];
            list.Add(new(Encoding.UTF8.GetString(r.Slice(at + 10, n)), state == 2, (flags & 1) != 0));
            at += 7 + len;
        }
        Hosts = list;
        return true;
    }
}

/// <summary>Keeps one control link to the buds and turns requests into writes that are read back.</summary>
public sealed class Buds : IDisposable
{
    public const string SupportedProduct = "066814"; // OnePlus Nord Buds 4 Pro
    // 05 is always asked first; 1B 3D audio, 1D BassWave, 27 game sound, 28 game mode, 37 Swift Pair.
    private static readonly byte[] SwitchIds = [0x05, 0x04, 0x0B, 0x11, 0x18, 0x06, 0x1B, 0x1D, 0x27, 0x28, 0x37];
    private static readonly byte[] Writable = [0x04, 0x06, 0x11, 0x18, 0x1B, 0x1D, 0x27, 0x28, 0x37];
    private static readonly Dictionary<string, byte> NoiseBits = new()
    { ["off"] = 0x01, ["clear"] = 0x04, ["max"] = 0x10, ["mid"] = 0x20, ["low"] = 0x40, ["smart"] = 0x80 };

    public State State { get; private set; } = new();
    public event Action? Changed;
    /// <summary>The control link is open, though the buds may still be answering.</summary>
    public bool Linked => _socket != Bt.None;

    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private nuint _socket = Bt.None;
    private byte _seq;
    private sealed record Pending(ushort Cmd, byte Seq, TaskCompletionSource<byte[]> Done);
    private volatile Pending? _waiting;

    public void Start() => new Thread(Run) { IsBackground = true, Name = "buds" }.Start();

    private void Run()
    {
        while (!_stop.IsCancellationRequested)
        {
            // Only dial buds that are already connected: dialling absent ones would page them away from the phone.
            foreach (var address in Bt.ConnectedBuds())
            {
                var s = Bt.Open(address);
                if (s == Bt.None) continue;
                Serve(s);
                break;
            }
            _stop.Token.WaitHandle.WaitOne(1000); // asks Windows, not the radio
        }
    }

    private void Serve(nuint s)
    {
        _socket = s;
        State = new State();
        var reader = new Reader();
        var chunk = new byte[2048];
        _ = Task.Run(ReadAll);
        for (int n; (n = Bt.recv(s, chunk, chunk.Length, 0)) > 0;)
            foreach (var m in reader.Feed(chunk.AsSpan(0, n))) Receive(m);
        _socket = Bt.None;
        Bt.closesocket(s);
        _waiting?.Done.TrySetCanceled();
        State.Connected = false;
        Changed?.Invoke();
    }

    private void Receive(Msg m)
    {
        if (_waiting is { } w && m.Cmd == w.Cmd && m.Seq == w.Seq)
        {
            if (State.Apply(m.Cmd, m.Data)) Changed?.Invoke();
            w.Done.TrySetResult(m.Data);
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
        else if (State.Apply(m.Cmd, m.Data)) Changed?.Invoke();
    }

    private void Send(byte[] f) { if (_socket != Bt.None) Bt.send(_socket, f, f.Length, 0); }

    private async Task<byte[]?> Ask(ushort cmd, params byte[] p)
    {
        await _turn.WaitAsync();
        try
        {
            if (_socket == Bt.None) return null;
            _seq = (byte)(_seq % 0xBF + 1);
            var done = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiting = new((ushort)(cmd | 0x8000), _seq, done);
            Send(Wire.Frame(cmd, _seq, p));
            return await done.Task.WaitAsync(TimeSpan.FromSeconds(1.5));
        }
        catch (Exception e) when (e is TimeoutException or TaskCanceledException) { return null; }
        finally { _waiting = null; _turn.Release(); }
    }

    public async Task ReadAll()
    {
        await Ask(0x0100);
        await Ask(0x0103);
        var offered = await Ask(0x0200);
        if (offered is { Length: > 2 })
        {
            byte[] codes = [.. offered.Skip(2).Where(c => c is 1 or 2 or 3)];
            await Ask(0x0205, [(byte)codes.Length, .. codes]);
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
        State.Connected = _socket != Bt.None;
        Changed?.Invoke();
    }

    private Task ReadNoise() => Ask(0x010C, 1, 1);
    private Task ReadSwitches() => Ask(0x010D, [(byte)SwitchIds.Length, .. SwitchIds]);
    private async Task ReadEq() { await Ask(0x010F); await Ask(0x0122); }

    /// <returns>Null when the buds accepted it, else a sentence for the person.</returns>
    private async Task<string?> Write(ushort cmd, params byte[] p)
    {
        if (!State.Connected) return "The buds aren't connected to this PC.";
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
        if (!NoiseBits.TryGetValue(mode, out var bit)) return "Unknown noise mode.";
        var e = await Write(0x0404, 1, 1, bit);
        await ReadNoise();
        return e;
    }

    /// <summary>Which modes a long hold steps through: bit 0 off, bit 1 noise cancelling, bit 2 transparency.</summary>
    public async Task<string?> HoldCycle(int mask)
    {
        if (int.PopCount(mask & 7) < 2) return "Keep at least two modes.";
        var e = await Write(0x0404, 2, 1, (byte)(mask & 7));
        await Ask(0x010C, 2, 1);
        return e;
    }

    public async Task<string?> Switch(int id, bool on)
    {
        if (!Writable.Contains((byte)id)) return "That switch isn't available.";
        var e = await Write(0x0403, (byte)id, (byte)(on ? 1 : 0));
        if (e != null && id == 0x18) e = "Hi-Res needs an LHDC connection. Windows doesn't offer one.";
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
        var e = State.Custom.Find(c => c.Id == id) is { } mine
            ? await Write(0x0418, Curve(2, mine))
            : id is >= 0 and <= 2 ? await Write(0x0406, (byte)id) : "That preset no longer exists.";
        await ReadEq();
        return e;
    }

    /// <summary>Saves a curve on the buds and selects it. Id 0 makes a new one.</summary>
    public async Task<string?> SaveEq(Preset p)
    {
        if (p.Gains.Length != State.Bands.Length) return "A curve needs ten points.";
        if (p.Id == 0 && State.Custom.Count >= 3) return "The buds hold three curves. Delete one first.";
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
        for (int i = 0; i < p.Gains.Length; i++)
            o.AddRange([(byte)State.Bands[i], (byte)(State.Bands[i] >> 8), (byte)(sbyte)Math.Clamp(p.Gains[i], -6, 6)]);
        return [.. o];
    }

    public async Task<string?> BassLevel(int level)
    {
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
        await Ask(0x0108);
        var table = State.Gestures.Select(g => g.Dev == dev && g.Act == act && g.Button != 6 ? g with { Fn = fn } : g).ToList();
        if (table.SequenceEqual(State.Gestures)) return null;
        var e = await Write(0x0401, [(byte)table.Count, .. table.SelectMany(g => new[] { (byte)g.Dev, (byte)g.Button, (byte)g.Act, (byte)g.Fn })]);
        await Ask(0x0108);
        return e ?? (State.Gestures.Any(g => g.Dev == dev && g.Act == act && g.Button != 6 && g.Fn == fn) ? null : "The buds didn't keep that gesture.");
    }

    /// <summary>The ring is loud, so it never starts while a bud is in an ear.</summary>
    public async Task<string?> Ring(bool on)
    {
        if (on)
        {
            await Ask(0x0109);
            if (State.Ears[1].Worn || State.Ears[2].Worn) return "Take both buds out first. The ring is loud.";
        }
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
    private static readonly Guid Control = new("0000079A-D102-11E1-9B23-00025B00A5A5");
    // Known limit: matched by name; renamed buds need EARMARK_NAME set. Match on the service id if that bites.
    private static readonly string Name = Environment.GetEnvironmentVariable("EARMARK_NAME") is { Length: > 0 } n ? n : "OnePlus Nord Buds 4 Pro";

    static Bt() => WSAStartup(0x0202, new byte[512]);

    public static List<ulong> ConnectedBuds()
    {
        var found = new List<ulong>();
        var q = new Search { Size = Marshal.SizeOf<Search>(), Authenticated = 1, Remembered = 1, Connected = 1 };
        var d = new Device { Size = Marshal.SizeOf<Device>(), Name = "" };
        var h = BluetoothFindFirstDevice(ref q, ref d);
        if (h == 0) return found;
        do if (d.Connected != 0 && d.Name.Contains(Name, StringComparison.OrdinalIgnoreCase)) found.Add(d.Address);
        while (BluetoothFindNextDevice(h, ref d));
        BluetoothFindDeviceClose(h);
        return found;
    }

    public static nuint Open(ulong address)
    {
        var s = socket(32, 1, 3); // AF_BTH, SOCK_STREAM, BTHPROTO_RFCOMM
        if (s == None) return None;
        var to = new byte[30]; // SOCKADDR_BTH: family, address, service id, port 0 = look it up
        BinaryPrimitives.WriteUInt16LittleEndian(to, 32);
        BinaryPrimitives.WriteUInt64LittleEndian(to.AsSpan(2), address);
        Control.TryWriteBytes(to.AsSpan(10));
        if (connect(s, to, to.Length) == 0) return s;
        closesocket(s);
        return None;
    }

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
    [DllImport("ws2_32.dll")] private static extern int WSAStartup(ushort v, byte[] data);
    [DllImport("ws2_32.dll")] private static extern nuint socket(int af, int type, int proto);
    [DllImport("ws2_32.dll")] private static extern int connect(nuint s, byte[] to, int len);
    [DllImport("ws2_32.dll")] public static extern int send(nuint s, byte[] b, int len, int flags);
    [DllImport("ws2_32.dll")] public static extern int recv(nuint s, byte[] b, int len, int flags);
    [DllImport("ws2_32.dll")] public static extern int closesocket(nuint s);
}
