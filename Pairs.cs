using System.Text.RegularExpressions;

namespace Earmark;

/// <summary>How one pair is evened out. Model: the measured headphones to go by, when its own name doesn't say. Own: what its owner liked best in the listening test, and that wins.</summary>
public sealed record Fitted(string? Model = null, float[]? Own = null, bool Off = false);

/// <summary>What thousands of headphones do to sound, as the ten bands that undo it. Others measured them, AutoEq collected them.</summary>
internal static partial class Measured
{
    /// <summary>How far each band is followed, in dB. Small speakers can't do much in the lowest octave, and nobody measures the highest one reliably.</summary>
    private static readonly float[] Reach = [4, 6, 6, 6, 6, 6, 6, 6, 4, 2];

    private static IEnumerable<string[]> Rows() => File.ReadLines(Path.Combine(AppContext.BaseDirectory, "pairs.txt")).Where(l => l[0] != '#').Select(l => l.Split('|'));
    private static string Key(string s) => new([.. s.Replace("+", "plus").ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    /// <summary>A name without what follows in brackets, like "(ANC on)" or the number Samsung adds. One or two characters are part of the name, as in "Ear (2)".</summary>
    private static string Plain(string s) => Extra().Replace(s, "");
    [GeneratedRegex(@"\s*\([^)]{3,}\)|^LE[_-]| by Nothing", RegexOptions.IgnoreCase)] private static partial Regex Extra();

    /// <summary>The measured headphones with this Bluetooth or USB name, which often leaves out the maker. Null when none or several fit.</summary>
    public static string? Match(string called)
    {
        var name = Key(Plain(called));
        if (name.Length < 5 || called == "Headphones") return null;
        var fit = Rows().Select(r => (Name: r[0], Key: Key(Plain(r[0])))).Where(r => r.Key.EndsWith(name)).ToList();
        if (fit.Exists(r => r.Key == name)) fit.RemoveAll(r => r.Key != name);
        return fit.DistinctBy(r => r.Key).Count() != 1 ? null : fit.MinBy(r => !r.Name.Contains('(') ? 0 : r.Name.Contains("(ANC on", StringComparison.OrdinalIgnoreCase) ? 1 : 2).Name;
    }

    public static float[]? Curve(string? model) => model != null && Rows().FirstOrDefault(r => r[0] == model) is { } row ? [.. row[1].Split(',').Select((v, b) => Math.Clamp(int.Parse(v) / 10f, -Reach[b], Reach[b]))] : null;

    /// <summary>Names with every word that was typed, the shortest first.</summary>
    public static string[] Search(string text)
    {
        var words = text.Split(' ').Select(Key).Where(w => w != "").ToArray();
        return words.Length == 0 ? [] : [.. Rows().Select(r => r[0]).Where(n => Key(n) is var k && words.All(k.Contains)).OrderBy(n => n.Length).Take(7)];
    }
}

/// <summary>Finds the sound someone likes best in their own pair, by asking eight times which of two is better: first in big steps, then in small ones.
/// Both are equally loud and come in random order, so nobody picks the louder one or the first one.</summary>
/// <param name="from">What the pair is evened out with already.</param>
public sealed class Trial(float[] from, Random? dice = null)
{
    public const int Rounds = 8;
    public static readonly string[] Areas = ["bass", "voices", "treble", "warmth"];
    private static readonly float[][] Shapes = [[1, 1, .7f, .2f, 0, 0, 0, 0, 0, 0], [0, 0, 0, 0, .2f, .6f, 1, .6f, 0, 0], [0, 0, 0, 0, 0, 0, 0, .5f, 1, .7f], [0, 0, .3f, 1, .8f, .2f, 0, 0, 0, 0]];
    private readonly Random _dice = dice ?? Random.Shared;
    private readonly float[] _at = new float[4];
    private bool? _swap;

    public int Round { get; private set; }
    public bool Done => Round == Rounds;
    public string Area => Areas[Round % 4];
    private float Step => Round < 4 ? 3 : 1.5f;
    private float Up(int side) { _swap ??= _dice.Next(2) == 1; return (side == 1) != _swap ? Step : -Step; }

    /// <summary>What was found so far, on top of what was there.</summary>
    public float[] Curve => Add(0);
    /// <param name="side">0 or 1.</param>
    public float[] Side(int side) => Add(Up(side));
    private float[] Add(float more) => [.. from.Select((v, b) => Math.Clamp(v + Shapes.Select((s, a) => s[b] * (_at[a] + (a == Round % 4 ? more : 0))).Sum(), -6, 6))];

    /// <param name="side">The better one, or 2 when there is nothing between them.</param>
    public void Pick(int side)
    {
        if (Done) return;
        if (side is 0 or 1) _at[Round % 4] += Up(side);
        Round++;
        _swap = null;
    }
}
