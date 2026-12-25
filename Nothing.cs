using System.Buffers.Binary;
using System.Text;

namespace Earmark;

/// <summary>What Nothing and CMF speak: 55, control LE, command LE, length LE, number, payload, CRC-16 LE. C0xx asks and 40xx answers, F0xx sets and 70xx confirms, E0xx comes unasked.</summary>
public static class NtWire
{
    /// <summary>All this app ever sends them. Firmware updates and debugging have other numbers, so they can't leave.</summary>
    private static readonly HashSet<ushort> Known =
    [
        0xC007, 0xC00A, 0xC00E, 0xC018, 0xC01E, 0xC01F, 0xC020, 0xC027, 0xC028, 0xC041, 0xC042, 0xC044, 0xC04C, 0xC04D, 0xC04E, 0xC04F, 0xC050,
        0xF002, 0xF003, 0xF004, 0xF00F, 0xF010, 0xF011, 0xF01A, 0xF01B, 0xF01D, 0xF040, 0xF041, 0xF04F, 0xF050, 0xF051, 0xF052,
    ];

    public static byte[] Frame(ushort cmd, byte seq, params byte[] p)
    {
        if (!Known.Contains(cmd)) throw new InvalidOperationException("Only known settings are ever sent.");
        byte[] f = [0x55, 0x60, 0x01, (byte)cmd, (byte)(cmd >> 8), (byte)p.Length, (byte)(p.Length >> 8), seq, .. p];
        int crc = Crc(f);
        return [.. f, (byte)crc, (byte)(crc >> 8)];
    }

    /// <summary>Takes the whole messages off the front of what has arrived.</summary>
    public static void Take(List<byte> from, List<Msg> found)
    {
        while (from.IndexOf(0x55) is var at)
        {
            from.RemoveRange(0, at < 0 ? from.Count : at);
            if (from.Count < 8) return;
            int len = from[5] | from[6] << 8, all = 8 + len + ((from[1] & 0x20) != 0 ? 2 : 0); // some answers come without the checksum, and say so
            if (len > 4096 || (from[4] & 3) != 0) { from.RemoveAt(0); continue; } // no command of theirs looks like that: a stray 55
            if (from.Count < all) return;
            byte[] f = [.. from.GetRange(0, all)];
            if (all > 8 + len && Crc(f.AsSpan(0, 8 + len)) != (f[^2] | f[^1] << 8)) { from.RemoveAt(0); continue; }
            from.RemoveRange(0, all);
            found.Add(new((ushort)(f[3] | f[4] << 8), f[7], f[8..(8 + len)]));
        }
    }

    private static int Crc(ReadOnlySpan<byte> d)
    {
        int crc = 0xFFFF;
        foreach (byte b in d)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xA001 : crc >> 1;
        }
        return crc;
    }

    /// <summary>A curve as they store it: the loudest boost taken back, then per point its kind, gain, frequency and width.</summary>
    public static byte[] Points(int[] gains, IEnumerable<(byte Kind, float Hz, float Q)> at)
    {
        var o = new List<byte>();
        void F(float v) { var b = new byte[4]; BinaryPrimitives.WriteSingleLittleEndian(b, v); o.AddRange(b); }
        F(-(float)Math.Max(0, gains.Max())); // nothing to take back is written as minus zero, as their own app does
        foreach (var ((kind, hz, q), g) in at.Zip(gains)) { o.Add(kind); F(g); F(hz); F(q); }
        return [.. o];
    }

    public static float Float(ReadOnlySpan<byte> d) => BinaryPrimitives.ReadSingleLittleEndian(d);
}

/// <summary>Nothing and CMF, told in the words the rest of the app already knows.</summary>
public sealed partial class State
{
    /// <summary>The number the second own curve goes by here. The buds keep it apart from the others.</summary>
    public const int Advanced = 100;
    /// <summary>Their own setting for noise cancelling fitted to one person. The other switches go by OPPO's numbers.</summary>
    public const int Personal = 0x91;

