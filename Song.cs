namespace Earmark;

/// <summary>What is kept of a song: how strong each band is, its loudness and highest peak, and what the person changed by hand.</summary>
public sealed record Heard(float[] Levels, float Loud, float Peak, float Seconds, int Day, float[]? Hand = null);

/// <summary>Listens to a song and works out what would make it sound its best. All sound here is 48 kHz stereo, left and right in turn.</summary>
public sealed class Song
{
    public const int Rate = 48000, Bands = 10;
    private const int Size = 8192, Hop = Size / 2; // 170 ms at a time, twelve times a second
    public static readonly float[] Centers = [31.25f, 62.5f, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    /// <summary>The balance good records share, as octave levels: 5 dB less per octave from 100 Hz to 4 kHz, steeper above, little below 60 Hz.
    /// From Pestana et al., "Spectral characteristics of popular commercial recordings 1950-2010" (AES 135, 2013). An octave is twice as wide as the one before, hence 2 dB a step here.</summary>
    public static readonly float[] Balance = [-9, 0, 0, -2, -4, -6, -8, -10.5f, -15, -23];

    private static readonly float[] Window = [.. Enumerable.Range(0, Size).Select(i => .5f - .5f * MathF.Cos(2 * MathF.PI * i / Size))];
    private static readonly int[] BandOf = [.. Enumerable.Range(0, Size / 2).Select(k => k * (float)Rate / Size is var f && f < 22 ? -1 : Math.Min(Bands - 1, (int)MathF.Floor(MathF.Log2(k * (float)Rate / Size / 22.1f))))];
    private static readonly float[] Ears = [.. Enumerable.Range(0, Size / 2).Select(k => (float)Math.Pow(10, Weight(k * (double)Rate / Size) / 10))];
    private static readonly float[] BandEars = [.. Centers.Select(f => (float)Math.Pow(10, Weight(f) / 10))];

    private readonly float[] _in = new float[Size * 2], _re = new float[Size], _im = new float[Size];
    private readonly double[] _sum = new double[Bands];
    private readonly double[] _steps = new double[80]; // power heard at each loudness from -70 to +9, for the gates
    private readonly int[] _count = new int[80];
    private readonly Heard? _known;
    private readonly float _usual;
    private double _weight;
    private int _fill;

    /// <param name="known">What was kept from the last time it played.</param>
    /// <param name="usual">How loud this player's songs usually are, until this one is known.</param>
    public Song(Heard? known = null, float usual = -14)
    {
        _known = known;
        _usual = usual;
        Hand = known?.Hand;
        Peak = known?.Peak ?? -60;
        if (known == null) return;
        _weight = Math.Min(known.Seconds, 30); // an old impression still gives way to a new one
        for (int b = 0; b < Bands; b++) _sum[b] = _weight * Math.Pow(10, known.Levels[b] / 10);
    }

    public float Seconds { get; private set; }
    /// <summary>The highest sample after the curve, in dB, as the desk reports it.</summary>
    public float Peak { get; set; }
    /// <summary>What the person drew for this song.</summary>
    public float[]? Hand { get; set; }
    /// <summary>The bands as they are this moment, 0 to 1. For the picture.</summary>
    public float[] Now { get; } = new float[Bands];
    /// <summary>How sure the curve is, 0 to 1. A song that was heard before starts at almost 1.</summary>
    public float Sure => (float)(_weight / (_weight + 6));

    public void Hear(ReadOnlySpan<float> x)
    {
        while (x.Length > 0)
        {
            int n = Math.Min(x.Length, Hop * 2 - _fill);
            x[..n].CopyTo(_in.AsSpan(Hop * 2 + _fill));
            x = x[n..];
            if ((_fill += n) < Hop * 2) return;
            _fill = 0;
            Look();
            Array.Copy(_in, Hop * 2, _in, 0, Hop * 2);
        }
    }

    private void Look()
    {
        for (int i = 0; i < Size; i++) { _re[i] = _in[2 * i] * Window[i]; _im[i] = _in[2 * i + 1] * Window[i]; } // left and right in one go
        Fft(_re, _im);
        Span<double> band = stackalloc double[Bands];
        double heard = 0;
        const double Scale = 2.0 / (Size * (.375 * Size));                 // of a Hann window, one side of the spectrum
        for (int k = 1; k < Size / 2; k++)
        {
            int m = Size - k;
            double p = Scale * .5 * (_re[k] * _re[k] + _im[k] * _im[k] + _re[m] * _re[m] + _im[m] * _im[m]);
            heard += p * Ears[k];
            if (BandOf[k] >= 0) band[BandOf[k]] += p;
        }
        for (int b = 0; b < Bands; b++)
        {
            float v = Math.Clamp((float)(10 * Math.Log10(band[b] + 1e-9) - Balance[b] + 42) / 40, 0, 1);
            Now[b] += (v > Now[b] ? .8f : .35f) * (v - Now[b]);
        }
        double loud = -.691 + 10 * Math.Log10(heard + 1e-12);
        if (loud < -60) return;                                            // a pause says nothing about the song
        const float Step = (float)Hop / Rate;
        int at = Math.Clamp((int)(loud + 70), 0, 79);
        _steps[at] += heard;
        _count[at]++;
        Seconds += Step;
        _weight += Step;
        for (int b = 0; b < Bands; b++) _sum[b] += Step * band[b];
    }

    public float[] Levels => [.. _sum.Select(s => (float)(10 * Math.Log10(s / Math.Max(_weight, 1e-6) + 1e-12)))];

    /// <summary>Loudness over the whole song so far, in LUFS. Quiet parts don't count, as in ITU-R BS.1770.</summary>
    public float Loud
    {
        get
        {
            double Mean(int from) { double p = 0; int n = 0; for (int i = Math.Max(from, 0); i < 80; i++) { p += _steps[i]; n += _count[i]; } return n == 0 ? 0 : p / n; }
            double all = Mean(0), own = all == 0 ? 0 : Mean((int)(-.691 + 10 * Math.Log10(all) - 10 + 70));
            double before = Math.Pow(10, ((_known?.Loud ?? _usual) + .691) / 10), w = _known != null ? Math.Min(_known.Seconds, 30) : 4;
            return (float)(-.691 + 10 * Math.Log10((before * w + own * Seconds) / (w + Seconds)));
        }
    }

    /// <summary>What to change in each band, in dB, so the song comes closer to the balance good records share. A song that is already there is left alone.</summary>
    /// <param name="strength">0 to 1.</param>
    public float[] Fit(float strength)
    {
        var d = new float[Bands];
        if (_weight < .5) return d;
        var own = Levels;
        for (int b = 0; b < Bands; b++) d[b] = own[b] - Balance[b];
        float mid = d[2..8].Order().Skip(2).Take(2).Average();             // the middle of 125 Hz to 4 kHz says how loud it is as a whole
        var fix = new float[Bands];
        for (int b = 0; b < Bands; b++)
        {
            float off = d[b] - mid, free = off > 0 && b < 3 ? 4 : 1.5f;    // music made with a lot of bass keeps it
            float past = MathF.Sign(off) * MathF.Max(0, MathF.Abs(off) - free);
            float want = -.6f * past * (off < 0 ? Math.Clamp((18 + off) / 6, 0, 1) : 1); // a band with nothing in it only has noise to lift
            fix[b] = Math.Clamp(want, -5, b == 0 ? 2 : b == 9 ? 3 : 5);         // small speakers can't do much with the lowest octave
        }
        var even = new float[Bands];
        for (int b = 0; b < Bands; b++) even[b] = strength * Sure * (.6f * fix[b] + .2f * fix[Math.Max(b - 1, 0)] + .2f * fix[Math.Min(b + 1, Bands - 1)]);
        return even;
    }

    /// <summary>How much louder this curve makes the song, in dB, so that can be taken off again: louder always seems better, and that would be cheating.</summary>
    public float Lift(float[] curve)
    {
        double was = 1e-12, now = 1e-12;
        for (int b = 0; b < Bands; b++) { double p = _sum[b] * BandEars[b]; was += p; now += p * Math.Pow(10, curve[b] / 10); }
        return (float)(10 * Math.Log10(now / was));
    }

    /// <summary>How much to turn it up or down, in dB.</summary>
    /// <param name="volume">same: as loud as it came. even: every song alike. louder: what the player took away, given back.</param>
    /// <param name="lift">What the curve already adds.</param>
    public float Gain(string volume, float lift)
    {
        float loud = Loud, top = MathF.Max(Peak, -3 - (Seconds + (_known?.Seconds ?? 0)) * .2f);     // a new song may still have its loudest moment to come
        float want = volume switch { "even" => Math.Clamp(-14 - loud, -12, 6), "louder" => Math.Clamp(-9 - loud, 0, 6), _ => 0 };
        return MathF.Min(want - lift, 1 - top);                           // the limiter may take 2 dB off a peak, which nobody hears
    }

    public Heard Keep(int day) => new([.. Levels.Select(v => MathF.Round(v, 1))], MathF.Round(Loud, 1), MathF.Round(Peak, 1), MathF.Round((float)Math.Min(_weight, 600)), day, Hand);

    /// <summary>What ears need more of when the volume is low, per dB below normal: how ISO 226's equal loudness curves move between 80 and 50 phon.</summary>
    private static readonly float[] Quiet = [.37f, .37f, .27f, .16f, .06f, 0, 0, 0, 0, .1f];
    /// <param name="volume">The PC's volume, in dB below full.</param>
    public static float[] Low(float volume) => [.. Quiet.Select(q => q * .5f * Math.Clamp(-volume - 8, 0, 30))]; // half of it: how loud full is in your ear isn't known

    /// <summary>The K weighting of BS.1770, in dB: how much a frequency counts towards loudness.</summary>
    private static double Weight(double f)
    {
        double w = 2 * Math.PI * f / Rate;
        double Of(double b0, double b1, double b2, double a1, double a2)
        {
            double Mag(double x, double y, double z) => Math.Pow(x + y * Math.Cos(w) + z * Math.Cos(2 * w), 2) + Math.Pow(y * Math.Sin(w) + z * Math.Sin(2 * w), 2);
            return 10 * Math.Log10(Mag(b0, b1, b2) / Mag(1, a1, a2) + 1e-12);
        }
        return Of(1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, .73248077421585) + Of(1, -2, 1, -1.99004745483398, .99007225036621);
    }

    private static void Fft(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j |= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double a = -2 * Math.PI / len;
            for (int k = 0; k < len / 2; k++)
            {
                float c = (float)Math.Cos(a * k), s = (float)Math.Sin(a * k);
                for (int i = k; i < n; i += len)
                {
                    int j = i + len / 2;
                    float x = re[j] * c - im[j] * s, y = re[j] * s + im[j] * c;
                    re[j] = re[i] - x; im[j] = im[i] - y; re[i] += x; im[i] += y;
                }
            }
        }
    }
}

