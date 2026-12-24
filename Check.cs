using System.Runtime.InteropServices;

namespace Earmark;

/// <summary>earmark --check needs no buds. earmark --try changes settings on real buds and puts each one back.</summary>
internal static class Check
{
    private static int _bad;

    private static void That(bool ok, string what)
    {
        Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}");
        if (!ok) _bad++;
    }

    private static byte[] Hex(string s) => Convert.FromHexString(s.Replace(" ", ""));

    public static int Protocol()
    {
        That(Convert.ToHexString(Wire.Frame(0x0404, 0x11, 1, 1, 0x10)) == "AA0A000004041103000101" + "10", "a noise write has the documented bytes");
        try { Wire.Frame(0x0301, 1); That(false, "firmware commands are blocked"); }
        catch (InvalidOperationException) { That(true, "firmware commands are blocked"); }

        var big = Wire.Frame(0x8122, 5, new byte[300]);
        byte[] stream = [0x00, 0x7F, .. big, .. Wire.Frame(0x8106, 6, Hex("00 02 01 64 02 E4"))];
        var r = new Reader();
        var got = stream.SelectMany(b => r.Feed([b])).ToList(); // one byte at a time
        That(got.Count == 2 && got[0].Data.Length == 300 && got[1].Cmd == 0x8106, "garbage, a long message and split reads");

        var sliced = new Reader();
        sliced.Feed(Hex("AA 08 01 00 00 06 81 06 04 00"));
        var joined = sliced.Feed(Hex("AA 07 03 00 01 00 01 01 50"));
        That(joined.Count == 1 && joined[0].Data.SequenceEqual(Hex("00 01 01 50")), "a sliced message is joined");

        // Replies below were read from real Nord Buds 4 Pro, firmware 158.158.105.
        var s = new State();
        s.Apply(0x8103, Hex("00 14 68 06"));
        s.Apply(0x8105, Hex("00 04 31 2c 32 2c 31 35 38 2c 32 2c 32 2c 31 35 38 2c 33 2c 31 2c 30 31 2c 33 2c 32 2c 31 30 35"));
        s.Apply(0x8106, Hex("00 02 01 64 02 E4"));
        s.Apply(0x8109, Hex("00 03 01 07 02 05 03 04"));
        s.Apply(0x810C, Hex("00 01 01 10 00"));
        s.Apply(0x810C, Hex("00 02 01 06 00"));
        s.Apply(0x810D, Hex("00 0b 05 01 04 01 0b 00 11 01 18 00 06 01 1b 01 1d 01 27 01 28 00 37 01"));
        s.Apply(0x8108, Hex("00 0e 01 01 01 00 01 01 02 06 01 01 03 05 01 01 04 08 01 06 02 1d 01 06 06 1c 01 01 05 07 02 01 01 00 02 01 02 01 02 01 03 06 02 01 04 08 02 06 02 1d 02 06 06 1c 02 01 05 07"));
        That(s.Product == Model.Own && s.Firmware == "158.158.105", "product and firmware");
        That(s.Ears[1] is { Level: 100, Charging: false, Worn: true } && s.Ears[2] is { Level: 100, Charging: true, Worn: false, Out: true } && s.Ears[3].Level == null, "battery, charging and wear");
        That(s.Noise == "max" && s.Cycle == 6, "noise mode and hold cycle");
        That(s.Switches[0x1B] && !s.Switches[0x28] && s.Switches.Count == 11, "switches");
        That(s.Gestures.Count == 14 && s.Gestures.Contains(new(2, 1, 3, 6)), "gesture table");

        s.Apply(0x0204, Hex("03 02 01 07 00"));
        That(s.Noise == "max" && s.Cycle == 7, "a hold-cycle push isn't mistaken for a noise mode");
        s.Apply(0x0204, Hex("01 01 03 00"));
        That(s.Ears[3].Level == null, "level 0 means unknown, not empty");
        // Two devices, as the list is laid out: address backwards, length, state, flags, name.
        string pc = "66 55 44 33 22 11 06 02 03 03 50 43 41", phone = "06 05 04 03 02 01 08 02 00 05 50 68 6F 6E 65";
        s.Apply(0x8112, Hex($"00 02 {pc} {phone}"));
        That(s.Hosts is [{ Id: "112233445566", ThisPc: true, Main: true, Name: "PCA" }, { Name: "Phone", Connected: true, Main: false }] && s.On?.Name == "PCA", "the two connected devices, and which one has the sound");
        That(!s.Apply(0x8112, Hex($"00 02 {pc} {phone}")), "the same list again isn't news");
        s.Apply(0x0204, Hex($"06 02 {pc.Replace("02 03 03", "02 01 03")} {phone.Replace("02 00 05", "02 06 05")}"));
        That(s.On is { Name: "Phone", Playing: true, ThisPc: false }, "the sound moved to the phone");
        That(s.Apply(0x8132, Hex("00 02 00")) && s.Prefer == "" && s.Apply(0x8132, Hex("00 02 01 01 02 03 04 05 06")) && s.Prefer == "010203040506" && s.Apply(0x0204, Hex("0F 04 00 01 66 55 44 33 22 11")) && s.Prefer == "112233445566", "priority: automatic, or one device, written either way round");
        That(!s.Apply(0x8106, Hex("00 05 01")) && !s.Apply(0x8122, Hex("00 02 01 FA")), "short messages are ignored");

        var p = new Preset(4, "Night bus", [6, 4, 2, 0, -1, 0, 1, 3, -6, 9]);
        var body = Buds.Curve(2, p);
        s.Apply(0x8122, [0, 1, 1, .. body[1..]]); // the list uses the same layout after a "selected" byte
        That(s.Custom is [{ Id: 4, Name: "Night bus" } c] && c.Gains.SequenceEqual([6, 4, 2, 0, -1, 0, 1, 3, -6, 6]), "a curve survives the round trip and is held to 6 dB");
        That(Buds.Curve(1, p with { Name = new string('é', 30) })[4] == 20, "long names are cut between characters");
        Models();
        Others();
        Told();
        Tuned();
        Nothing().Wait();
        That(Pc.Keys("17,16,77") is [17, 16, 77] && Pc.Keys("") == null && Pc.Keys("17,999") == null && Pc.Keys("1,2,3,4,5") == null, "key codes from the window are checked");
        var h = Habit.Next(null, "Zoom", "noise", "low");
        h = Habit.Next(h, "Zoom", "noise", "low");
        That(h.Times == 2 && Habit.Next(h, "Zoom", "noise", "low").Times == 3 && Habit.Next(h, "Zoom", "noise", "max").Times == 1, "three visits in a row make a habit, another choice starts over");
        That(Listens(Talking) && !Listens((t, r) => (r.NextSingle() - .5f) * .1f) && !Listens((t, r) => .1f * MathF.Sin(2 * MathF.PI * 220 * t)) && !Listens((t, r) => .5f * MathF.Exp(-(t % .4f) / .03f) * MathF.Sin(2 * MathF.PI * 160 * t)), "speech is heard; hiss, a hum and knocking are not");
        That(System.Text.Json.JsonSerializer.Deserialize<Settings>("{\"rules\":[],\"finish\":\"gray\"}", App.Json) is { Popups: "loud", Finish: "gray", Talk: false }, "settings saved by an older version still load");
        return Done();
    }

    /// <summary>Every model in the table, and what the buds' own list of commands leaves of it.</summary>
    private static void Models()
    {
        That(Model.All.Length == 158 && Model.All.Select(m => m.Id).Distinct().Count() == 158 && Model.All.Select(m => m.Name).Distinct().Count() == 149, "149 models under 158 numbers, each once");
        That(Model.All.All(m => m.Sounds(999).Select(s => s.Id).Distinct().Count() == m.Sounds(999).Length && m.Sounds(999).All(s => s.Name.Length is > 2 and < 20) && m.Touch.Length <= 7 && m.Touches.All(t => t.Distinct().Count() == t.Length)), "every model has readable sounds and touches");
        That(Model.All.All(m => m.Modes.All(x => m.Mode(1 << x.Bit) == x.Name) && m.Name.Length < 45 && (m.Modes.Length == 0 || m.Modes.Any(x => x.Name == "clear") && m.Modes.Any(x => x.Name == "max") && m.Modes.Any(x => x.Name == "off"))), "every noise mode is read back as it was set");
        That(Model.All.All(m => m.Stops.All(x => m.Mode(x.Bit) != null)), "a long hold only stops at modes the buds have");
        That(Model.Find("060C12", "OPPO Enco Buds2").Id == "064810" && Model.Find("100201", "Desk buds").Id == "060814" && Model.Find(Model.Own, "Renamed").Name == "OnePlus Nord Buds 4 Pro", "found by name first, then by id, whatever the colour");

        var a = new State("OnePlus Nord Buds 3r"); // no noise control, six bands
        a.Apply(0x8103, Hex("00 54 58 06"));
        That(a.Modes.Count() == 0 && a.Sounds.Length == 0 && !a.Rings && !a.Can(0x0406) && a.Can(0x0106), "nothing shows before the buds have said what they know");
        a.Apply(0x8100, Hex("00 FF 05 02 40 04 00 00 00"));
        That(!a.Own && !a.Modes.Any() && a.Rings && a.Can(0x0418) && !a.Can(0x0404 + 0x25) && a.Bands.Length == 6 && a.EqName == null, "Nord Buds 3r: what they can and can't do");
        a.Apply(0x0504, [2]);
        That(a.EqName == "Serenade" && a.Game == 0x06 && !a.Switchable().Contains((byte)0x1B), "their sounds, and game mode under its older number");
        a.Apply(0x8109, Hex("00 02 01 03 02 03"));
        That(a.Ears[1] is { Worn: false, Out: true }, "buds that can't feel an ear are never called worn");
        a.Apply(0x0204, Hex("05 01"));
        That(a.Switches[0x06], "a game mode push");

        var b = new State("OPPO Enco Air4"); // the other family of noise modes
        b.Apply(0x8103, Hex("00 10 90 06"));
        b.Apply(0x8100, Hex("00 FF 05 00 00 00 00 00 00"));
        b.Apply(0x810C, Hex("00 01 01 01"));
        That(b.Noise == "max" && b.Bit("off") == 1 && b.Bit("clear") == 2 && b.Bit("low") == null, "Enco Air4: their noise modes are numbered differently");
        b.Apply(0x810C, Hex("00 01 01 02"));
        That(b.Noise == "off" && b.EqName == null, "and off isn't mistaken for noise cancelling");

        var c = new State("OnePlus Buds 9 Pro"); // not out yet
        c.Apply(0x8103, Hex("00 01 02 03"));
        c.Apply(0x8100, Hex("00 FF 05 00 00 00 00 00 00"));
        That(c.Name == "OnePlus Buds 9 Pro" && c.Modes.Contains("max") && c.Sounds.Length == 0, "buds newer than this app get the basics");
        var d = new State("realme Buds Air7"); // realme: one number per noise mode, the same way in and out
        d.Apply(0x8103, Hex("00 12 48 06"));
        d.Apply(0x8100, Hex("00 FF 05 00 00 00 00 00 00"));
        d.Apply(0x810C, Hex("00 01 01 10"));
        That(d.Noise == "mid" && d.Bit("max") == 3 && d.Bit("smart") == 5 && d.Stops.Sum(x => x.Bit) == 0x0B && d.Sounds.Length == 4 && !d.Any, "realme Buds Air7: their noise modes and sounds");
        d.Apply(0x8109, Hex("00 03 01 02 02 01 03 04"));
        That(d.Ears[1] is { Worn: true, Out: true } && d.Ears[2] is { Worn: false, Out: true } && !d.Ears[3].Out, "in the ear without the bit for out, as the Air Pro says it");
        That(new State("realme Buds T110").Loose && !d.Loose && new State("realme Buds Air 9") is { Neck: false, Game: 0x06 } n && n.Bit("max") == 3 && n.Bit("low") == null, "buds that number their own answers, and a realme newer than this app");
        That(Model.Ours("realme Buds Q2s") && Model.Find("060C12", "realme Buds Q2s").Id == "060C12" && !Model.Ours("realme Cobble Speaker") && !Model.Ours("WH-1000XM5"), "whose buds they are");

        var longer = new Reader().Feed([0xAA, 0x0B, 0, 0, 0x00, 0x81, 1, 2, 0, 0, 0xFF, 0x05, 0x01]);
        That(longer is [{ Cmd: 0x8100, Data.Length: 4 }], "a list of commands longer than announced");
        That(Buds.Curve(1, new(0, "x", [1, 2, 3, 4, 5, 6]))[7..13].SequenceEqual(Hex("3E 00 01 FA 00 02")), "a six-band curve starts at 62 Hz");
    }

    /// <summary>What a pair by Nothing would say, on the other end of a real socket. Nobody here has one: this holds the app to the protocol notes, no more.</summary>
    private sealed class Pretend : IDisposable
    {
        public readonly Dictionary<ushort, byte[]> Says;
        public readonly List<string> Told = [];
        public readonly Buds Buds = new();
        private readonly System.Net.Sockets.Socket _here, _there;

        public Pretend(string name, Dictionary<ushort, string> says)
        {
            Says = says.ToDictionary(x => x.Key, x => Hex(x.Value));
            using var l = new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
            l.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.IPv6Loopback, 0));
            l.Listen();
            _here = new(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
            _here.Connect(l.LocalEndPoint!);
            _there = l.Accept();
            new Thread(Answer) { IsBackground = true }.Start();
            new Thread(() => Buds.Serve((nuint)_here.Handle, name)) { IsBackground = true }.Start();
        }

        /// <summary>The same checksum rule as theirs, written out here so that a mistake in the app can't hide.</summary>
        public void Say(ushort cmd, byte seq, byte[] p)
        {
            byte[] f = [0x55, 0x60, 1, (byte)cmd, (byte)(cmd >> 8), (byte)p.Length, 0, seq, .. p];
            uint crc = 0xFFFF;
            foreach (byte b in f) { crc ^= b; for (int i = 0; i < 8; i++) crc = crc % 2 == 1 ? crc / 2 ^ 0xA001 : crc / 2; }
            _there.Send([.. f, (byte)crc, (byte)(crc >> 8)]);
        }

        private void Answer()
        {
            var buf = new List<byte>();
            var chunk = new byte[512];
            var found = new List<Msg>();
            try
            {
                for (int n; (n = _there.Receive(chunk)) > 0;)
                {
                    buf.AddRange(chunk.AsSpan(0, n));
                    NtWire.Take(buf, found);
                    foreach (var m in found)
                    {
                        if (m.Cmd >= 0xF000) lock (Told) Told.Add($"{m.Cmd:X4} {Convert.ToHexString(m.Data)}");
                        if (m.Cmd >= 0xF000) { Keep(m); Say((ushort)(m.Cmd & 0x7FFF), m.Seq, []); }
                        else if (m.Cmd == 0xC028 && m.Data[0] > 0) Say(0x4028, m.Seq, [0, 0, 0]);
                        else if (Says.TryGetValue(m.Cmd, out var p)) Say((ushort)(m.Cmd & 0x7FFF), m.Seq, p);
                    }
                    found.Clear();
                }
            }
            catch (Exception e) when (e is System.Net.Sockets.SocketException or ObjectDisposedException) { }
        }

        private void Keep(Msg m)
        {
            var d = m.Data;
            if (m.Cmd == 0xF00F) Says[0xC01E] = [1, d[1], 0, 2, 3, 0];
            if (m.Cmd is 0xF010 or 0xF01D) Says[m.Cmd == 0xF010 ? (ushort)0xC01F : (ushort)0xC050] = [d[0], 0];
            if (m.Cmd == 0xF04F) Says[0xC04C] = d;
            if (m.Cmd == 0xF040) Says[0xC041] = d;
            if (m.Cmd == 0xF004) Says[0xC00E] = d;
            if (m.Cmd == 0xF051) Says[0xC04E] = d;
            if (m.Cmd == 0xF052) Says[0xC04F] = d;
            if (m.Cmd == 0xF041) Says[0xC044] = d;
            if (m.Cmd == 0xF050) Says[0xC04D] = d;
            if (m.Cmd == 0xF003) for (int i = 1; i < Says[0xC018].Length; i += 4) if (Says[0xC018].AsSpan(i, 3).SequenceEqual(d.AsSpan(1, 3))) Says[0xC018][i + 3] = d[4];
            if (m.Cmd == 0xF01B) Says[0xC028][13] = d[0]; // the second device's state
        }

        public string Last { get { lock (Told) return Told.LastOrDefault() ?? ""; } }
        public async Task<State> Here() { for (int i = 0; i < 300 && !Buds.State.Connected; i++) await Task.Delay(20); return Buds.State; }
        public static async Task Until(Func<bool> so) { for (int i = 0; i < 50 && !so(); i++) await Task.Delay(20); }
        public void Dispose() { _there.Close(); Buds.Dispose(); }
    }

    private static async Task Nothing()
    {
        That(NtWire.Frame(0xC007, 1).SequenceEqual(Hex("55 60 01 07 C0 00 00 01 AC DF")), "a question to Nothing's buds, with the checksum worked out elsewhere");
        foreach (ushort bad in new ushort[] { 0xF012, 0xFC01, 0xC0FF })
            try { NtWire.Frame(bad, 1); That(false, $"{bad:X4} is never sent to Nothing's buds"); } catch (InvalidOperationException) { }
        var buf = Hex("01 55 55 60 01").Concat(NtWire.Frame(0xC042, 9, 1, 2)).Concat(Hex("55 40 01 07 40 02 00 05 01 02 55 60")).ToList();
        var got = new List<Msg>();
        NtWire.Take(buf, got);
        That(got is [{ Cmd: 0xC042, Seq: 9 }, { Cmd: 0x4007, Seq: 5, Data.Length: 2 }] && buf.Count == 2, "their frames after garbage, one without a checksum, and half of one left for later");
        That(Model.Ours("Ear (2)") && Model.Ours("Buds Pro") && !Model.Ours("Pixel Buds Pro") && !Model.Ours("Nothing Speaker") && Model.Find(null, "Ear (stick)").Id == "B157" && Model.Find(null, "nothing ear (A)").Id == "B162" && Model.Find(null, "CMF Buds Max") is { Nt: true, Id: "" } && Model.Find(null, "Nothing Headphone (4)").Over, "whose buds they are, with and without the maker's name");
        That(new State("Nothing Headphone (a)", true) is { Nt: false, Links: false, Rings: false, Over: true } any && !any.Modes.Any(), "without their own link they show a battery and no controls");

        string gestures = "08 02 01 02 09 02 01 03 08 02 01 07 0A 02 01 09 01 03 01 02 09 03 01 03 08 03 01 07 16 04 01 01 02";
        using var ear = new Pretend("Nothing Ear", new() { [0xC007] = "03 02 54 03 BD 04 48", [0xC042] = "31 2E 30 2E 31", [0xC00A] = "02 02 84 03 81", [0xC01E] = "01 02 00 02 02 00", [0xC01F] = "03 00", [0xC04C] = "00 00", [0xC04D] = "00 00",
            [0xC044] = "03 00 00 00 80 01 00 00 00 40 00 00 75 44 33 33 33 3F 02 00 00 80 BF 00 80 54 45 00 00 80 3F 00 00 00 A0 40 00 00 0C 43 CD CC 4C 3F 00 00 00 00 00 00 00 00 00",
            [0xC018] = gestures, [0xC00E] = "01 01 01", [0xC041] = "02 00", [0xC027] = "01", [0xC04E] = "00 06", [0xC028] = "00 00 02 11 01 02 03 04 05 06 02 50 43 00 0A 0B 0C 0D 0E 0F 05 50 68 6F 6E 65" });
        using var over = new Pretend("Nothing Headphone (1)", new() { [0xC007] = "01 06 5A", [0xC042] = "31", [0xC00A] = "01 06 84", [0xC01E] = "01 01 00", [0xC01F] = "00 00", [0xC04C] = "01 00", [0xC04D] = "00 00", [0xC04E] = "01 04", [0xC04F] = "00 00", [0xC00E] = "01 01 01", [0xC018] = "03 06 0A 01 1B 06 0A 07 0B 06 01 07 14" });
        using var cmf = new Pretend("CMF Buds Pro 2", new() { [0xC007] = "02 02 50 03 50", [0xC042] = "31", [0xC00A] = "02 02 80 03 80", [0xC01E] = "01 05 00", [0xC050] = "03 00", [0xC04E] = "01 0A", [0xC04F] = "00 00", [0xC018] = "01 02 01 01 02" });
        {
            var p = ear;
            var s = await p.Here();
            var b = p.Buds;
            That(s is { Connected: true, Nt: true, Firmware: "1.0.1", Neck: false } && s.Ears[1] is { Level: 84, Out: true, Worn: true, Charging: false } && s.Ears[2] is { Level: 61, Charging: true, Out: false } && s.Ears[3].Level == 72, "Nothing Ear: battery, charging and wear");
            That(s.Noise == "mid" && s.EqName == "More Bass" && s.Bass == 3 && s is { Spaces.Length: 0, Room: 2 } && s.Switches is { Count: 4 } w && w[4] && !w[6] && w[17] && !w[29], "their noise mode, sound and switches");
            That(s.Custom is [{ Id: 5, Name: "Custom" } c, { Id: State.Advanced, Gains.Length: 8, At: [55, .., 13200] }] && c.Gains.SequenceEqual([5, 2, -1]), "their two own curves, the bands in order");
            That(s.Gestures.Count == 7 && s.Gestures[2] == new Gesture(1, 1, 4, 8, 0xA2) && s.Gestures[3] == new Gesture(1, 1, 7, 0) && s.Gestures[6].Cycle == 0x82, "their touches, without the dial on the case");
            That(s.Hosts is [{ Id: "010203040506", Name: "PC", ThisPc: true, Connected: true }, { Name: "Phone", Connected: false }] && s.On == null, "their two devices");
            That(await b.Noise("smart") == null && s.Noise == "smart" && p.Last == "F00F 010400" && await b.Noise("clear") == null && p.Last == "F00F 010700", "setting a noise mode");
            That(await b.SelectEq(1) == null && s.EqName == "Voice" && p.Last == "F010 0100", "choosing a sound");
            That(await b.SaveEq(new(5, "", [6, 0, -3])) == null && s.EqName == "Custom" && s.Custom[0].Gains.SequenceEqual([6, 0, -3]), "drawing the simple curve chooses it");
            lock (p.Told) That(p.Told.Any(t => t == "F041 030000C0C0" + "010000000000007544" + "3333333F" + "02000040C000805445" + "0000803F" + "000000C04000000C43" + "CDCC4C3F" + "000000000000000000"), "and writes the bytes their own app writes");
            That(await b.SaveEq(new(State.Advanced, "", [1, 2, 3, 4, 5, 6, -6, 9])) == null && s.EqName == "Advanced" && s.Custom[1].Gains.SequenceEqual([1, 2, 3, 4, 5, 6, -6, 6]), "the advanced curve, held to 6 dB");
            That(await b.SelectEq(0) == null && s.EqName == "Balanced", "and back to a normal sound");
            That(await b.BassLevel(5) == null && s.Bass == 5 && p.Last == "F051 000A" && await b.Switch(29, true) == null && s.Switches[29] && p.Last == "F051 010A", "bass level and switch");
            That(await b.Switch(6, true) == null && s.Switches[6] && p.Last == "F040 0100" && await b.Switch(4, false) == null && !s.Switches[4] && p.Last == "F004 010100", "low lag and in-ear detection");
            That(await b.SetGesture(2, 3, 6) == null && p.Last == "F003 0103010309" && await b.HoldCycle(0x22, 1, 4) == null && p.Last == "F003 0102010714" && s.Gestures[2].Cycle == 0x22 && await b.SetGesture(1, 2, 8) != null, "touches, and which modes a hold steps through");
            That(await b.Link("0A0B0C0D0E0F", true) == null && p.Last == "F01B 010A0B0C0D0E0F" && s.Hosts[1].Connected, "connecting the other device");
            p.Say(0xE003, 1, Hex("01 05 00"));
            p.Say(0xE001, 2, Hex("01 02 D0"));
            await Pretend.Until(() => s.Ears[1].Charging);
            That(s.Noise == "off" && s.Ears[1] is { Level: 80, Charging: true, Out: true }, "what changes on the buds shows by itself");
            That((await b.Ring(true))?.StartsWith("Take both") == true, "no ringing in an ear");
            p.Says[0xC00A] = Hex("02 02 80 03 80");
            That(await b.Ring(true) == null && s.Ears[2].Out && p.Last == "F002 0301", "out of the ears they ring");
        }
        {
            var p = over;
            var s = await p.Here();
            That(s is { Neck: true, Over: true, Space: "Off", Eq: State.Advanced } && s.Ears[1] is { Level: 90, Worn: true, Out: true } && s.Gestures.Select(g => (g.Act, g.Fn)).SequenceEqual([(1, 14), (7, 3), (4, 8)]) && s.Acts![3] == "Hold the roller", "Nothing Headphone (1): one battery, a button and a roller");
            That((await p.Buds.Spatial("Head tracking"))?.Contains("Bass Enhance") == true && await p.Buds.Switch(29, false) == null && (await p.Buds.Spatial("Fixed"))?.Contains("Advanced") == true && await p.Buds.SelectEq(0) == null && await p.Buds.Spatial("Head tracking") == null && s.Space == "Head tracking" && p.Last == "F052 0101", "one sound effect at a time");
        }
        {
            var p = cmf;
            var s = await p.Here();
            That(s.EqName == "Pop" && s.Words!["29"] == "Ultra Bass" && s.Bass == 5 && await p.Buds.SelectEq(0) == null && s.EqName == "Dirac OPTEO" && p.Last == "F01D 0000" && await p.Buds.Switch(27, true) == null && s.Space == "Fixed", "CMF Buds Pro 2: sounds by kind of music");
            That(s.Custom.Count == 0 && s.Hosts.Count == 0 && s.Switches.Count == 2 && s.Json().Contains("\"bassRange\":[1,5]"), "what they don't answer stays out of sight");
        }
    }

    /// <summary>Headphones of any other maker, by the Fast Pair messages Google describes.</summary>
    private static void Others()
    {
        var inbox = Hex("03 01 00 03 AA BB CC 03 03 00 03 57 41 7F 08 13 00").ToList();
        var got = FastPair.Take(inbox);
        That(got is [{ Group: 3, Code: 1, Data.Length: 3 }, { Code: 3, Data: [0x57, 0x41, 0x7F] }] && inbox.Count == 3, "Fast Pair messages, and half of one left for later");
        That(new[] { "buds.bin", "common.bin", "phones.bin" }.All(f => File.Exists(Path.Combine(AppContext.BaseDirectory, f))), "all three 3D designs are here");
        That(FastPair.Frame(4, 1, 3, 60).SequenceEqual(Hex("04 01 00 02 03 3C")), "a ring as Google writes it");

        var e = new State("Pixel Buds Pro", true);
        That(e is { Any: true, Over: false, Rings: false, Own: false } && !e.Modes.Any() && e.Switchable().Length == 0 && e.Touches.Length == 0, "other makers' buds get no controls");
        That(e.Hear(3, 3, Hex("57 C1 7F")) && e.Ears[1] is { Level: 87, Charging: false, Out: true } && e.Ears[2] is { Level: 65, Charging: true, Out: false } && e.Ears[3].Level == null, "left out, right charging, case unknown");
        That(e.Hear(8, 0x13, Hex("01 E8 E8 08")) && e.Noise == "max" && e.Hear(8, 0x13, Hex("01 E8 E8 80")) && e.Noise == "clear" && !e.Hear(8, 0x13, Hex("01")), "their noise mode, and a short message");

        var h = new State("WH-1000XM5", true);
        That(h.Neck && h.Over && h.Hear(3, 3, Hex("50")) && h.Ears[1].Level == 80 && h.Ears[2].Level == null, "headphones with one battery");
        That(h.Hear(3, 3, Hex("4F 7F 7F")) && h.Neck && h.Ears[1].Level == 79, "or one battery and two unknown ones");
        That(h.Hear(3, 3, Hex("4F 50 7F")) && !h.Neck && !h.Over && h.Ears[2].Level == 80, "a second number: they were buds after all");
        var w = new State("Rockerz 550", true);
        That(w.Hear(60) && !w.Hear(60) && w.Ears[1] is { Level: 60, Out: true } && w.Ears[2].Out && w is { Neck: true, Over: true }, "the number Windows has, told once");
        State.Looks = new() { ["Rockerz 550"] = false };
        That(!w.Over && w.Neck, "how they look can be chosen");
        State.Looks = [];
        var a = new State("Airdopes 141", true);
        That(a.Hear(70) && a is { Neck: true, Over: false } && a.Hear(3, 3, Hex("46 7F 7F")) && !a.Neck && a.Ears[2].Level == null, "earbuds that only tell one number are still drawn as earbuds");
        That(!e.Hear(50) && e.Ears[1].Level == 87, "Windows' number doesn't replace better ones");

        // On a cable or USB. The first four are how Windows describes the outputs of a real laptop.
        That(Audio.Plugged("INTELAUDIO", 3, "Headphones", "Realtek(R) Audio") is { Worn: true, Name: "Headphones", Key: "Headphones (Realtek(R) Audio)" }, "headphones in the laptop's own socket");
        That(!Audio.Plugged("INTELAUDIO", 1, "Speakers", "Realtek(R) Audio").Worn && !Audio.Plugged("HDAUDIO", 9, "SONY TV", "NVIDIA High Definition Audio").Worn && !Audio.Plugged("ROOT", 1, "CABLE Input", "VB-Audio Virtual Cable").Worn, "speakers, a screen and a virtual cable aren't headphones");
        That(Audio.Plugged("USB", 5, "Headset Earphone", "2- HyperX Cloud II") is { Worn: true, Name: "HyperX Cloud II" } && Audio.Plugged("USB", 1, "Speakers", "PRO X Wireless Gaming Headset") is { Worn: true, Name: "PRO X Wireless Gaming Headset" }, "USB headsets go by their own name, also when they call themselves speakers");
        That(!Audio.Plugged("USB", 1, "Speakers", "USB Audio Device").Worn && !Audio.Plugged("ROOT", 3, "Headphones", "Some Virtual Headset").Worn && !Audio.Plugged("BTHENUM", 1, "Speakers", "Headphone-like Speaker").Worn, "what may be anything is left to the person");
        Audio.Said = new() { ["Speakers (USB Audio Device)"] = true, ["Headphones (Realtek(R) Audio)"] = false };
        That(Audio.Plugged("USB", 1, "Speakers", "USB Audio Device").Worn && !Audio.Plugged("INTELAUDIO", 3, "Headphones", "Realtek(R) Audio").Worn, "and the person has the last word");
        Audio.Said = [];
        State Bare(bool here) { var s = new State("Headphones", true) { Bare = true, Connected = here }; foreach (int k in new[] { 1, 2 }) s.Ears[k] = s.Ears[k] with { Out = true }; return s; }
        var told = new Moments();
        That(Bare(true) is { Over: true, Neck: true, Rings: false } b && told.Next(b) is [{ Kind: "link", Side: 2 }] && told.Next(new State("")).Count == 0 && !b.Modes.Any(), "plugging in is news, pulling the plug isn't");
    }

    private static bool Listens(Func<float, Random, float> sound)
    {
        var s = new Speech();
        var r = new Random(1);
        bool heard = false;
        for (int i = 0; i < Speech.Rate * 4; i++) { s.Feed([(short)(sound(i / (float)Speech.Rate, r) * 32000 + (r.NextSingle() - .5f) * 40)]); heard |= s.Now; }
        return heard;
    }

    private static float _phase;
    /// <summary>Four syllables a second on a gliding pitch, as someone talking has.</summary>
    private static float Talking(float t, Random r)
    {
        _phase += 2 * MathF.PI * (130 + 25 * MathF.Sin(5 * t)) / Speech.Rate;
        return .05f * MathF.Max(0, MathF.Sin(2 * MathF.PI * 2 * t)) * (MathF.Sin(_phase) + .8f * MathF.Sin(3 * _phase) + .6f * MathF.Sin(5 * _phase));
    }

    /// <summary>What becomes a pop-up, and what must not.</summary>
    private static void Told()
    {
        var m = new Moments();
        var s = new State();
        string Say(Action change, string? app = null) { change(); return string.Join(' ', m.Next(s, app).Select(x => $"{x.Kind}{x.Side}{(x.Name is { } n ? ":" + n : "")}{(x.Also is { Length: > 0 } a ? "+" + string.Join('+', a) : "")}")); }
        void Ear(int k, int? level, bool worn, bool out_, bool charging = false) => s.Ears[k] = new(level, charging, worn, out_);

        That(Say(() => { Ear(1, 84, false, true); s.Noise = "max"; s.Switches[0x28] = false; s.Eq = 0; }) == "", "nothing is told while the buds are still answering");
        That(Say(() => { Ear(2, 61, false, false); s.Connected = true; }) == "link0", "connecting with only the left bud out names the left bud");
        That(Say(() => { }) == "", "the same look twice says nothing");
        That(Say(() => Ear(1, 84, true, true)) == "in0" && Say(() => Ear(1, 84, false, true)) == "out0", "left in, left out");
        That(Say(() => Ear(2, 61, true, true)) == "in1", "straight from the case into the ear is one moment");
        That(Say(() => { Ear(1, 84, true, true); }) == "in0" && Say(() => { Ear(1, 83, false, true); Ear(2, 60, false, true); }) == "out2", "both out together is one moment");
        That(Say(() => Ear(2, 60, false, false)) == "case1" && Say(() => Ear(2, 60, false, false, true)) == "", "right in the case, and charging a moment later isn't news");
        That(Say(() => Ear(3, 20, false, false)) == "low3" && Say(() => Ear(3, null, false, false)) == "" && Say(() => Ear(3, 20, false, false)) == "", "a low case is told once, not every time it reports");
        That(Say(() => Ear(2, 100, false, false, true)) == "full1", "right is full");
        That(Say(() => Ear(1, 20, false, true)) == "low0" && Say(() => Ear(1, 19, false, true)) == "" && Say(() => Ear(1, 10, false, true)) == "low0", "low at 20 and at 10, quiet in between");
        That(Say(() => Ear(1, 10, false, false)) == "case0" && Say(() => Ear(1, 99, false, false, true)) == "" && Say(() => Ear(1, 100, false, false, true)) == "full2", "full waits for both buds in the case");
        That(Say(() => s.Noise = "clear") == "noise2" && Say(() => s.SmartLevel = "mid") == "", "a noise mode is told, smart mode's own steps aren't");
        That(Say(() => s.Eq = 1) == "eq2:Bass" && Say(() => s.Switches[0x28] = true) == "game2", "equalizer and game mode");
        That(Say(() => { s.Noise = "max"; s.Eq = 2; s.Switches[0x28] = false; }, "valorant") == "game2+noise+Serenade", "an app rule is told as one moment");
        Host pc = new("A", "Laptop", true, true, true, true), phone = new("B", "Phone", true, false, false, false);
        That(Say(() => s.Hosts = [pc, phone]) == "" && Say(() => s.Hosts = [pc with { Main = false, Playing = false }, phone]) == "" && Say(() => s.Hosts = [pc with { Main = false, Playing = false }, phone with { Main = true, Playing = true }]) == "move1:Phone" && Say(() => s.Hosts = [pc, phone]) == "move0:Laptop", "the sound moving to the phone and back, with silence in between");
        That(Say(() => s.Connected = false) == "", "shutting the lid isn't told twice");
        That(Say(() => { s.Connected = true; Ear(1, 90, false, true); Ear(2, 90, false, true); }) == "link2" && Say(() => s.Connected = false) == "gone2", "connect with both, then walk away");
    }

    public static async Task<int> Live()
    {
        using var b = new Buds();
        b.Start();
        for (int i = 0; i < 100 && !b.State.Connected; i++) await Task.Delay(100);
        That(b.State.Connected, "connected and read everything");
        if (!b.State.Connected) return Done();
        var s = b.State;
        Console.WriteLine($"     {s.Product} fw {s.Firmware}, L {s.Ears[1].Level}% R {s.Ears[2].Level}%, {s.Noise}, eq {s.Eq}, {s.Custom.Count} own curves, {s.Codec}");

        // Everything the person can set, so a control that disturbs another one is caught.
        Dictionary<string, string> All() => new()
        {
            ["noise"] = s.Noise!, ["EQ"] = $"{s.Eq}", ["BassWave"] = $"{s.Bass}", ["hold cycle"] = $"{s.Cycle}", ["game sound"] = $"{s.GameSound}",
            ["prompt volume"] = $"{s.PromptVolume}", ["curves"] = $"{s.Custom.Count}", ["gestures"] = string.Join(' ', s.Gestures.Select(g => $"{g.Dev}{g.Button}{g.Act}:{g.Fn}")),
            ["switches"] = string.Join(' ', s.Switches.OrderBy(x => x.Key).Select(x => $"{x.Key:X2}={(x.Value ? 1 : 0)}")),
        };
        var start = All();
        async Task Same(string after)
        {
            await Task.Delay(700);
            await b.ReadAll();
            var now = All();
            foreach (var k in start.Keys.Where(k => start[k] != now[k])) That(false, $"after {after}, {k} went from {start[k]} to {now[k]}");
        }

        async Task Trip(string what, Func<Task<string?>> change, Func<bool> changed, Func<Task<string?>> back, Func<bool> restored)
        {
            var e = await change();
            for (int i = 0; i < 15 && !changed(); i++) await Task.Delay(100);
            bool ok = changed();
            await Task.Delay(300);
            var e2 = await back();
            for (int i = 0; i < 15 && !restored(); i++) await Task.Delay(100);
            That(ok && restored(), $"{what}{(e ?? e2) switch { null => "", var why => $" ({why})" }}");
            await Same(what);
        }

        string noise = s.Noise!, other = noise == "clear" ? "max" : "clear";
        await Trip("noise mode there and back", () => b.Noise(other), () => s.Noise == other, () => b.Noise(noise), () => s.Noise == noise);
        int eq = s.Eq!.Value, preset = eq == 1 ? 0 : 1;
        await Trip("built-in EQ there and back", () => b.SelectEq(preset), () => s.Eq == preset, () => b.SelectEq(eq), () => s.Eq == eq);
        int bass = s.Bass!.Value, level = bass >= 5 ? bass - 1 : bass + 1;
        await Trip("BassWave level there and back", () => b.BassLevel(level), () => s.Bass == level, () => b.BassLevel(bass), () => s.Bass == bass);
        foreach (var (id, name) in new[] { (0x06, "low latency"), (0x28, "game mode"), (0x1B, "3D audio"), (0x04, "auto-pause") })
        {
            bool on = s.Switches.GetValueOrDefault(id);
            await Trip($"{name} there and back", () => b.Switch(id, !on), () => s.Switches.GetValueOrDefault(id) != on, () => b.Switch(id, on), () => s.Switches.GetValueOrDefault(id) == on);
        }
        var tap = s.Gestures.Find(g => g is { Dev: 1, Button: 1, Act: 3 });
        if (tap != null)
        {
            int fn = tap.Fn == 0 ? 6 : 0;
            bool Is(int f) => s.Gestures.Any(g => g is { Dev: 1, Button: 1, Act: 3 } && g.Fn == f);
            await Trip("left triple tap there and back", () => b.SetGesture(1, 3, fn), () => Is(fn), () => b.SetGesture(1, 3, tap.Fn), () => Is(tap.Fn));
        }
        if (s.Custom.Count < 3)
        {
            int[] shape = [3, 2, 1, 0, 0, 0, 0, 1, 2, 3];
            Preset? Mine() => s.Custom.Find(c => c.Name == "earmark test");
            await b.SaveEq(new(0, "earmark test", shape));
            That(Mine() is { } made && made.Gains.SequenceEqual(shape) && s.Eq == made.Id, "a new ten-band curve is stored and selected");
            if (Mine() is { } m)
            {
                await b.SaveEq(m with { Gains = [.. shape.Select(g => -g)] });
                That(Mine()?.Gains[0] == -3, "changing the curve reaches the buds");
                await b.DeleteEq(Mine()!.Id);
                That(Mine() == null, "the test curve is deleted");
            }
            if (s.Eq != eq) await b.SelectEq(eq);
            That(s.Eq == eq, "the EQ you had is back");
            await Same("the curve test");
        }
        That(All().All(x => start[x.Key] == x.Value), "every setting is back where it started");
        return Done();
    }

    /// <summary>--listen prints what the connected headphones tell, for reports about models nobody here has. It changes nothing on them.</summary>
    public static int Listen()
    {
        using var b = new Buds();
        b.Changed += () => { lock (b) { var s = b.State; Console.WriteLine($"{DateTime.Now:HH:mm:ss.f}  {s.Name}: {(s.Connected ? "here" : "not here")}, {(s.Bare ? "on a cable, USB or as told" : s.Any ? "another maker's" : "controlled by earmark")}{(s.Streams ? ", Fast Pair" : "")}, left {s.Ears[1].Level}, right {s.Ears[2].Level}, case {s.Ears[3].Level}, noise {s.Noise ?? "unknown"}, {(s.Neck ? "one battery" : "buds")}{(s.Maybe is { } m ? $", Windows plays to {m}" : "")}"); } };
        b.Start();
        Thread.Sleep(20_000);
        if (Audio.Plugged() is { } plug) Console.WriteLine($"          Windows plays to {plug.Key}{(plug.Worn ? ", which are headphones" : "")}");
        foreach (var (address, name) in Bt.Paired(true)) Console.WriteLine($"          {name}: Windows itself says {Bt.Battery(address)?.ToString() ?? "nothing"}");
        return 0;
    }

    /// <summary>--hear prints when it thinks someone is speaking: from the microphone, or from files of raw 16 kHz mono sound.</summary>
    public static int Hear(string[] files)
    {
        foreach (var f in files)
        {
            var pcm = MemoryMarshal.Cast<byte, short>(File.ReadAllBytes(f));
            var speech = new Speech();
            double on = 0, first = -1;
            for (int i = 0; i + 256 <= pcm.Length; i += 256)
            {
                speech.Feed(pcm.Slice(i, 256));
                if (speech.Now) { on += .016; if (first < 0) first = i / 16000.0; }
            }
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(f),-28} {(first < 0 ? "never" : $"after {first:0.0} s"),-12} {on,6:0.0} of {pcm.Length / 16000.0:0} s");
        }
        if (files.Length > 0) return 0;
        var v = new Voice(on => Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {(on ? "someone is speaking" : "quiet again")}"), Console.WriteLine);
        v.Listen(true);
        Thread.Sleep(60_000);
        return 0;
    }

    /// <summary>The song tuner, on sounds whose answer is known.</summary>
    private static void Tuned()
    {
        static float Db(double p) => (float)(10 * Math.Log10(p + 1e-20));
        static float[] Sine(double hz, double top, double seconds) { var x = new float[2 * (int)(Song.Rate * seconds)]; for (int i = 0; i < x.Length / 2; i++) x[2 * i] = x[2 * i + 1] = (float)(top * Math.Sin(2 * Math.PI * hz * i / Song.Rate)); return x; }
        // Many sines with random phases, as strong in each octave as asked for: music, as far as the tuner can tell.
        static float[] Music(float[] octaves, float loud)
        {
            var r = new Random(7);
            var x = new float[2 * Song.Rate * 4];
            for (int b = 0; b < Song.Bands; b++)
                for (int k = 0; k < 12; k++)
                {
                    double hz = Song.Centers[b] * Math.Pow(2, (k + .5) / 12 - .5), a = Math.Pow(10, (octaves[b] + loud) / 20) * Math.Sqrt(2.0 / 12), l = r.NextDouble() * 6.28, q = r.NextDouble() * 6.28, w = 2 * Math.PI * hz / Song.Rate;
                    for (int i = 0; i < x.Length / 2; i++) { x[2 * i] += (float)(a * Math.Sin(w * i + l)); x[2 * i + 1] += (float)(a * Math.Sin(w * i + q)); }
                }
            return x;
        }
        static Song Heard(float[] x, int times = 1, float usual = -14) { var s = new Song(null, usual); for (int t = 0; t < times; t++) for (int i = 0; i < x.Length; i += 960) s.Hear(x.AsSpan(i, Math.Min(960, x.Length - i))); return s; }

        var tone = Heard(Sine(997, .1, 4), 15, -20);
        That(MathF.Abs(tone.Loud + 20) < .15f, $"loudness as BS.1770 has it: a 997 Hz tone at -20 dB reads {tone.Loud:0.00} LUFS");
        var good = Heard(Music(Song.Balance, -30), 15);
        That(good.Fit(1).All(v => MathF.Abs(v) < .3f), "a song with a good balance is left alone: " + string.Join(" ", good.Fit(1).Select(v => v.ToString("0.0"))));
        var level = good.Levels;
        That(level.Select((v, b) => v - Song.Balance[b]).Max() - level.Select((v, b) => v - Song.Balance[b]).Min() < 1.2f, "each octave is measured as strong as it is");

        float[] With(params (int Band, float By)[] off) { var o = (float[])Song.Balance.Clone(); foreach (var (b, by) in off) o[b] += by; return o; }
        var harsh = Heard(Music(With((7, 9)), -36), 15).Fit(1);
        That(harsh[7] is < -2 and >= -5 && MathF.Abs(harsh[2]) < .5f, $"a harsh one gets less there: {harsh[7]:0.0} dB at 4 kHz");
        var thin = Heard(Music(With((0, -10), (1, -9), (2, -8)), -30), 15).Fit(1);
        That(thin[1] is > 2 and <= 5 && MathF.Abs(thin[6]) < 1, $"a thin one gets bass: {thin[1]:0.0} dB at 62 Hz");
        That(Heard(Music(With((9, -40), (0, -40)), -30), 15).Fit(1) is var bare && MathF.Abs(bare[9]) < 1 && MathF.Abs(bare[0]) < 1.5f, $"where there is nothing, there is nothing to turn up ({bare[0]:0.0} and {bare[9]:0.0})");
        That(MathF.Abs(Heard(Music(With((0, 4), (1, 4)), -30), 15).Fit(1)[1]) < .5f, "music made with a lot of bass keeps it");
        That(new Song().Fit(1).All(v => v == 0) && Heard(Sine(997, 0, 3)).Fit(1).All(v => v == 0), "nothing heard, nothing changed");
        var kept = Heard(Music(With((7, 9)), -36), 15).Keep(1);
        That(new Song(kept).Fit(1)[7] is var again && MathF.Abs(again - harsh[7]) < 1 && MathF.Abs(new Song(kept).Loud - kept.Loud) < .1f, $"the next time it is right from the first note: {again:0.0} dB");
        That(System.Text.Json.JsonSerializer.Deserialize<Heard>(System.Text.Json.JsonSerializer.Serialize(kept, App.Json), App.Json) is { } read && read.Levels.SequenceEqual(kept.Levels) && read.Peak == kept.Peak, "and it survives the file");

        // The desk does what it is told.
        static float[] Through(Desk d, float[] x) { var y = (float[])x.Clone(); for (int i = 0; i < y.Length; i += 960) d.Run(y.AsSpan(i, Math.Min(960, y.Length - i))); return y; }
        static double Power(float[] x, int from) { double p = 0; for (int i = from; i < x.Length; i++) p += x[i] * (double)x[i]; return p / (x.Length - from); }
        var song = Music(Song.Balance, -30);
        var same = Through(new Desk(), song);
        That(Enumerable.Range(0, song.Length - 240).All(i => same[i + 240] == song[i]), "switched on but with nothing to do, every sample comes out as it went in");
        float[] odd = [5, -3, 4, 0, -5, 2, 3, -4, 5, -2];
        var off = Song.Centers.Select((f, b) => { var d = new Desk { Curve = odd, Pace = 1000 }; var x = Sine(f, .1, 1.5); return Db(Power(Through(d, x), Song.Rate) / Power(x, Song.Rate)) - odd[b]; }).ToArray();
        That(off.All(v => MathF.Abs(v) < .6f), "even a wild curve comes out as drawn, within " + off.Max(MathF.Abs).ToString("0.00") + " dB");
        var hot = Through(new Desk { Gain = 14, Pace = 1000, Curve = odd }, [.. Sine(60, .9, .5), .. Sine(3000, .02, .2), .. Sine(997, .9, .5), .. Music(Song.Balance, -8)]);
        That(hot.All(v => float.IsFinite(v) && MathF.Abs(v) <= Desk.Ceiling), "far too loud never goes past the ceiling");
        var clean = Through(new Desk { Gain = 6, Pace = 1000 }, Sine(997, .9, 3));
        double w0 = 2 * Math.PI * 997 / Song.Rate, sa = 0, ca = 0, left = 0; int half = Song.Rate, m = Song.Rate; // whole second, whole periods
        for (int i = 0; i < m; i++) { sa += clean[2 * (half + i)] * Math.Sin(w0 * i); ca += clean[2 * (half + i)] * Math.Cos(w0 * i); }
        for (int i = 0; i < m; i++) { double d = clean[2 * (half + i)] - 2 / (double)m * (sa * Math.Sin(w0 * i) + ca * Math.Cos(w0 * i)); left += d * d; }
        float dirt = Db(left / m) - Db((sa * sa + ca * ca) * 2 / m / m);
        That(dirt < -45, $"and it gets there without distorting: what it adds is {-dirt:0} dB below the tone");
        var jump = new Desk(); Through(jump, Sine(200, .2, 1)); jump.Curve = [.. odd.Select(v => -v)]; jump.Gain = 5; jump.Pace = 40;
        var step = Through(jump, Sine(200, .2, 1)); double worst = 0; for (int i = 6; i < step.Length; i++) worst = Math.Max(worst, Math.Abs(step[i] - 2 * step[i - 2] + step[i - 4])); // a click is a sudden bend
        That(worst < .004, $"changing everything at once doesn't click ({worst:0.0000})");

        // How loud.
        float G(string v, float loud, float peak) { var s = new Song(new([.. Song.Balance.Select(b => b - 30)], loud, peak, 60, 1)); return s.Gain(v, 0); }
        That(G("same", -14, -1) == 0 && MathF.Abs(G("even", -20, -9) - 6) < .1f && MathF.Abs(G("even", -8, 0) + 6) < .1f, "as it is, and even");
        That(MathF.Abs(G("louder", -14, -6) - 5) < .1f && MathF.Abs(G("louder", -14, -1) - 2) < .1f && G("louder", -30, -20) == 6, "louder uses the room Spotify leaves, and no more than that");
        var bassy = Heard(song, 15);
        float[] lift = [5, 5, 4, 0, 0, 0, 0, 0, 0, 0];
        double before = Power(song, 0);
        That(bassy.Lift(lift) is > .2f and < 3 && bassy.Gain("same", bassy.Lift(lift)) < 0, "what the curve adds is taken off again, so louder can't pass for better");
        That(Song.Low(0).All(v => v == 0) && Song.Low(-30)[1] is > 3 and < 6 && Song.Low(-30)[5] == 0 && Song.Low(-200)[1] < 6, "bass comes up as the volume goes down, up to a point");

        // Which program belongs to which player.
        That(Tuner.Fits("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "Spotify", "") && Tuner.Fits("Spotify.exe", "Spotify", "") && Tuner.Fits("MSEdge", "msedge", "") && Tuner.Fits("Chrome", "chrome", "")
            && Tuner.Fits("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "Microsoft.Media.Player", @"\WindowsApps\Microsoft.ZuneMusic_11.2_x64__8wekyb3d8bbwe\Microsoft.Media.Player.exe")
            && !Tuner.Fits("Chrome", "Spotify", @"\Spotify.exe") && !Tuner.Fits("MSEdge", "msedgewebview2", @"\msedgewebview2.exe") && !Tuner.Fits("308046B0AF4A39CB", "firefox", @"\firefox.exe"), "players are matched to their programs");
    }

    /// <summary>--song prints what the song tuner is doing. EARMARK_SONG="player|CABLE" lets it work on one program and one output.</summary>
    public static int Songs(string[] args)
    {
        var file = Path.Combine(Path.GetTempPath(), "earmark-songs.json");
        var t = new Tuner(file);
        t.Listen(new(true, 100, args.ElementAtOrDefault(1) ?? "same", false), true);
        for (int i = 0; i < int.Parse(args.ElementAtOrDefault(0) ?? "60"); i++) { Thread.Sleep(1000); Console.WriteLine($"{DateTime.Now:HH:mm:ss.f} {t.Json(new())}"); }
        t.Stop();
        File.Delete(file);
        return 0;
    }

    private static int Done()
    {
        Console.WriteLine(_bad == 0 ? "ALL GOOD" : $"{_bad} FAILED");
        return _bad == 0 ? 0 : 1;
    }
}
