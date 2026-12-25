using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Media.Devices;

namespace Earmark;

/// <summary>What a touch on a bud does on this PC. Do: mic, shot, lock, app or keys. Arg: the app's id, or the key codes.</summary>
public sealed record Tap(int Dev, int Act, string Do, string? Arg = null, string? Name = null);

/// <summary>Things a touch on a bud can do on the PC.</summary>
internal static class Pc
{
    /// <returns>What there is to say about it, or null when Windows already shows it.</returns>
    public static Moment? Run(Tap t)
    {
        switch (t.Do)
        {
            case "mic": return Audio.ToggleMic() is { } on ? new("mic", Name: on ? "on" : "off") : null;
            case "shot": Press([0x5B, 0x2C]); break; // Windows + Print Screen: saves the screen to Pictures\Screenshots
            case "lock": LockWorkStation(); break;
            case "app" when t.Arg is { Length: > 0 } id: Process.Start("explorer.exe", $"\"shell:AppsFolder\\{id.Replace("\"", "")}\"")?.Dispose(); break;
            case "keys" when Keys(t.Arg) is { } keys: Press(keys); break;
        }
        return null;
    }

    /// <summary>"17,16,77" as key codes: one to four of them, or null.</summary>
    public static byte[]? Keys(string? arg)
    {
        var codes = (arg ?? "").Split(',').Select(c => byte.TryParse(c, out var v) ? v : (byte)0).ToArray();
        return codes.Length is > 0 and < 5 && codes.All(c => c is > 7 and < 255) ? codes : null;
    }

    private static void Press(byte[] keys)
    {
        Input Key(byte k, uint up) => new() { Type = 1, Key = k, Scan = (ushort)MapVirtualKey(k, 0), Flags = up | (k is 0x2C or 0x5B or 0x5C or >= 0x21 and <= 0x2E ? 1u : 0) };
        Input[] all = [.. keys.Select(k => Key(k, 0)), .. keys.Reverse().Select(k => Key(k, 2))];
        SendInput(all.Length, all, Marshal.SizeOf<Input>());
    }

    /// <summary>Everything in the Start menu, by name. Slow the first time, so ask off the UI thread.</summary>
    public static List<string[]> Apps()
    {
        var found = new List<string[]>();
        var t = new Thread(() =>
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
            foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items()) found.Add([(string)i.Path, (string)i.Name]);
        });
        t.SetApartmentState(ApartmentState.STA); // the shell's own objects need it
        t.Start();
        t.Join();
        return [.. found.OrderBy(a => a[1], StringComparer.CurrentCultureIgnoreCase)];
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public int Type; [FieldOffset(8)] public ushort Key; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public uint Flags;
    }
    [DllImport("user32.dll")] private static extern uint SendInput(int n, Input[] all, int size);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint kind);
    [DllImport("user32.dll")] private static extern bool LockWorkStation();
}

/// <summary>The few parts of Windows Core Audio this app needs. .NET has none of them.</summary>
internal static class Audio
{
    private const int Render = 0, Capture = 1, Both = 2, Active = 1, Any = 15;
    private static readonly List<string> _muted = []; // the microphones we switched off, so we only switch those on again

    private static IEnumerable<IMMDevice> Endpoints(int flow, int state = Active)
    {
        Finder().EnumAudioEndpoints(flow, state, out var all);
        all.GetCount(out int n);
        for (int i = 0; i < n; i++) { all.Item(i, out var d); yield return d; }
    }

