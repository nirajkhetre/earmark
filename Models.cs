using System.Numerics;

namespace Earmark;

public sealed record Tuning(int Id, string Name);
/// <summary>A noise mode that a long hold can stop at, and its bit.</summary>
public sealed record Stop(int Bit, string Name);

/// <summary>What the buds can't say about themselves: how their family numbers things, and what HeyMelody, realme Link or Nothing X calls their sounds.</summary>
/// <param name="Noise">The first letter is the layout of the noise modes. x: ten bands instead of six, 2: room for two own curves, t: its own codes for skipping, n: a neckband, s: answers under a number of its own, q: says it can ring but stays quiet. Only Nothing and CMF: h: headphones, p: pressed instead of tapped, l: sounds by kind of music, a: an advanced curve, b: a bass level, 3: in three steps, f, k or c: spatial audio that stays put, follows the head, or sounds like a concert or a cinema, e: only one sound effect at a time, o: the first ones, without a curve, 5 or 6: where their treble sits.</param>
/// <param name="Touch">Per kind of touch, a bit for each thing it can be set to.</param>
public sealed record Model(string Id, string Name, string Noise, string Eq, byte[] Switches, int[] Touch)
{
    /// <summary>The Nord Buds 4 Pro: the only ones with a 3D model of their own, and tried command by command on a real pair.</summary>
    public const string Own = "066814";