    public bool Nt => !Any && _model.Nt;
    /// <summary>What their own app calls things, where that differs.</summary>
    public Dictionary<string, string>? Words => _model.Words;
    /// <summary>What each kind of touch is called, where that differs.</summary>
    public string[]? Acts => _model.Acts;
    public int[] BassRange => Sy ? [-Reach, Reach] : !Nt ? [-5, 5] : [1, _model.Noise.Contains('3') || _coarse ? 3 : 5];
    public string[] Spaces => Space == null ? [] : _model.Spaces;
    public string? Space { get; private set; }
    /// <summary>They say where each bud is.</summary>
    public bool Seated { get; private set; }

    private bool _coarse, _advanced;
    private int? _preset;
    private (byte Kind, float Hz, float Q)[] _points = [];

    /// <summary>What a model has, by its letter in the table.</summary>
    public bool Has(char what) => _model.Noise.Contains(what);
    /// <summary>The switches worth asking for; one nobody answers for costs a second and a half.</summary>
    public bool Asks(int id) => id switch { 29 => Has('b'), 27 => _model.Spaces.Length > 0, Personal => _model.Id == "B155", _ => _model.Switches.Contains((byte)id) };

    /// <summary>The points of an own curve, as the buds have them.</summary>
    public (byte Kind, float Hz, float Q)[] Points(int id) => id == Advanced ? _points : [(1, 980, _model.Id == "B157" ? .66f : .7f), (2, _model.Treble, 1), (0, 140, .8f)];

    private bool ReadNt(ushort cmd, byte[] d)
    {
        if (cmd >> 8 is not (0x40 or 0xE0 or 0x60)) return false;
        switch (cmd >> 8 == 0x40 ? cmd & 0xFF : cmd & 0xFF | 0x100)
        {
            case 0x07 or 0x101: return Cells(d);
            case 0x0A: return Seats(d);
            case 0x0E: return Each(d, (id, on) => { if (id == 1) Switches[4] = on != 0; });
            case 0x18: return Holds(d);
            case 0x1E or 0x103:
                for (int i = 0; i + 1 < d.Length; i += 3)
                    if (d[i] == 1) Noise = _model.Mode(1 << (d[i + 1] switch { 0 => 5, 0xFE => 7, var v => v & 31 })) ?? Noise;
                return true;
            case 0x1F or 0x50: _preset = d[0]; return Chosen();
            case 0x4C: _advanced = d[0] == 1; return Chosen();
            case 0x20: return Set(() => Switches[Personal] = d[0] == 1);
            case 0x27: return Set(() => Switches[17] = d[0] == 1);
            case 0x28: return Known(d);
            case 0x41: return Set(() => Switches[6] = d[0] == 1);
            case 0x42: Firmware = Encoding.ASCII.GetString(d).Trim('\0', ' ', '\r', '\n'); return true;
            case 0x44: // by kind, because they list the middle first
                var three = new int[3];
                for (int at = 5; at + 13 <= d.Length && at < 5 + 13 * d[0]; at += 13) if (d[at] < 3) three[d[at]] = Gain(d.AsSpan(at + 1));
                return Keep(new(_model.Noise.Contains('l') ? 6 : 5, "Custom", three));
            case 0x4D:
                var p = new List<(byte, float, float)>();
                var gains = new List<int>();
                for (int at = 6; at + 13 <= d.Length && p.Count < d[1]; at += 13) { p.Add((d[at], NtWire.Float(d.AsSpan(at + 5)), NtWire.Float(d.AsSpan(at + 9)))); gains.Add(Gain(d.AsSpan(at + 1))); }
                if (p.Count < 3 || p.Any(x => x.Item2 is not (>= 20 and <= 20000))) // never touched: the points their app starts with
                {
                    p = [.. new[] { 55f, 110, 220, 440, 1320, 3300, 6600, 13200 }.Select(hz => ((byte)1, hz, 1f))];
                    gains = [.. new int[8]];
                }
                _points = [.. p];
                return Keep(new(Advanced, "Advanced", [.. gains], [.. p.Select(x => (int)MathF.Round(x.Item2))]));
            case 0x4E:
                _coarse |= d[1] == 5; // three steps instead of five
                Switches[0x1D] = d[0] == 1;
                Bass = Math.Clamp(BassRange[1] == 3 ? d[1] / 5 + 1 : d[1] / 2, 1, BassRange[1]);
                return true;
            case 0x4F:
                if (_model.Spaces.Length == 0) return false;
                Space = d.Length > 1 && d[1] == 1 ? "Head tracking" : d[0] switch { 0 => "Off", 2 => "Concert", 3 => "Cinema", _ => "Fixed" };
                Switches[0x1B] = d[0] != 0;
                return true;
        }
        return false;
    }