    private static IMMDeviceEnumerator Finder() => (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
    private static T Part<T>(IMMDevice d) { var id = typeof(T).GUID; d.Activate(ref id, 23, 0, out var o); return (T)o; }
    private static string Id(IMMDevice d) { d.GetId(out var id); return id; }
    private static IPropertyStore Facts(IMMDevice d) { d.OpenPropertyStore(0, out var store); return store; }
    private static T Read<T>(IPropertyStore store, string set, int id, Func<Variant, T> how)
    {
        var key = new Key { Set = new(set), Id = id };
        store.GetValue(ref key, out var v);
        try { return how(v); }
        finally { PropVariantClear(ref v); }
    }
    private static string Text(IPropertyStore store, string set, int id) => Read(store, set, id, v => v.Type == 31 ? Marshal.PtrToStringUni(v.Text) ?? "" : "");
    public static string Name(IMMDevice d) => Text(Facts(d), "A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
    private static string Bus(IMMDevice d) => Bus(Facts(d));
    private static string Bus(IPropertyStore store) => Text(store, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 24);

    /// <summary>Switches every microphone off, or the ones we switched off on again. True: they are on now. Null: there is none.</summary>
    public static bool? ToggleMic()
    {
        var mics = Endpoints(Capture).Select(d => (Id: Id(d), Volume: Part<IAudioEndpointVolume>(d))).ToList();
        if (mics.Count == 0) return null;
        bool Off(IAudioEndpointVolume v) { v.GetMute(out bool off); return off; }
        var none = Guid.Empty;
        bool on = mics.All(m => Off(m.Volume));
        foreach (var m in mics)
            if (!on && !Off(m.Volume)) { m.Volume.SetMute(true, ref none); _muted.Add(m.Id); }
            else if (on && (_muted.Count == 0 || _muted.Contains(m.Id))) m.Volume.SetMute(false, ref none);
        if (on) _muted.Clear();
        return on;
    }

    /// <summary>A microphone of the PC itself. Never the buds': opening that one drops their sound to phone quality.</summary>
    public static IMMDevice? Microphone()
    {
        if (Environment.GetEnvironmentVariable("EARMARK_MIC") is { Length: > 0 } wanted) return Endpoints(Capture).FirstOrDefault(d => Name(d).Contains(wanted, StringComparison.OrdinalIgnoreCase));
        var real = Endpoints(Capture).Where(d => Bus(d) is var b && !b.StartsWith("BTH") && b != "ROOT").ToList(); // ROOT: virtual cables
        Finder().GetDefaultAudioEndpoint(Capture, 0, out var usual);
        return usual != null && real.Find(d => Id(d) == Id(usual)) is { } same ? same : real.FirstOrDefault();
    }

    /// <summary>Some other program is listening and playing at once, which is what a call looks like.</summary>
    public static bool InCall()
    {
        HashSet<uint> Busy(int flow)
        {
            var who = new HashSet<uint>();
            foreach (var d in Endpoints(flow))
            {
                Part<IAudioSessionManager2>(d).GetSessionEnumerator(out var all);
                all.GetCount(out int n);
                for (int i = 0; i < n; i++)
                {
                    all.GetSession(i, out var s);
                    s.GetState(out int state);
                    if (state == 1 && s.GetProcessId(out uint pid) >= 0 && pid != 0) who.Add(pid);
                }
            }
            who.Remove((uint)Environment.ProcessId);
            return who;
        }
        return Busy(Capture).Overlaps(Busy(Render));
    }

    /// <summary>Asks Windows to connect the buds' sound to this PC, as the Connect button in its Bluetooth settings does.</summary>
    /// <returns>False when they aren't paired with this PC.</returns>
    /// <param name="other">The name of another maker's headphones, or null for any buds this app can control.</param>
    public static bool Connect(string? other)
    {
        bool found = false;
        foreach (var d in Endpoints(Both, Any).Where(d => other == null ? Bt.Ours(Name(d)) : Name(d).Contains(other, StringComparison.OrdinalIgnoreCase)))
            try
            {
                Part<IDeviceTopology>(d).GetConnector(0, out var plug);
                plug.GetDeviceIdConnectedTo(out var radio);
                Finder().GetDevice(radio, out var r);
                var ask = new KsProperty { Set = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"), Id = 0, Flags = 1 }; // one-shot reconnect
                Part<IKsControl>(r).KsProperty(ref ask, Marshal.SizeOf<KsProperty>(), 0, 0, out _);
                found = true;
            }
            catch (COMException) { } // an endpoint left over from an old pairing
        return found;
    }

    /// <summary>Opens a microphone as 16 kHz mono; Windows does the converting.</summary>
    public static (IAudioClient, IAudioCaptureClient) Listen(IMMDevice mic)
    {
        var client = Part<IAudioClient>(mic);
        var format = new WaveFormat { Tag = 1, Channels = 1, Rate = Speech.Rate, Bytes = Speech.Rate * 2, Block = 2, Bits = 16 };
        client.Initialize(0, 0x88000000, 5_000_000, 0, ref format, 0); // half a second of room
        var id = typeof(IAudioCaptureClient).GUID;
        client.GetService(ref id, out var capture);
        client.Start();
        return (client, (IAudioCaptureClient)capture);
    }

    /* ---------- standing in for an app's sound ---------- */

    /// <summary>What is left of an app's own sound while earmark plays it instead: 100 dB less, which nobody hears. Windows hands sound over as floats, so turning it up again loses nothing.</summary>
    public const float Held = 1e-5f;
    public static readonly WaveFormat Stereo = new() { Tag = 3, Channels = 2, Rate = Song.Rate, Bytes = Song.Rate * 8, Block = 8, Bits = 32 };

    /// <param name="Id">Names the program's file, which survives the program.</param>
    public sealed record Source(uint Pid, bool Active, string Id, IAudioSessionControl2 Control)
    {
        public string App => Path.GetFileNameWithoutExtension(Id.Split("%b")[0]);
    }

    /// <summary>Everything that has sound open on an output, except this app and Windows itself.</summary>
    public static List<Source> Sources(IMMDevice d)
    {
        var found = new List<Source>();
        Part<IAudioSessionManager2>(d).GetSessionEnumerator(out var all);
        all.GetCount(out int n);
        for (int i = 0; i < n; i++)
        {
            all.GetSession(i, out var s);
            if (s.GetProcessId(out uint pid) < 0 || pid == 0 || pid == Environment.ProcessId) continue; // above 0: sound that comes through Windows' own media engine
            s.GetState(out int state);
            s.GetSessionIdentifier(out var id);
            if (id?.Contains('\\') != true) id = File(pid);              // Windows' media engine leaves the program out
            if (state != 2 && id != "") found.Add(new(pid, state == 1, id, s)); // 2: its program is gone
        }
        return found;
    }

    private static string File(uint pid)
    {
        try
        {
            using var p = Process.GetProcessById((int)pid);
            try { return p.MainModule?.FileName ?? p.ProcessName + ".exe"; } catch (System.ComponentModel.Win32Exception) { return p.ProcessName + ".exe"; }
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return ""; }
    }

    /// <summary>The output Windows plays to, or one by name for testing.</summary>
    public static IMMDevice? Output(string? name = null)
    {
        if (name != null) return Endpoints(Render).FirstOrDefault(d => Name(d).Contains(name, StringComparison.OrdinalIgnoreCase));
        Finder().GetDefaultAudioEndpoint(Render, 1, out var usual);
        return usual;
    }
    public static string Which(IMMDevice d) => Id(d);

    /// <summary>What Windows plays to right now. Worn: these are headphones, as far as Windows or the person can say.</summary>
    /// <param name="Key">The output as Windows' own settings name it.</param>
    public sealed record Plug(string Key, string Name, bool Worn);
    /// <summary>Outputs someone told us about: true headphones, false something else.</summary>
    public static Dictionary<string, bool> Said { get; set; } = [];

    public static Plug? Plugged()
    {
        try { return Output(Tuner.Where) is { } d ? About(d) : null; }
        catch (COMException) { return null; } // it left this very moment
    }

    private static Plug About(IMMDevice d)
    {
        var all = Facts(d);
        return Plugged(Bus(all), Read(all, "1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", 0, v => v.Type == 19 ? v.Size : 10), Text(all, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 2), Text(all, "026E516E-B814-414B-83CD-856D6FEF4822", 2));
    }

    /// <summary>Tells when the headphones Windows was playing to are gone, so nothing goes on out loud. Choosing another output while they are still there is nobody's business.</summary>
    public static void Watch(Action gone)
    {
        var one = new Lock();
        (string? Id, bool Worn) last = default;
        void Look()
        {
            lock (one)
                try
                {
                    var was = last;
                    last = Output() is { } d ? (Id(d), Bus(d).StartsWith("BTH") || About(d).Worn) : default;
                    if (Left(was, last.Id, () => There(was.Id!))) gone();
                }
                catch (Exception e) when (e is COMException or InvalidCastException) { }
        }
        MediaDevice.DefaultAudioRenderDeviceChanged += (_, _) => Look();
        Task.Run(Look);
    }

    /// <param name="there">Whether the old output still exists. Windows may pick the new one a moment before it notes that the old one went.</param>
    public static bool Left((string? Id, bool Worn) was, string? now, Func<bool> there)
    {
        if (!was.Worn || was.Id == now) return false;
        for (int i = 0; there(); i++) { if (i == 4) return false; Thread.Sleep(100); }
        return true;
    }

    public static bool There(string id) => Find(id) != null;
    public static IMMDevice? Find(string id)
    {
        try { Finder().GetDevice(id, out var d); d.GetState(out int state); return state == Active ? d : null; }
        catch (COMException) { return null; }
    }

    /// <summary>Everything else this PC can play to, headphones first. Not the phone-quality side of a Bluetooth pair.</summary>
    public static List<(string Id, string Name, bool Worn)> Others()
    {
        var usual = Output(Tuner.Where) is { } u ? Id(u) : "";
        var found = new List<(string, string, bool)>();
        foreach (var d in Endpoints(Render).Where(d => Id(d) != usual))
            try
            {
                var (plug, bus) = (About(d), Bus(d));
                if (bus != "BTHHFENUM") found.Add((Id(d), Called(plug), plug.Worn || bus.StartsWith("BTH")));
            }
            catch (COMException) { } // it left this very moment
        return [.. found.OrderBy(o => !o.Item3)];
    }

    /// <summary>"Speakers (Realtek(R) Audio)" is just Speakers to people, and "Headphones (WH-1000XM4)" goes by its own name.</summary>
    public static string Called(Plug p) => p.Name != "Headphones" ? p.Name : p.Key.Split(" (")[0];

    /// <summary>How loud an output is set in Windows, 0 to 1.</summary>
    public static float Share(string id) { if (Find(id) is not { } d) return 0; Part<IAudioEndpointVolume>(d).GetMasterVolumeLevelScalar(out float v); return v; }
    public static void Share(string id, float v) { var none = Guid.Empty; if (Find(id) is { } d) Part<IAudioEndpointVolume>(d).SetMasterVolumeLevelScalar(Math.Clamp(v, 0, 1), ref none); }

    /// <summary>All that an output plays, before its own volume.</summary>
    public static (IAudioClient, IAudioCaptureClient) Overhear(IMMDevice d, WaitHandle ready)
    {
        var client = Part<IAudioClient>(d);
        var format = Stereo;
        client.Initialize(0, 0x88060000, 2_000_000, 0, ref format, 0);    // as in Take
        client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
        var id = typeof(IAudioCaptureClient).GUID;
        client.GetService(ref id, out var capture);
        return (client, (IAudioCaptureClient)capture);
    }

    /// <param name="bus">What it hangs on: USB, HDAUDIO, INTELAUDIO, BTHENUM; ROOT and SWD are made of software.</param>
    /// <param name="form">Windows' own idea of it: 1 speakers, 3 headphones, 5 a headset, 9 a screen.</param>
    /// <param name="what">"Headphones", in the language of this Windows, or the name someone gave it.</param>
    /// <param name="card">The device behind it. On USB that is the headphones themselves.</param>
    public static Plug Plugged(string bus, int form, string what, string card)
    {
        bool own = bus == "USB" || bus.StartsWith("BTH"), real = bus is not ("ROOT" or "SWD") && !bus.StartsWith("BTH"); // a Bluetooth pair that says it is one never gets here
        bool worn = real && (form is 3 or 5 || own && new[] { "headset", "headphone", "earphone", "earbud" }.Any(x => $"{what} {card}".Contains(x, StringComparison.OrdinalIgnoreCase))); // many USB headsets call themselves speakers
        var name = own ? card.TrimStart("0123456789".ToCharArray()) is ['-', ' ', .. var rest] ? rest : card : real && form is 3 or 5 ? what : "Headphones"; // "2- " is Windows counting the sockets it has been in
        var key = $"{what} ({card})";
        return new(key, name, Said.GetValueOrDefault(key, worn));
    }

    /// <summary>The volume of an output, in dB below full.</summary>
    public static float Volume(IMMDevice d) { Part<IAudioEndpointVolume>(d).GetMasterVolumeLevel(out float db); return db; }

    /// <summary>The app's own slider in the volume mixer, 0 to 1. Spotify's slider is this one.</summary>
    public static float Slider(Source v) { ((ISimpleAudioVolume)v.Control).GetMasterVolume(out float x); return x; }

    /// <summary>Whether the app sends any sound and nobody has turned it down to nothing. This is read before our own hold on it.</summary>
    public static bool Sounds(Source v)
    {
        ((ISimpleAudioVolume)v.Control).GetMute(out bool muted);
        ((IAudioMeterInformation)v.Control).GetPeakValue(out float peak);
        return !muted && peak > 1e-4f && Slider(v) > 0;
    }

    /// <summary>Makes one app inaudible, on every output. Its slider stays where it is.</summary>
    /// <returns>True when something still had to be turned down.</returns>
    public static bool Hold(string app)
    {
        bool any = false;
        foreach (var v in Endpoints(Render).SelectMany(Sources).Where(v => v.App == app)) any |= Set(v, x => x != Held, Held);
        return any;
    }

    /// <summary>Gives every app its own sound back, also the ones that closed in the meantime: Windows remembers their volume for next time.</summary>
    public static void Free()
    {
        foreach (var v in Endpoints(Render, Any).SelectMany(d => { try { return Sources(d); } catch (COMException) { return []; } })) Set(v, x => x == Held, 1); // unplugged ones have no list
        using var all = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Internet Explorer\LowRegistry\Audio\PolicyConfig\PropertyStore");
        foreach (var name in all?.GetSubKeyNames() ?? [])
            try
            {
                using var k = all!.OpenSubKey(name + @"\{219ED5A0-9CBF-4F3A-B927-37C9E5C5F14F}", true);
                if (k?.GetValue("4") is not byte[] { Length: > 24 } b) continue; // the volume of each channel, after a header of 24 bytes
                bool mine = false;
                for (int i = 24; i + 4 <= b.Length; i += 4) if (BitConverter.ToSingle(b, i) == Held) { BitConverter.TryWriteBytes(b.AsSpan(i), 1f); mine = true; }
                if (mine) k.SetValue("4", b, RegistryValueKind.Binary);
            }
            catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
    }

    private static bool Set(Source v, Func<float, bool> which, float to)
    {
        bool any = false;
        var none = Guid.Empty;
        try
        {
            var c = (IChannelAudioVolume)v.Control;
            c.GetChannelCount(out int n);
            for (int i = 0; i < n; i++) { c.GetChannelVolume(i, out float x); if (which(x)) { c.SetChannelVolume(i, to, ref none); any = true; } }
        }
        catch (COMException) { } // it closed this very moment
        return any;
    }

    /// <summary>The sound of one program, taken from Windows before it reaches the output.</summary>
    public static (IAudioClient, IAudioCaptureClient) Take(uint pid, WaitHandle ready)
    {
        var ask = Marshal.AllocHGlobal(12);
        try
        {
            Marshal.Copy([1, (int)pid, 0], 0, ask, 3);                    // a program and whatever it started
            var v = new Variant { Type = 65, Size = 12, Blob = ask };
            var id = typeof(IAudioClient).GUID;
            var done = new Done();
            ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref id, ref v, done, out var op);
            if (!done.Rang.Wait(3000)) throw new COMException("Windows didn't answer.");
            op.GetActivateResult(out int hr, out var got);
            Marshal.ThrowExceptionForHR(hr);
            var client = (IAudioClient)got;
            var format = Stereo;
            client.Initialize(0, 0x88060000, 2_000_000, 0, ref format, 0); // loopback, by events, converted to our format
            client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
            id = typeof(IAudioCaptureClient).GUID;
            client.GetService(ref id, out var capture);
            return (client, (IAudioCaptureClient)capture);
        }
        finally { Marshal.FreeHGlobal(ask); }
    }

    public static (IAudioClient, IAudioRenderClient, IAudioClockAdjustment) Play(IMMDevice d)
    {
        var client = Part<IAudioClient>(d);
        var format = Stereo;
        client.Initialize(0, 0x88100000, 1_000_000, 0, ref format, 0);    // converted to its format, at a speed we may trim
        var id = typeof(IAudioRenderClient).GUID;
        client.GetService(ref id, out var render);
        id = typeof(IAudioClockAdjustment).GUID;
        client.GetService(ref id, out var clock);
        return (client, (IAudioRenderClient)render, (IAudioClockAdjustment)clock);
    }

    private sealed class Done : IActivateAudioInterfaceCompletionHandler, IAgileObject
    {
        public readonly ManualResetEventSlim Rang = new();
        public void ActivateCompleted(IActivateAudioInterfaceAsyncOperation op) => Rang.Set();
    }
    [DllImport("Mmdevapi.dll", ExactSpelling = true, PreserveSig = false)] private static extern void ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid id, ref Variant options, IActivateAudioInterfaceCompletionHandler done, out IActivateAudioInterfaceAsyncOperation op);

    [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct Key { public Guid Set; public int Id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] public struct Variant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public nint Text; [FieldOffset(8)] public int Size; [FieldOffset(16)] public nint Blob; }
    [StructLayout(LayoutKind.Sequential, Pack = 2)] public struct WaveFormat { public ushort Tag, Channels; public int Rate, Bytes; public ushort Block, Bits, Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct KsProperty { public Guid Set; public int Id, Flags; }
    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref Variant v);
}

// The order of the methods is the interface: unused ones only hold their place.
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    void EnumAudioEndpoints(int flow, int state, out IMMDeviceCollection all);
    [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice? d);
    void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d);
}
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceCollection { void GetCount(out int n); void Item(int i, out IMMDevice d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    void Activate(ref Guid id, int context, nint options, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    void OpenPropertyStore(int access, out IPropertyStore store);
    void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    void GetState(out int state);
}
[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyStore { void GetCount(out int n); void GetAt(int i, out Audio.Key key); void GetValue(ref Audio.Key key, out Audio.Variant v); }
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioEndpointVolume
{
    void _1(); void _2(); void _3(); void _4();
    void SetMasterVolumeLevelScalar(float v, ref Guid who);
    void GetMasterVolumeLevel(out float db);
    void GetMasterVolumeLevelScalar(out float v);
    void _8(); void _9(); void _10(); void _11();
    void SetMute([MarshalAs(UnmanagedType.Bool)] bool off, ref Guid who);
    void GetMute([MarshalAs(UnmanagedType.Bool)] out bool off);
}
[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClient
{
    void Initialize(int share, uint flags, long buffer, long period, ref Audio.WaveFormat format, nint session);
    void GetBufferSize(out int frames);
    void _2();
    void GetCurrentPadding(out int frames);
    void _4(); void _5(); void _6();
    void Start();
    void Stop();
    void Reset();
    void SetEventHandle(nint handle);
    void GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}
[ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioCaptureClient
{
    [PreserveSig] int GetBuffer(out nint data, out int frames, out int flags, out long at, out long time);
    void ReleaseBuffer(int frames);
}
[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionManager2 { void _1(); void _2(); void GetSessionEnumerator(out IAudioSessionEnumerator all); }
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionEnumerator { void GetCount(out int n); void GetSession(int i, [MarshalAs(UnmanagedType.Interface)] out IAudioSessionControl2 s); }
[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionControl2
{
    void GetState(out int state);
    void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8();
    void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string? id);
    void _10();
    [PreserveSig] int GetProcessId(out uint pid);
}
[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ISimpleAudioVolume { void _1(); void GetMasterVolume(out float v); void _3(); void GetMute(out bool v); }

[ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioMeterInformation { void GetPeakValue(out float v); }
[ComImport, Guid("1C158861-B533-4B30-B1CF-E853E51C59B8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IChannelAudioVolume { void GetChannelCount(out int n); void SetChannelVolume(int i, float v, ref Guid who); void GetChannelVolume(int i, out float v); }
[ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioRenderClient { void GetBuffer(int frames, out nint data); void ReleaseBuffer(int frames, int flags); }
[ComImport, Guid("F6E4C0A0-46D9-4FB8-BE21-57A3EF2B626C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClockAdjustment { void SetSampleRate(float rate); }
[ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IActivateAudioInterfaceAsyncOperation { void GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IActivateAudioInterfaceCompletionHandler { void ActivateCompleted(IActivateAudioInterfaceAsyncOperation op); }
[ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAgileObject;
[ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDeviceTopology { void GetConnectorCount(out int n); void GetConnector(int i, out IConnector c); }
[ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IConnector { void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id); }
[ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IKsControl { [PreserveSig] int KsProperty(ref Audio.KsProperty ask, int size, nint data, int room, out int got); }