    // Known limit: everything below except the Nord Buds 4 Pro comes from protocol notes, not from buds in hand.
    // id | name | noise and extras | sounds, @ the firmware they came with | switches | touches: tap, double, triple, hold, slide, long hold, double and hold
    private const string Table = """
        060414 | OnePlus Buds | -t |  |  | 0 65
        068414 | OnePlus Buds | -t |  |  | 0 65
        063C14 | OnePlus Buds 3 | A | 0 Balanced,1 Bass,2 Serenade,3 Bold@119 | 04 11 06 1B 1D | 204 2265 2261 80 E00
        066054 | OnePlus Buds 3V | - | 0 Balanced,1 Bass,2 Serenade | 11 06 1B | 204 2265 2261 0 0 218
        065414 | OnePlus Buds 4 | D | 0 Balanced,1 Serenade,2 Bass | 04 11 06 1B 1D | 204 2265 2261 80 E00
        062814 | OnePlus Buds Ace | B2 | 0 Balanced,1 Bass,2 Bold | 06 1D | 204 2265 2261 80 0 1200
        064C14 | OnePlus Buds Ace 2 | B | 3 Balanced,4 Serenade,5 Bass | 11 06 1B 1D | 204 2265 2261 80 0 218
        066414 | OnePlus Buds Ace 3 | Ax | 0 Balanced,1 Bass,2 Serenade | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 E00
        06E410 | OnePlus Buds Clip | - | 0 Balanced,1 Clear & Crisp@130,2 Serenade,3 Vibrant,4 Dynaudio | 04 11 06 1B 37 | 0 2265 2279 0 600
        061814 | OnePlus Buds N | - | 0 Balanced,1 Bass,2 Serenade,3 Bold | 06 | 204 265 261 0 0 1200
        060C14 | OnePlus Buds Pro | P | 0 Balanced,1 Bass,2 Serenade,3 Bold | 04 11 | 0 0 21 80
        062014 | OnePlus Buds Pro 2 | A | 0 Balanced,1 Bass,2 Serenade,3 Bold,7 Hans Zimmer@165 | 04 11 06 1D | 204 2265 2261 80
        063014 | OnePlus Buds Pro 2 | A | 0 Balanced,1 Bass,2 Serenade,3 Bold,7 Hans Zimmer@165 | 04 11 06 1D | 204 2265 2261 80
        063414 | OnePlus Buds Pro 2R | A | 0 Balanced,1 Bass,2 Serenade,3 Bold,7 Hans Zimmer@165 | 04 11 06 1D | 204 2265 2261 80
        064014 | OnePlus Buds Pro 3 | A | 0 Balanced,1 Bold,2 Serenade,3 Bass,7 Dynaudio | 04 11 06 1D | 204 2265 2261 80 E00
        067814 | OnePlus Buds Pro 4 | Dx | 0 Balanced,1 Bold,2 Serenade,3 Bass,7 Dynaudio | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 E00
        064814 | OnePlus Buds V | - | 0 Balanced,1 Bold,2 Bass | 06 | 204 2265 2261 0 0 1200
        060814 | OnePlus Buds Z | -t |  |  | 0 65
        068814 | OnePlus Buds Z | -t |  |  | 0 65
        061014 | OnePlus Buds Z2 | C | 0 Balanced,1 Bass,2 Serenade,3 Bold | 04 | 264 265 265 80 0 1200
        051014 | OnePlus Bullets Wireless Z3 | -n | 0 Balanced,1 Bass,2 Bold,3 Serenade | 1B 1D | 4 40 20 1
        050C14 | OnePlus BulletsWireless Z2 ANC | Bn | 0 Balanced,1 Bass,2 Bold,3 Serenade | 1D |
        067414 | OnePlus Flow Buds | Fx | 0 Balanced,1 Bass,2 Serenade | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 E00
        061414 | OnePlus Nord Buds | - | 0 Balanced,1 Bass,2 Serenade,3 Bold | 06 | 204 265 261 0 0 1200
        062414 | OnePlus Nord Buds 2 | B2 | 0 Balanced,1 Bass,2 Bold,3 Serenade | 06 1D | 204 2265 2261 80 0 1200
        062C14 | OnePlus Nord Buds 2r | - | 0 Balanced,1 Bold,2 Bass | 06 | 204 2265 2261 0 0 1200
        065014 | OnePlus Nord Buds 3 | B | 3 Balanced,4 Serenade,5 Bass | 11 06 1B 1D | 204 2265 2261 80 0 218
        064414 | OnePlus Nord Buds 3 Pro | A | 3 Balanced,4 Serenade,5 Bass | 04 11 06 1B 1D | 204 2265 2261 80 0 218
        065854 | OnePlus Nord Buds 3r | - | 0 Balanced,1 Bass,2 Serenade | 11 06 1B | 204 2265 2261 0 0 218
        067014 | OnePlus Nord Buds 4 | Ax | 0 Balanced,1 Serenade,2 Bass | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 0 218
        066814 | OnePlus Nord Buds 4 Pro | Ax | 0 Balanced,1 Bass,2 Serenade | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 E00
        061C14 | OnePlus Nord Buds CE | - | 0 Balanced,1 Bass,2 Serenade,3 Gentle | 06 | 204 2265 2261
        065C14 | OnePlus Open Buds | - | 0 Default,1 Vibrant,2 Pure Vocals,3 Bass | 06 | 0 2265 2279 218
        061810 | OPPO Enco Air | - |  |  | 0 265 2201 218
        062810 | OPPO Enco Air Lite | - |  | 06 | 204 264 2201 218
        063410 | OPPO Enco Air2 | - | 0 Original,1 Bass Boost,2 Clear Vocals | 06 | 0 264 2201 218
        066C10 | OPPO Enco Air2 | - | 0 Original,1 Bass Boost,2 Clear Vocals | 06 1B | 204 2265 2261 218
        063810 | OPPO Enco Air2 Pro | B | 0 Original,1 Bass Boost,2 Clear Vocals | 04 06 | 204 264 2201 80 0 1218
        064410 | OPPO Enco Air2i | - | 0 Original,1 Bass Boost,2 Clear Vocals | 06 | 204 2265 2261 218
        064C10 | OPPO Enco Air3 | - | 0 Original,1 Bass Boost,2 Clear Vocals | 11 06 1B | 204 2265 2261 218
        065C10 | OPPO Enco Air3 Pro | A | 0 Original,1 Bass Boost,2 Natural Inspiration | 04 11 06 1B | 204 2265 2261 80 0 218
        067010 | OPPO Enco Air3i | - | 0 Original,1 Bass Boost,2 Clear Vocals | 06 1B | 204 2265 2261 218
        068810 | OPPO Enco Air3i | - | 0 Original,1 Bass Boost,2 Clear Vocals | 06 | 204 2265 2261 218
        067810 | OPPO Enco Air3s | - | 0 Original,1 Bass Boost,2 Clear Vocals | 11 06 1B | 204 2265 2261 218
        069010 | OPPO Enco Air4 | B | 0 Original,1 Bass Boost,2 Clear Vocals | 11 06 1B | 204 2265 2261 80 0 218
        06B050 | OPPO Enco Air4 | - | 0 Nature Balance,1 Clear Vocals,2 Bass Boost | 11 06 1B | 204 2265 2261 0 0 218
        067C10 | OPPO Enco Air4 Pro | A | 0 Original,1 Bass Boost,2 Clear Vocals | 04 11 06 1B | 204 2265 2261 80 0 218
        069850 | OPPO Enco Air4i | - | 0 Nature Balance,1 Clear Vocals,2 Bass Boost | 11 06 1B | 204 2265 2261 0 0 218
        06F010 | OPPO Enco Air4s | B | 0 Original,1 Bass Boost,2 Clear Vocals | 11 06 1B | 204 2265 2261 80 0 218
        06D810 | OPPO Enco Air5 | Ax | 0 Ultimate,1 Pure Vocals,2 Thundering Bass | 04 11 06 1B 27 28 37 | 204 2265 2261 2281 0 218
        06C410 | OPPO Enco Air5 Pro | Ax | 0 Ultimate,1 Thundering Bass,2 Pure Vocals | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 E00
        06C810 | OPPO Enco Air5s | Fx | 0 Ultimate,1 Thundering Bass,2 Pure Vocals | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 E00
        06E810 | OPPO Enco Air5s | Fx | 0 Ultimate,1 Thundering Bass,2 Pure Vocals | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 E00
        062410 | OPPO Enco Buds | - |  | 06 | 204 264 2201 218
        064810 | OPPO Enco Buds2 | - | 0 Original,1 Bass Boost,2 Clear Vocals | 06 | 204 2265 2261 218
        068010 | OPPO Enco Buds2 Pro | - | 0 Balanced,1 Bold,2 Bass | 06 | 204 2265 2261 0 0 1200
        06A450 | OPPO Enco Buds3 | - | 0 Nature Balance,1 Clear Vocals,2 Bass Boost | 11 06 1B | 204 2265 2261 0 0 218
        06A850 | OPPO Enco Buds3 Pro | - | 0 Nature Balance,1 Clear Vocals,2 Bass Boost | 11 06 | 204 2265 2261 0 0 218
        06A010 | OPPO Enco Buds3 Pro+ | B | 0 Original,1 Bass Boost,2 Clear Vocals | 11 06 1B | 204 2265 2261 80 0 218
        06F450 | OPPO Enco Buds3s | - | 0 Ultimate,1 Thundering Bass,2 Pure Vocals | 11 06 1B | 204 2265 2261 0 0 218
        06B810 | OPPO Enco Clip | - | 0 Default,1 Vibrant,2 Pure Vocals,3 Bass | 04 11 06 1B | 0 2265 2279 218
        06E010 | OPPO Enco Clip2 | - | 0 Ultimate,2 Pure Vocals,3 Vibrant,4 Dynaudio | 04 11 06 1B 37 | 0 2265 2279 0 600
        060410 | OPPO Enco Free | - |  |  | 0 5
        062010 | OPPO Enco Free2 | B | 0 Original,1 Dynamic Bass,2 Clear Vocals,3 Clear | 04 11 06 | 204 264 2201 80 E00
        064010 | OPPO Enco Free2i | B | 0 Original,1 Dynamic Bass,2 Clear Vocals,3 Clear | 04 11 06 | 204 264 2201 80 E00
        066010 | OPPO Enco Free3 | A | 0 Original,1 Bass Boost,2 Natural Inspiration | 04 11 06 1B | 204 2265 2261 80 0 218
        068C10 | OPPO Enco Free4 | D | 0 Ultimate,1 Pure Vocals,2 Thundering Bass,7 Vibrant@118 | 04 11 06 1B | 204 2265 2261 80 E00
        06C010 | OPPO Enco Free4 | D | 0 Ultimate,1 Pure Vocals,2 Thundering Bass,3 Dynaudio,7 Vibrant@118 | 04 11 06 1B | 204 2265 2261 80 E00
        050410 | OPPO Enco M31 | -n |  |  |
        050C10 | OPPO Enco M33 | Bn | 0 Original,1 Bass Boost,2 Bold,3 Clear Vocals | 1D |
        061C10 | OPPO Enco Play | - |  |  | 0 265 2201 218
        063010 | OPPO Enco R | - | 0 Original,1 Bass Boost,2 Clear Vocals,3 Gentle | 06 | 204 2265 2261 218
        065010 | OPPO Enco R Pro | B | 0 Reno Dawn,1 Bass Boost,2 Clear Vocals | 04 06 | 204 264 2201 80 0 1218
        065810 | OPPO Enco R2 | - | 0 Reno Sunrise,1 Bass Boost,2 Clear Vocals | 11 06 1B | 204 2265 2261 218
        068410 | OPPO Enco R3 | - | 0 Reno Galaxy,1 Bass Boost,2 Clear Vocals | 06 1B | 204 2265 2261 218
        069C10 | OPPO Enco R3 Pro | A | 0 Galactic,1 Bass Boost,2 Clear Vocals | 04 11 06 1B | 204 2265 2261 80 0 218
        06AC50 | OPPO Enco R4 | - | 0 Nature Balance,1 Clear Vocals,2 Bass Boost | 11 06 1B | 204 2265 2261 0 0 218
        06B450 | OPPO Enco R5 | - | 0 Nature Balance,1 Clear Vocals,2 Bass Boost | 11 06 1B | 204 2265 2261 0 0 218
        061010 | OPPO Enco W11 | - |  | 06 |
        060810 | OPPO Enco W31 | - |  |  |
        062C10 | OPPO Enco W31 Lite | - |  | 06 |
        060C10 | OPPO Enco W51 | - |  | 04 | 0 2E5 201
        061410 | OPPO Enco X | C | 0 Default,1 Dynaudio Simple,2 Dynaudio Warm | 04 | 0 264 201 80 E00 1200
        063C10 | OPPO Enco X2 | A | 0 Dynaudio Real,1 Dynaudio Simple,2 Dynaudio Punchy,3 Joe Hisaishi,4 Enco X Classic@112 | 04 11 06 | 264 265 265 80 E00
        067410 | OPPO Enco X3 | A | 0 Ultimate,1 HD Clarity,2 Pure Vocals,3 Thundering Bass,7 Dynaudio | 04 11 06 1B | 204 2265 2261 80 E00
        066810 | OPPO Enco X3i | A | 0 Original,1 Bass Boost,2 Clear Vocals,3 Bold@119 | 04 11 06 1B 1D | 204 2265 2261 80 E00
        06BC10 | OPPO Enco X3s | D | 0 Ultimate,1 Pure Vocals,2 Thundering Bass,3 Dynaudio,8 Dynaudio Vocal@136 | 04 11 06 1B | 204 2265 2261 80 E00
        06EC10 | OPPO Enco X4 | Dx | 0 Dynaudio Original,1 Crisp Highs,2 Pure Vocals,3 Thundering Bass,7 Dynaudio Hi-Res | 04 11 06 1B 1D 27 28 37 | 204 2265 2261 2281 E00
        060412 | OPPO O-Free | - |  | 06 |
        C70A70 | DIZO GoPods | - |  |  |
        C70A6F | DIZO GoPods D | - |  |  |
        C70A6E | DIZO Wireless | -n |  |  |
        3D59CF | realme Buds Air | - |  |  |
        BA5D56 | realme Buds Air 2 | - |  |  |
        1B5374 | realme Buds Air 2 Neo | - |  |  |
        060812 | realme Buds Air 3 | - |  |  |
        061812 | realme Buds Air 3 Neo | - |  |  |
        061012 | realme Buds Air 3S | - | = | 06 | 0 27D 27D 27D
        062012 | realme Buds Air 5 | R | = | 04 06 | 0 245 3279 2281
        061C12 | realme Buds Air 5 Pro | R | = | 04 11 06 1B | 0 245 2279 2281
        F85450 | realme Buds Air Neo | - |  |  |
        200006 | realme Buds Air Pro | Q |  | 04 |
        063412 | realme Buds Air6 | R | = | 04 06 | 0 245 3279 2281
        063012 | realme Buds Air6 Pro | R | = | 04 11 06 1B | 0 245 2279 2281
        064812 | realme Buds Air7 | R | = | 04 11 06 1B | 0 245 2279 2281
        064C12 | realme Buds Air7 Pro | R | = | 04 11 06 1B | 0 245 2261 2281
        066812 | realme Buds Air8 | R | = | 04 11 06 1B | 0 245 2279 2281
        066C12 | realme Buds Air8 Pro | R | = | 04 11 06 1B | 0 245 2261 2281
        065C12 | realme Buds Clip | - | = | 11 06 1B | 0 245 2279
        064012 | realme Buds N1 | S | = | 11 06 1B | 0 245 2279 2281
        063812 | realme Buds N1 Pro | R | = | 04 06 | 0 245 3279 2281
        693878 | realme Buds Q2 | - |  |  |
        060C12 | realme Buds Q2s | - |  |  |
        064412 | realme Buds T01 | -s |  | 06 | 0 27D 27D 27D
        060020 | realme Buds T100 | -s |  | 06 |
        061412 | realme Buds T100 | -s |  | 06 |
        062812 | realme Buds T110 | -s |  | 06 | 0 27D 27D 27D
        065452 | realme Buds T200 | Q | = | 11 06 1B | 0 245 2279 2281
        065052 | realme Buds T200 Lite | -q | = | 11 06 | 0 27D 27D 27D
        065852 | realme Buds T200x | Qq | = | 11 06 | 0 27D 227D 2281
        062412 | realme Buds T300 | Q2 | = | 06 1B | 0 245 3279 2281
        063C12 | realme Buds T310 | S | = | 11 06 1B | 0 245 2279 2281
        067052 | realme Buds T500 | Q | = | 11 06 1B | 0 245 2279 2281
        066452 | realme Buds T500 Pro | R | = | 04 11 06 1B | 0 245 2279 2281
        067452 | realme Buds T500 Pro Harry Potter Edition | R | = | 04 11 06 1B | 0 245 2279 2281
        C1E2B1 | realme Buds Wireless 2 | -n |  |  |
        C70A6D | realme Buds Wireless 2 Neo | -n |  |  |
        050412 | realme Buds Wireless 2S | -n |  |  |
        050812 | realme Buds Wireless 3 | Qn | = | 11 06 1B |
        050C12 | realme Buds Wireless 3 Neo | -n | = | 11 06 | 2265 2265 2265 2265
        051412 | realme Buds Wireless 5 ANC | Rn | = | 11 06 1B | 2265 2265 2265 2265
        051C52 | realme Buds Wireless 6 | -n | = | 11 06 1B | 2265 2265 2265 2265
        052052 | realme Buds Wireless 6 ANC | Rn | = | 11 06 1B | 2265 2265 2265 2265
        051812 | realme Buds Wireless 6 Neo | -n | = | 11 06 1B | 2265 2265 2265 2265
        E3009F | realme Buds Wireless Pro | -n |  |  |
        066012 | realme TechLife Buds | - | = | 11 06 1B | 0 245 2279
        067852 | realme TechLife Buds T500 Pro | R | = | 04 11 06 1B | 0 245 2279 2281
        B181 | Nothing Ear (1) | Ho | N | 04 06 | 0 0 261 280
        B155 | Nothing Ear (2) | Npa | N | 04 06 11 | 0 61 61 99 0 0 299
        B157 | Nothing Ear (stick) | -pa5 | N | 04 06 | 0 61 61 19 0 0 219
        B171 | Nothing Ear | Npab | N | 04 06 11 | 0 61 61 99 0 0 299
        B162 | Nothing Ear (a) | Npb | N | 04 06 11 | 0 61 61 99 0 0 299
        B174 | Nothing Ear (open) | -pa | N | 06 11 | 0 61 61 19 0 0 219
        B173 | Nothing Ear (3) | Npabf | N | 04 06 11 | 0 61 261 299 0 0 299
        B190 | Nothing Ear (3a) | Npaf | N | 04 06 11 | 0 61 261 299 0 0 299
        B170 | Nothing Headphone (1) | Nhabke5 | N | 04 06 11 | 1C281 0 0 280 0 0 1C281
        B192 | Nothing Headphone (1) Pro | Nha5 | N | 04 06 11 | 8281 0 0 280 0 0 8281
        B186 | Nothing Headphone (a) | Nhabc35 | N | 06 11 | 18281 0 0 280 0 0 18281
        B163 | CMF Buds Pro | M | N | 04 06 | 0 65 61 81 0 0 219
        B168 | CMF Buds | Olb6 | D | 04 06 11 | 0 265 261 281 0 0 219
        B172 | CMF Buds Pro 2 | Nlbf6 | D | 04 06 11 | 0 265 261 281 0 0 219
        B185 | CMF Buds 2a | Olb6 | 7 Dirac,G | 06 11 | 0 265 261 281 0 0 219
        B179 | CMF Buds 2 | Nlbf6 | D | 04 06 11 | 0 265 261 281 0 0 219
        B184 | CMF Buds 2 Plus | Nlbf6 | G | 04 06 11 | 0 265 261 281 0 0 219
        B193 | CMF Buds Neo | Nlbf | 8 Immersion Boost,G | 06 11 | 0 265 261 281 0 0 219
        B189 | CMF Clip Pro | -plbf3 | G | 06 11 | 0 261 261 219 0 0 219
        B175 | CMF Headphone Pro | Nhlbc5 | G | 06 11 | C281 0 0 80 60000 0 C281
        B164 | CMF Neckband Pro | Nnpbf6 | N | 06 11 | 0 61 61 80
        """;