/// <summary>Carries out what was decided: the curve, the volume, and a limiter so nothing ever distorts. Everything glides.</summary>
public sealed class Desk
{
    private const int Ahead = 120;                                        // the limiter sees 2.5 ms into the future
    public static readonly float Ceiling = MathF.Pow(10, -1 / 20f);       // 1 dB is left for what the codec adds
    private static readonly double[,] Unmix = Invert();

    private readonly float[] _curve = new float[Song.Bands];              // as it is now
    private readonly double[,] _k = new double[Song.Bands, 5], _z = new double[Song.Bands, 4];
    private readonly float[] _wait = new float[Ahead * 2], _need = new float[Ahead], _low = new float[Ahead];
    private float _gain, _hold = 1, _sumLow = Ahead;
    private int _at, _busy;
    private bool _flat = true;

    public Desk() { Array.Fill(_need, 1); Array.Fill(_low, 1); }

    /// <summary>What to go to, in dB.</summary>
    public float[] Curve { get; set; } = new float[Song.Bands];
    public float Gain { get; set; }
    /// <summary>How fast, in dB a second. Fast at the start of a song and for comparing, slow in between.</summary>
    public float Pace { get; set; } = 3;
    /// <summary>The highest sample after the curve and before the volume since it was last asked for.</summary>
    public float Peak { get; private set; }
    public float TakePeak() { float p = Peak; Peak = 0; return p; }

