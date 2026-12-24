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
        That(s.Product == Buds.SupportedProduct && s.Firmware == "158.158.105", "product and firmware");
        That(s.Ears[1] is { Level: 100, Charging: false, Worn: true } && s.Ears[2] is { Level: 100, Charging: true, Worn: false, Out: true } && s.Ears[3].Level == null, "battery, charging and wear");
        That(s.Noise == "max" && s.Cycle == 6, "noise mode and hold cycle");
        That(s.Switches[0x1B] && !s.Switches[0x28] && s.Switches.Count == 11, "switches");
        That(s.Gestures.Count == 14 && s.Gestures.Contains(new(2, 1, 3, 6)), "gesture table");

        s.Apply(0x0204, Hex("03 02 01 07 00"));
        That(s.Noise == "max" && s.Cycle == 7, "a hold-cycle push isn't mistaken for a noise mode");
        s.Apply(0x0204, Hex("01 01 03 00"));
        That(s.Ears[3].Level == null, "level 0 means unknown, not empty");
        That(!s.Apply(0x8106, Hex("00 05 01")) && !s.Apply(0x8122, Hex("00 02 01 FA")), "short messages are ignored");

        var p = new Preset(4, "Night bus", [6, 4, 2, 0, -1, 0, 1, 3, -6, 9]);
        var body = Buds.Curve(2, p);
        s.Apply(0x8122, [0, 1, 1, .. body[1..]]); // the list uses the same layout after a "selected" byte
        That(s.Custom is [{ Id: 4, Name: "Night bus" } c] && c.Gains.SequenceEqual([6, 4, 2, 0, -1, 0, 1, 3, -6, 6]), "a curve survives the round trip and is held to 6 dB");
        That(Buds.Curve(1, p with { Name = new string('é', 30) })[4] == 20, "long names are cut between characters");
        Told();
        That(System.Text.Json.JsonSerializer.Deserialize<Settings>("{\"rules\":[],\"finish\":\"gray\"}", App.Json) is { Popups: "loud", Finish: "gray" }, "settings saved by an older version still load");
        return Done();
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
        int bass = s.Bass, level = bass >= 5 ? bass - 1 : bass + 1;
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

    private static int Done()
    {
        Console.WriteLine(_bad == 0 ? "ALL GOOD" : $"{_bad} FAILED");
        return _bad == 0 ? 0 : 1;
    }
}