    private const string Realme = "0 Nature Balance,1 Bass Boost,2 Clear Vocals,3 Clear Bass"; // "=" in the table
    private const string Plain = "0 Balanced,3 More Bass,2 More Treble,1 Voice", Genres = "3 Pop,1 Rock,2 Electronic,4 Enhance Vocals,5 Classical"; // "N" and "G"; "D" has Dirac before the genres
    private static string Named(string sounds) => sounds switch { "=" => Realme, "N" => Plain, "D" => "0 Dirac OPTEO," + Genres, _ => sounds.EndsWith('G') ? sounds[..^1] + Genres : sounds };

    public static readonly Model[] All = [.. Table.Split('\n').Select(l => l.Split('|', StringSplitOptions.TrimEntries)).Select(c => new Model(c[0], c[1], c[2], Named(c[3]), Convert.FromHexString(c[4].Replace(" ", "")),
        [.. c[5].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => Convert.ToInt32(x, 16))]))];

    /// <summary>Some Nothing and CMF buds leave the maker out of their Bluetooth name.</summary>
    private static string Full(string called) => called.StartsWith("Ear (", StringComparison.OrdinalIgnoreCase) ? "Nothing " + called : called is "Buds Pro" or "Neckband Pro" ? "CMF " + called : called;

    /// <summary>By the name first, because some buds report the id of a sister model. New buds of these makers are taken for what the recent ones are; for anything else only the basics show.</summary>
    public static Model Find(string? id, string called)
    {
        called = Full(called);
        id = id?[..4] switch { "1001" => "060414", "1002" => "060814", "1081" => "068414", "1082" => "068814", _ => id }; // one id per colour
        var same = All.Where(m => m.Name.Equals(called, StringComparison.OrdinalIgnoreCase)).ToList();
        return same.Find(m => m.Id == id) ?? same.FirstOrDefault() ?? Array.Find(All, m => m.Id == id)
            ?? (called.StartsWith("realme", StringComparison.OrdinalIgnoreCase) ? new("", called, "Q", Realme, [0x11, 0x06], [0, 0x245, 0x2279, 0x2281])
            : Spoken(called) ? new("", called, (called[0] is 'C' or 'c' ? "Nlbf" : "Npabf") + (called.Contains("Headphone") ? "h5" : called[0] is 'C' or 'c' ? "6" : ""), Named(called[0] is 'C' or 'c' ? "D" : "N"), [0x04, 0x06, 0x11], called.Contains("Headphone") ? [0x8281, 0, 0, 0x280, 0, 0, 0x8281] : [0, 0x61, 0x61, 0x99, 0, 0, 0x299])
            : Sonic(called) ? new("", called, called.StartsWith("WI-", StringComparison.OrdinalIgnoreCase) ? "Yn" : called.StartsWith('L') || called.StartsWith("WF-", StringComparison.OrdinalIgnoreCase) ? "Y" : "Yh", "", [], [])
            : Ours(called) ? new("", called, "A", "", [0x04, 0x11, 0x06, 0x1D], [0x204, 0x2265, 0x2261, 0x80, 0xE00]) : new("", called, "-", "", [0x06], []));
    }

    /// <summary>Buds this app can talk to, going by their name. Their makers' speakers and phones aren't.</summary>
    public static bool Ours(string called) => (called != Full(called) || Sonic(called) || new[] { "OnePlus ", "OPPO ", "realme ", "DIZO ", "Nothing ", "CMF ", "(Ear (" }.Any(x => called.Contains(x, StringComparison.OrdinalIgnoreCase))) && !called.Contains("Speaker", StringComparison.OrdinalIgnoreCase);

    private static bool Spoken(string called) => called.StartsWith("Nothing ", StringComparison.OrdinalIgnoreCase) || called.StartsWith("CMF ", StringComparison.OrdinalIgnoreCase);
    private static bool Sonic(string called) => new[] { "WH-", "WF-", "WI-", "LinkBuds", "ULT WEAR" }.Any(x => called.StartsWith(x, StringComparison.OrdinalIgnoreCase));
    /// <summary>They speak Sony's language.</summary>
    public bool Sy => Noise[0] == 'Y';
    /// <summary>They speak the language of Nothing instead of OPPO's.</summary>
    public bool Nt => Spoken(Name);
    public bool Over => Noise.Contains('h');
    public bool Neck => Noise.Contains('n') || Over;
    /// <summary>They feel being in an ear. The others say something constant, so it is never believed.</summary>
    public bool Wears => Switches.Contains((byte)0x04);
    /// <summary>The switch for game mode. Newer buds have a whole mode of that name, for the others it is low latency.</summary>
    public int Game => Switches.Contains((byte)0x28) ? 0x28 : 0x06;
    public int[] Bands => Nt ? [140, 980, Treble] : Noise.Contains('x') ? Ten : Six;
    public int Treble => Noise.Contains('6') ? 6900 : Noise.Contains('5') ? 3500 : 3400;
    public string[] Spaces => !Nt ? [] : Noise.Contains('k') ? ["Off", "Fixed", "Head tracking"] : Noise.Contains('c') ? ["Off", "Concert", "Cinema"] : Noise.Contains('f') ? ["Off", "Fixed"] : [];

    /// <summary>Nothing X's own words for what HeyMelody calls something else.</summary>
    public Dictionary<string, string>? Words => Sy ? new() { ["29"] = "Clear Bass", ["clear"] = "Ambient sound" } : !Nt ? null : new() { ["max"] = "High", ["mid"] = "Mid", ["smart"] = "Adaptive", ["4"] = Over ? "Auto-pause" : "In-ear detection", ["6"] = "Low lag mode", ["27"] = "Spatial audio", ["29"] = Name.StartsWith('C') ? "Ultra Bass" : "Bass Enhance" };
    public string[]? Acts => Sy ? ["Touch", "Noise button"] : !Nt ? null : Over ? ["Button", "", "", "Hold the roller", "Slider", "", "Hold the button"]
        : Noise.Contains('p') ? ["Press", "Double press", "Triple press", "Press and hold", "", "", "Double press and hold"] : ["Tap", "Double tap", "Triple tap", "Tap and hold", "", "", "Double tap and hold"];
    public static readonly int[] Ten = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000], Six = [62, 250, 1000, 4000, 8000, 16000];
    public int Curves => Noise.Contains('2') ? 2 : 3;

    /// <summary>Which bit sets which noise mode, quiet to loud.</summary>
    public (string Name, int Bit)[] Modes => Noise[0] switch
    {
        'A' => [("off", 0), ("clear", 2), ("low", 6), ("mid", 5), ("max", 4), ("smart", 7)],
        'D' => [("off", 0), ("clear", 2), ("adaptive", 11), ("low", 6), ("mid", 5), ("max", 4), ("smart", 7)],
        'F' => [("off", 0), ("clear", 2), ("low", 6), ("max", 4), ("smart", 7)],
        'B' => [("off", 1), ("clear", 2), ("max", 0)],
        'C' => [("off", 0), ("clear", 1), ("low", 2), ("max", 3)],
        'P' => [("off", 0), ("clear", 1), ("low", 2), ("max", 3), ("smart", 4)],
        'R' => [("off", 0), ("clear", 1), ("low", 2), ("mid", 4), ("max", 3), ("smart", 5)],
        'S' => [("off", 0), ("clear", 1), ("low", 2), ("mid", 4), ("max", 3)],
        'Q' => [("off", 0), ("clear", 1), ("max", 3)],
        'N' => [("off", 5), ("clear", 7), ("low", 3), ("mid", 2), ("max", 1), ("smart", 4)], // Nothing and CMF send the number itself
        'M' => [("off", 5), ("clear", 7), ("low", 3), ("mid", 2), ("max", 1)],
        'H' => [("off", 5), ("clear", 7), ("low", 3), ("max", 1)],
        'O' => [("off", 5), ("clear", 7), ("max", 1)],
        'Y' => [("off", 0), ("clear", 1), ("max", 2)],
        _ => [],
    };

    /// <summary>What a long hold can step through.</summary>
    public Stop[] Stops => Noise[0] switch
    {
        'A' or 'F' => [new(2, "Noise cancelling"), new(4, "Transparency"), new(1, "Off")],
        'D' => [new(2, "Noise cancelling"), new(4, "Transparency"), new(0x800, "Adaptive"), new(1, "Off")],
        'B' => [new(1, "Noise cancelling"), new(4, "Transparency"), new(2, "Off")],
        'R' or 'S' or 'Q' => [new(8, "Noise cancelling"), new(2, "Transparency"), new(1, "Off")],
        'N' or 'M' or 'H' or 'O' => [new(2, "Noise cancelling"), new(0x80, "Transparency"), new(0x20, "Off")],
        'Y' => [new(4, "Noise cancelling"), new(2, "Ambient sound"), new(1, "Off")],
        'C' => [new(8, "Max"), new(4, "Low"), new(2, "Transparency"), new(1, "Off")],
        _ => [],
    };

    /// <summary>The mode in a report. The newer families report some modes under a second bit.</summary>
    public string? Mode(int raw)
    {
        if (!BitOperations.IsPow2(raw)) return null;
        int bit = BitOperations.TrailingZeroCount(raw);
        return Array.Find(Modes, m => m.Bit == bit).Name ?? (Noise[0], bit) switch
        {
            ('A' or 'D' or 'F', 1) => "max", ('A' or 'D' or 'F', 3) => "off", ('A' or 'D' or 'F', 8 or 9) or ('B', 3) => "clear", ('D', 12 or 13 or 14) => "adaptive", ('O' or 'H', 2 or 3 or 4) => "max", _ => null,
        };
    }

    /// <summary>The sounds this firmware has.</summary>
    public Tuning[] Sounds(int firmware) => [.. Eq.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split('@')).Where(s => s.Length == 1 || int.Parse(s[1]) <= firmware)
        .Select(s => s[0].Split(' ', 2)).Select(s => new Tuning(int.Parse(s[0]), s[1]))];

    /// <summary>What each kind of touch can be set to, in the order to offer it.</summary>
    public int[][] Touches
    {
        get
        {
            bool old = Noise.Contains('t');
            (int Bit, int Fn)[] all = [(128, 8), (4, 1), (32, old ? 4 : 5), (64, old ? 5 : 6), (1024, 7), (2048, 10), (1, 3), (256, 9), (8, 11), (16, 12), (4096, 13), (8192, 17), (0x4000, 14), (0x8000, 15), (0x10000, 16), (0x20000, 18), (0x40000, 19), (512, 0)];
            return [.. Touch.Select(t => all.Where(a => (t & a.Bit) != 0).Select(a => a.Fn).ToArray())];
        }
    }
}