    public void Run(Span<float> x)
    {
        float step = Pace * (x.Length / 2) / Song.Rate, from = MathF.Pow(10, _gain / 20);
        bool moved = false;
        for (int b = 0; b < Song.Bands; b++)
        {
            float d = Math.Clamp(Curve[b] - _curve[b], -step, step);
            if (MathF.Abs(d) > 1e-4f) { _curve[b] += d; moved = true; }
        }
        if (moved) Set(_curve);
        _gain += Math.Clamp(Gain - _gain, -2 * step, step);
        float to = MathF.Pow(10, _gain / 20);
        if (!_flat)
            for (int b = 0; b < Song.Bands; b++)
                for (int c = 0; c < 2; c++)
                {
                    double b0 = _k[b, 0], b1 = _k[b, 1], b2 = _k[b, 2], a1 = _k[b, 3], a2 = _k[b, 4], z1 = _z[b, 2 * c], z2 = _z[b, 2 * c + 1];
                    for (int i = c; i < x.Length; i += 2)
                    {
                        double v = x[i] + 1e-18, y = b0 * v + z1;          // the speck keeps silence from becoming numbers too small to be fast
                        z1 = b1 * v - a1 * y + z2; z2 = b2 * v - a2 * y; x[i] = (float)y;
                    }
                    _z[b, 2 * c] = z1; _z[b, 2 * c + 1] = z2;
                }
        for (int i = 0; i < x.Length; i += 2)
        {
            float g = from + (to - from) * i / x.Length;
            Peak = MathF.Max(Peak, MathF.Max(MathF.Abs(x[i]), MathF.Abs(x[i + 1])));
            Limit(ref x[i], ref x[i + 1], g);
        }
    }