    /// <summary>They tell the chosen sound and the advanced curve apart, so the two only count together.</summary>
    private bool Chosen() { Eq = _advanced ? Advanced : _preset; return true; }
    private static int Gain(ReadOnlySpan<byte> d) => (int)Math.Clamp(MathF.Round(NtWire.Float(d)), -6, 6);
    private bool Keep(Preset p)
    {
        Custom = [.. Custom.Where(c => c.Id != p.Id).Append(p).OrderBy(c => c.Id)];
        Room = Custom.Count;
        return true;
    }

    private static bool Each(byte[] d, Action<int, int> each)
    {
        for (int i = 0; i < d[0]; i++) each(d[1 + i * 2], d[2 + i * 2]);
        return d[0] > 0;
    }

    private bool Cells(byte[] d) => Each(d, (part, raw) =>
    {
        if (part == 6) { _one = true; foreach (int k in new[] { 1, 2 }) Ears[k] = Ears[k] with { Out = true }; }
        foreach (int k in part switch { 6 => [1], 1 or 5 => new[] { 1, 2 }, 2 or 3 or 4 => [part - 1], _ => [] })
            if ((raw & 0x7F) is > 0 and <= 100 and var level) Ears[k] = Ears[k] with { Level = level, Charging = raw >= 0x80, Out = Neck || (Seated ? Ears[k].Out : k < 3 && raw < 0x80) };
    });

    /// <summary>Bit 0 in the case, bit 2 in an ear, bit 7 linked. A bud that isn't linked while the other one is lies in the shut case.</summary>
    private bool Seats(byte[] d)
    {
        Ear left = Ears[1], right = Ears[2];
        bool linked = false;
        Each(d, (part, bits) => linked |= part is 2 or 3 && bits >= 0x80);
        Each(d, (part, bits) =>
        {
            bool worn = Wears && (bits & 4) != 0;
            if (part == 6) foreach (int k in new[] { 1, 2 }) Ears[k] = Ears[k] with { Out = true, Worn = worn };
            if (part is 2 or 3) Ears[part - 1] = Ears[part - 1] with { Out = (bits & 1) == 0 && (!linked || bits >= 0x80), Worn = worn };
        });
        bool first = !Seated;
        Seated = true;
        return first || left != Ears[1] || right != Ears[2]; // asked for every few seconds, so only a change is news
    }

    // their gesture, and ours. On headphones the button and the roller each have a hold
    private static readonly (int Button, int Theirs, int Ours)[] Kinds = [(1, 1, 1), (1, 2, 2), (1, 3, 3), (1, 7, 4), (1, 9, 7), (10, 1, 1), (10, 7, 7), (5, 1, 5)];
    // their action, and ours
    private static readonly (int Theirs, int Ours)[] Does = [(1, 0), (2, 1), (8, 5), (9, 6), (0x0A, 8), (0x14, 8), (0x15, 8), (0x16, 8), (0x0B, 3), (0x11, 17), (0x12, 11), (0x13, 12), (0x1B, 14), (0x1D, 15), (0x22, 16), (0x23, 18), (0x24, 19)];
    // which noise modes a hold steps through
    private static readonly (int Theirs, int Mask)[] Steps = [(0x0A, 0xA2), (0x14, 0x22), (0x15, 0xA0), (0x16, 0x82)];

    private bool Holds(byte[] d)
    {
        var g = new List<Gesture>();
        for (int i = 0; i < d[0]; i++)
        {
            int part = d[1 + i * 4], button = d[2 + i * 4], kind = d[3 + i * 4], does = d[4 + i * 4];
            // Known limit: the button and dial on some CMF cases (part 4) are left to their own app.
            if (part is not (2 or 3 or 6) || Kinds.FirstOrDefault(k => k.Button == button && k.Theirs == kind).Ours is not (> 0 and var act) || Acts![act - 1] == "") continue;
            g.Add(new(part == 6 ? 1 : part - 1, button, act, Does.Where(x => x.Theirs == does).Select(x => x.Ours).Append(100 + does).First(), Steps.FirstOrDefault(s => s.Theirs == does).Mask));
        }
        Gestures = g;
        return g.Count > 0;
    }

