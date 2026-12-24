using System.Diagnostics;
using System.Runtime.InteropServices;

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
    private static string Text(IMMDevice d, string set, int id)
    {
        d.OpenPropertyStore(0, out var store);
        var key = new Key { Set = new(set), Id = id };
        store.GetValue(ref key, out var v);
        try { return v.Type == 31 ? Marshal.PtrToStringUni(v.Text) ?? "" : ""; }
        finally { PropVariantClear(ref v); }
    }
    public static string Name(IMMDevice d) => Text(d, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
    private static string Bus(IMMDevice d) => Text(d, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 24);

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
                    if (state == 1 && s.GetProcessId(out uint pid) == 0 && pid != 0) who.Add(pid);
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

    [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct Key { public Guid Set; public int Id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] public struct Variant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public nint Text; }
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
}
[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyStore { void GetCount(out int n); void GetAt(int i, out Audio.Key key); void GetValue(ref Audio.Key key, out Audio.Variant v); }
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioEndpointVolume
{
    void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11();
    void SetMute([MarshalAs(UnmanagedType.Bool)] bool off, ref Guid who);
    void GetMute([MarshalAs(UnmanagedType.Bool)] out bool off);
}
[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClient
{
    void Initialize(int share, uint flags, long buffer, long period, ref Audio.WaveFormat format, nint session);
    void _1(); void _2(); void _3(); void _4(); void _5(); void _6();
    void Start();
    void Stop();
    void _7(); void _8();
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
    void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10();
    [PreserveSig] int GetProcessId(out uint pid);
}
[ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDeviceTopology { void GetConnectorCount(out int n); void GetConnector(int i, out IConnector c); }
[ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IConnector { void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id); }
[ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IKsControl { [PreserveSig] int KsProperty(ref Audio.KsProperty ask, int size, nint data, int room, out int got); }