    // The lowest gain any sample ahead needs, averaged over the same stretch: that gets there exactly in time and never clicks.
    private void Limit(ref float l, ref float r, float g)
    {
        l *= g; r *= g;
        float top = MathF.Max(MathF.Abs(l), MathF.Abs(r));
        _need[_at] = top > Ceiling ? Ceiling / top : 1;
        float low = 1;
        if (_need[_at] < 1) _busy = Ahead;
        if (_busy > 0) { _busy--; foreach (var n in _need) low = MathF.Min(low, n); }
        _hold = MathF.Min(low, _hold + (1 - _hold) * .00017f);            // lets go over an eighth of a second
        _sumLow += _hold - _low[_at];
        _low[_at] = _hold;
        float k = MathF.Min(1, _sumLow / Ahead);
        (l, _wait[2 * _at]) = (Math.Clamp(_wait[2 * _at] * k, -Ceiling, Ceiling), l);
        (r, _wait[2 * _at + 1]) = (Math.Clamp(_wait[2 * _at + 1] * k, -Ceiling, Ceiling), r);
        if (++_at < Ahead) return;
        _at = 0;
        _sumLow = _low.Sum();                                             // so rounding never adds up
    }

    /// <summary>Ten filters lean on each other, so each gets what makes the sum come out right.</summary>
    private void Set(float[] curve)
    {
        _flat = curve.All(v => MathF.Abs(v) < .01f);
        for (int i = 0; i < Song.Bands; i++)
        {
            double g = 0;
            for (int j = 0; j < Song.Bands; j++) g += Unmix[i, j] * curve[j];
            var k = Bell(Song.Centers[i], g);
            for (int c = 0; c < 5; c++) _k[i, c] = k[c];
        }
    }

    private static double[] Bell(double f, double db) // the usual peaking filter, an octave wide
    {
        double a = Math.Pow(10, db / 40), w = 2 * Math.PI * f / Song.Rate, s = Math.Sin(w) / (2 * 1.41), c = Math.Cos(w), a0 = 1 + s / a;
        return [(1 + s * a) / a0, -2 * c / a0, (1 - s * a) / a0, -2 * c / a0, (1 - s / a) / a0];
    }

    private static double At(double[] k, double f)
    {
        double w = 2 * Math.PI * f / Song.Rate;
        double Mag(double x, double y, double z) => Math.Pow(x + y * Math.Cos(w) + z * Math.Cos(2 * w), 2) + Math.Pow(y * Math.Sin(w) + z * Math.Sin(2 * w), 2);
        return 10 * Math.Log10(Mag(k[0], k[1], k[2]) / Mag(1, k[3], k[4]));
    }

    private static double[,] Invert()
    {
        const int N = Song.Bands;
        var m = new double[N, 2 * N];
        for (int j = 0; j < N; j++) { var k = Bell(Song.Centers[j], 4); for (int i = 0; i < N; i++) m[i, j] = At(k, Song.Centers[i]) / 4; m[j, N + j] = 1; }
        for (int c = 0; c < N; c++) // the middle always outweighs its neighbours, so no swapping is needed
        {
            double p = m[c, c];
            for (int j = 0; j < 2 * N; j++) m[c, j] /= p;
            for (int i = 0; i < N; i++) if (i != c && m[i, c] is var q and not 0) for (int j = 0; j < 2 * N; j++) m[i, j] -= q * m[c, j];
        }
        var r = new double[N, N];
        for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) r[i, j] = m[i, N + j];
        return r;
    }
}