    /// <summary>One entry as they want it. Null when these buds can't do that.</summary>
    /// <param name="mask">For the noise modes: which ones a hold steps through.</param>
    public byte[]? Hold(int dev, int act, int fn, int mask = 0)
    {
        if (Gestures.Find(g => g.Dev == dev && g.Act == act) is not { } g || !(Touches.ElementAtOrDefault(act - 1) ?? []).Contains(fn)) return null;
        int does = fn == 8 ? Steps.Where(x => x.Mask == mask).Append(Steps[0]).First().Theirs : Does.First(x => x.Ours == fn).Theirs;
        return [1, (byte)(Neck ? 6 : dev + 1), (byte)g.Button, (byte)Kinds.First(k => k.Button == g.Button && k.Ours == act).Theirs, (byte)does];
    }

    /// <summary>One page of the devices they know. They don't say which one has the sound.</summary>
    private bool Known(byte[] d)
    {
        var list = Hosts.ToList();
        for (int i = 0, at = 3; i < d[2] && at + 8 <= d.Length; i++)
        {
            int n = d[at + 7] & 0x7F;
            var h = new Host(Id(d.AsSpan(at + 1, 6), false), Encoding.UTF8.GetString(d, at + 8, Math.Min(n, d.Length - at - 8)), (d[at] & 0x0F) != 0, (d[at] & 0xF0) != 0, false, false);
            int old = list.FindIndex(x => x.Id == h.Id);
            if (old < 0) list.Add(h); else list[old] = h;
            at += 8 + n;
        }
        if (list.SequenceEqual(Hosts)) return false;
        Hosts = list;
        return true;
    }
}

public sealed partial class Buds
{
    private async Task ReadAllNt()
    {
        if (await Ask(0xC007) == null) await Ask(0xC007);
        await Ask(0xC042);
        if (Deaf()) return;
        await Ask(0xC00A);
        if (State.Bit("off") != null) await ReadNoise();
        await ReadEq();
        await Ask(0xC018);
        foreach (int id in new[] { 4, 6, 17, 29, 27, State.Personal }) if (State.Asks(id)) await ReadSwitch(id);
        await ReadHosts();
        State.Connected = _socket != Bt.None;
        Changed?.Invoke();
    }

    private async Task<string?> Put(ushort cmd, params byte[] p) =>
        !State.Connected ? "The buds aren't connected to this PC." : await Ask(cmd, p) == null ? "The buds didn't answer. Try again." : null;

    private Task ReadSwitch(int id) => Ask(id switch { 4 => 0xC00E, 6 => 0xC041, 17 => 0xC027, 27 => 0xC04F, 29 => 0xC04E, _ => 0xC020 });

    private async Task<string?> SwitchNt(int id, bool on)
    {
        if (!State.Switches.ContainsKey(id)) return "That switch isn't available.";
        if (id == 27) return await Spatial(State.Spaces[on ? 1 : 0]);
        if (id == 29 && on && Clash(State.Space is not (null or "Off"), "spatial audio") is { } no) return no;
        byte v = (byte)(on ? 1 : 0);
        var e = id switch
        {
            4 => await Put(0xF004, 1, 1, v),
            6 => await Put(0xF040, (byte)(on ? 1 : 2), 0),
            17 => await Put(0xF01A, v),
            29 => await Put(0xF051, v, Raw(State.Bass ?? 1)),
            _ => await Put(0xF011, v),
        };
        await ReadSwitch(id);
        if (id == 17) { await ReadHosts(); return e; } // some restart for this, and come back by themselves
        if (e == null && State.Switches.GetValueOrDefault(id) != on)
        {
            await Task.Delay(1100);
            await ReadSwitch(id);
            if (State.Switches.GetValueOrDefault(id) != on) e = "The buds accepted it but didn't change.";
        }
        return e;
    }

