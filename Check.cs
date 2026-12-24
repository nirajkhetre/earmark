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
        That(Model.All.Length == 137 && Model.All.Select(m => m.Id).Distinct().Count() == 137 && Model.All.Select(m => m.Name).Distinct().Count() == 128, "128 models under 137 numbers, each once");
        That(Model.All.All(m => m.Sounds(999).Select(s => s.Id).Distinct().Count() == m.Sounds(999).Length && m.Sounds(999).All(s => s.Name.Length is > 2 and < 20) && m.Touch.Length <= 6), "every model has readable sounds and touches");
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
        b.Changed += () => { lock (b) { var s = b.State; Console.WriteLine($"{DateTime.Now:HH:mm:ss.f}  {s.Name}: {(s.Connected ? "here" : "not here")}, {(s.Any ? "another maker's" : "controlled by earmark")}{(s.Streams ? ", Fast Pair" : "")}, left {s.Ears[1].Level}, right {s.Ears[2].Level}, case {s.Ears[3].Level}, noise {s.Noise ?? "unknown"}, {(s.Neck ? "one battery" : "buds")}"); } };
        b.Start();
        Thread.Sleep(20_000);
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

    private static int Done()
    {
        Console.WriteLine(_bad == 0 ? "ALL GOOD" : $"{_bad} FAILED");
        return _bad == 0 ? 0 : 1;
    }
}