    /// <summary>Some can't do two of their sound effects at once, and their own app refuses the second one too.</summary>
    private string? Clash(bool on, string what) => on && State.Has('e') ? $"Turn off {what} first. They can't do both." : null;

    private byte Raw(int bass) => (byte)(State.BassRange[1] == 3 ? (bass - 1) * 5 : bass * 2);

    public async Task<string?> Spatial(string name)
    {
        if (!State.Spaces.Contains(name)) return "These buds can't do that.";
        if (name != "Off" && (Clash(State.Switches.GetValueOrDefault(29), State.Words!["29"]) ?? Clash(State.Eq == State.Advanced, "the Advanced curve")) is { } no) return no;
        var e = await Put(0xF052, name switch { "Off" => [0, 0], "Head tracking" => [1, 1], "Concert" => [2, 0], "Cinema" => [3, 0], _ => [1, 0] });
        await ReadSwitch(27);
        return e;
    }

    private async Task ReadEqNt()
    {
        await Ask(State.Has('l') ? (ushort)0xC050 : (ushort)0xC01F);
        if (State.Eq != null && State.Has('a')) { await Ask(0xC04C); await Ask(0xC04D, 0xFF); }
        if (State.Eq != null && State.Sounds.Length > 0 && !State.Has('o')) await Ask(0xC044);
    }

    private async Task<string?> SelectNt(int id)
    {
        if (!State.Sounds.Any(s => s.Id == id) && !State.Custom.Any(c => c.Id == id)) return "That preset no longer exists.";
        if (id == State.Advanced && Clash(State.Space is not (null or "Off"), "spatial audio") is { } no) return no;
        string? e = null;
        if (id == State.Advanced || State.Eq == State.Advanced) e = await Put(0xF04F, (byte)(id == State.Advanced ? 1 : 0), 0);
        if (id != State.Advanced) e ??= await Put(State.Has('l') ? (ushort)0xF01D : (ushort)0xF010, (byte)id, 0);
        await ReadEq();
        return e;
    }

    /// <summary>Their own curves have a fixed place and name, so saving one only moves its points.</summary>
    private async Task<string?> SaveNt(Preset p)
    {
        if (State.Custom.Find(c => c.Id == p.Id) is not { } was || was.Gains.Length != p.Gains.Length) return "That curve no longer exists.";
        int[] g = [.. p.Gains.Select(x => Math.Clamp(x, -6, 6))];
        var at = State.Points(p.Id);
        var e = p.Id == State.Advanced ? await Put(0xF050, [0, (byte)g.Length, .. NtWire.Points(g, at)])
            : await Put(0xF041, [3, .. NtWire.Points([g[1], g[2], g[0]], at), .. new byte[9]]);
        if (e == null && State.Eq != p.Id) return await SelectNt(p.Id);
        await (p.Id == State.Advanced ? Ask(0xC04D, 0xFF) : Ask(0xC044)); // only this one: it is saved again and again while someone draws
        return e;
    }

    private async Task<string?> TouchNt(int dev, int act, int fn, int mask = 0)
    {
        await Ask(0xC018);
        if (State.Hold(dev, act, fn, mask) is not { } entry) return "These buds can't do that.";
        var e = await Put(0xF003, entry);
        await Ask(0xC018);
        return e ?? (State.Gestures.Any(g => g.Dev == dev && g.Act == act && g.Fn == fn && (mask == 0 || g.Cycle == mask)) ? null : "The buds didn't keep that gesture.");
    }

    /// <summary>They hand out their list of devices in pages.</summary>
    private async Task ReadHosts()
    {
        if (!State.Asks(17)) return;
        byte[] last = [];
        for (int at = 0; at < 12 && await Ask(0xC028, (byte)at) is { Length: > 3 } r && r[2] > 0 && !r.AsSpan(3).SequenceEqual(last); at += r[2]) last = r[3..];
    }

    private async Task<string?> RingNt(bool on)
    {
        byte v = (byte)(on ? 1 : 0);
        if (State.Has('o')) return await Put(0xF002, v);
        if (State.Neck) return await Put(0xF002, 6, v);
        string? left = await Put(0xF002, 2, v), right = await Put(0xF002, 3, v);
        return left != null && right != null ? left : null; // one of them may be shut in the case
    }
}
