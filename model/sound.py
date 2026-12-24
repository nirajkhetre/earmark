"""Composes the pop-up sounds (sounds/*.opus) from scratch: struck porcelain, water, breath and a magnetic lid.

Needs numpy, scipy and ffmpeg. Run it from the project folder: python model/sound.py [name...]
Every sound opens with the drop letting go of the screen edge (0.1 s); pop.html skips that part when the card is already open.
"""
import pathlib, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt

SR = 48000
OUT = pathlib.Path(__file__).parent.parent / "sounds"
D3, A3, D4, FS4, A4, D5, E5, FS5, A5, B5, D6, E6, FS6, A6 = (440 * 2 ** (n / 12) for n in (-19, -12, -7, -3, 0, 5, 7, 9, 12, 14, 17, 19, 21, 24))


class Mix:
    def __init__(self, seconds, seed=1):
        self.x = np.zeros((int(seconds * SR), 2)); self.wet = np.zeros_like(self.x); self.rng = np.random.default_rng(seed)

    def add(self, at, s, pan=0., gain=1., room=.25):
        """Equal-power pan; room is how much of it reaches the reverb."""
        i = int(at * SR); s = np.asarray(s)[: len(self.x) - i]
        a = (np.asarray(pan)[: len(s)] if np.ndim(pan) else pan) * np.pi / 4 + np.pi / 4
        lr = np.stack([np.cos(a) * s, np.sin(a) * s], 1) * gain * 1.414 if s.ndim == 1 else s * gain
        self.x[i:i + len(s)] += lr; self.wet[i:i + len(s)] += lr * room

    def out(self):
        n = int(.9 * SR); t = np.arange(n) / SR
        ir = self.rng.standard_normal((n, 2)) * np.exp(-t / .16)[:, None] * (1 - np.exp(-t / .012))[:, None]
        ir = sosfilt(butter(1, [260, 4200], "band", fs=SR, output="sos"), ir, axis=0); ir /= np.sqrt((ir ** 2).sum(0))
        y = self.x + np.stack([fftconvolve(self.wet[:, c], ir[:, c])[: len(self.x)] for c in (0, 1)], 1)
        y = sosfilt(butter(2, 28, "high", fs=SR, output="sos"), y, axis=0)
        fade = int(.12 * SR); y[-fade:] *= np.cos(np.linspace(0, np.pi / 2, fade))[:, None] ** 2
        return y


time = lambda s: np.arange(int(s * SR)) / SR
rise = lambda t, a: 1 - np.exp(-t / a)


def bowl(f, decay=.26, soft=.004, bright=1.):
    """Glazed porcelain, touched rather than hit: the high partials die almost at once, so it never rings like a piano."""
    t = time(decay * 7); y = 0
    for r, g, d in ((1, 1, 1), (2.005, .20, .55), (2.76, .13 * bright, .30), (5.40, .06 * bright, .13), (8.93, .025 * bright, .06)):
        if f * r < 15000: y = y + g * np.sin(2 * np.pi * f * r * t) * np.exp(-t / (decay * d))
    return y * rise(t, soft)


def drop(f=900, up=1.5, decay=.035):
    """A drop meeting water is a shrinking air bubble: a short tone that bends upwards."""
    t = time(decay * 8); return np.sin(2 * np.pi * np.cumsum(f * (1 + up * rise(t, decay * 1.6))) / SR) * np.exp(-t / decay) * rise(t, .0015)


def thump(f=70, decay=.09, fall=.6):
    t = time(decay * 7); return np.sin(2 * np.pi * np.cumsum(f * (1 + fall * np.exp(-t / .022))) / SR) * np.exp(-t / decay) * rise(t, .003)


def click(rng, body=(1150, 2350, 3900), decay=.011, snap=.5):
    """Hard plastic meeting hard plastic: three damped modes under a grain of noise."""
    t = time(decay * 9); y = sum(g * np.sin(2 * np.pi * f * t + p) * np.exp(-t / (decay * d)) for f, g, d, p in zip(body, (1, .6, .35), (1, .7, .45), (0, 1, 2)))
    n = sosfilt(butter(2, [1800, 9000], "band", fs=SR, output="sos"), rng.standard_normal(len(t))); return y * .6 + n * np.exp(-t / .0035) * snap


def air(rng, seconds, open_, level):
    """Room noise in stereo whose top end follows open_ (0 shut, 1 open), the way it does when a bud seals."""
    t = time(seconds); u = t / seconds; o, y = open_(u), 0
    for lo, hi, need in ((90, 220, 0), (220, 500, .12), (500, 1100, .3), (1100, 2400, .5), (2400, 5200, .68), (5200, 11000, .84)):
        n = sosfilt(butter(2, [lo, hi], "band", fs=SR, output="sos"), rng.standard_normal((2, len(t)))); n /= n.std()
        y = y + n * np.clip((o - need) / .22, 0, 1) * (lo / 90) ** -.42
    return (y * level(u)).T * .2


hump = lambda a, b: (lambda u: np.clip(u / a, 0, 1) ** 2 * np.clip((1 - u) / b, 0, 1) ** 1.6)
SOUNDS = {}
def sound(seconds, quieter=0.):
    def wrap(f): SOUNDS[f.__name__.strip("_").replace("_", "-")] = (f, seconds, quieter); return f
    return wrap


def let_go(m, gain=.16): m.add(.10, drop(1250, .9, .022), 0, gain, .6)


@sound(2.0)
def link(m):                       # one touch for each bud, left then right, and a glint on top
    let_go(m); m.add(.42, bowl(D5, .30), -.6, .55, .4); m.add(.42, bowl(D4, .34, .012, .3), -.3, .25)
    m.add(.57, bowl(A5, .34), .6, .50, .5); m.add(.72, bowl(E6, .22, .010, .4), 0, .13, 1.)

@sound(1.7)
def one(m):                        # half of the pair: only one touch, and it waits for the other
    let_go(m); m.add(.42, bowl(D5, .34), 0, .55, .45); m.add(.42, bowl(D4, .34, .012, .3), 0, .25); m.add(.62, bowl(E5, .2, .02, .2), 0, .10, 1.)

@sound(1.6, 3)
def gone(m):
    let_go(m); m.add(.34, bowl(A4, .24, .008, .5), .4, .5, .4); m.add(.50, bowl(D4, .34, .010, .4), -.4, .5, .5); m.add(1.0, drop(700, -.35, .05), 0, .14, .8)

@sound(2.2)
def _in(m):                        # the room, then the seal, then quiet with a warm floor under it
    let_go(m); m.add(.12, air(m.rng, .92, lambda u: np.interp(u, [0, .3, .66, .82, 1], [.5, 1, .92, .15, 0]), hump(.35, .12)), 0, .62, 0)
    m.add(.80, thump(82, .10), 0, .85, .1); m.add(.795, click(m.rng, (420, 760, 1300), .012, .10), 0, .16, .1)
    m.add(.86, bowl(D3 * 2, .42, .05, .1), 0, .30, .4); m.add(.90, bowl(A4, .40, .06, .1), 0, .16, .6)

@sound(2.0)
def out(m):                        # a small suction pop, and the room comes back
    let_go(m); m.add(.60, drop(330, 1.6, .030), 0, .8, .3); m.add(.62, air(m.rng, 1.1, lambda u: np.interp(u, [0, .12, .4, 1], [0, .55, 1, .9]), hump(.16, .75)), 0, .62, 0)
    m.add(.66, bowl(FS5, .20, .012, .5), 0, .20, .6)

@sound(2.5)
def case(m):                       # the bud finds its magnet, the lid shuts, the charge starts
    let_go(m); m.add(.80, click(m.rng), 0, .42, .15); m.add(.835, click(m.rng, (820, 1700, 3100), .014, .35), 0, .55, .2); m.add(.835, thump(150, .030, .3), 0, .35, .1)
    m.add(1.38, click(m.rng, (560, 1240, 2600), .020, .6), 0, .85, .25); m.add(1.38, thump(118, .050, .35), 0, .75, .15); m.add(1.405, click(m.rng, (900, 2050, 3300), .010, .3), 0, .22, .2)
    t = time(.62); m.add(1.56, np.sin(2 * np.pi * np.cumsum(np.interp(t, [0, .62], [D5, A5])) / SR) * hump(.35, .6)(t / .62), 0, .13, .8); m.add(1.98, bowl(A5, .2, .01, .4), 0, .16, .8)

@sound(2.5)
def full(m):                       # a glass being filled: the gulps climb as the air above runs out
    let_go(m)
    for k in range(9): u = k / 8; m.add(.48 + .80 * u ** .86, drop(300 * 2 ** (u * 1.55), .55, .034 - .012 * u), (-.35, .35)[k % 2], .42 - .12 * u, .35)
    for f, d, p in ((D5, 0, -.4), (A5, .05, .4), (FS6, .11, 0)): m.add(1.36 + d, bowl(f, .38, .006, .6), p, .32, .7)

@sound(1.7)
def low(m):                        # two muted wooden steps down; it asks, it doesn't alarm
    let_go(m, .1)
    for at, f in ((.36, FS4), (.60, D4 * 2 ** (-1 / 12))): m.add(at, bowl(f, .17, .006, .25), 0, .7, .35); m.add(at, thump(f / 2, .06, .15), 0, .3, .1)

def hushed(m, depth, tail):        # noise cancelling: the room is pulled down to a floor that depends on the level
    let_go(m, .09); m.add(.10, air(m.rng, .24 + tail, lambda u: np.interp(u, [0, .25, .75, 1], [.6, 1, 1 - depth, .9 - depth]), hump(.25, .35)), 0, .62, 0)
# the pill's sounds are shorter and softer than the cards': they come often
@sound(1.5, 3)
def noise_max(m): hushed(m, .98, .42); m.add(.46, thump(58, .16, .35), 0, .8, .1); m.add(.48, bowl(D4, .34, .04, .1), 0, .34, .5); m.add(.52, bowl(A4, .30, .05, .1), 0, .14, .7)
@sound(1.3, 3)
def noise_mid(m): hushed(m, .72, .36); m.add(.44, thump(74, .10, .3), 0, .55, .1); m.add(.46, bowl(FS4, .27, .03, .15), 0, .36, .5)
@sound(1.2, 3)
def noise_low(m): hushed(m, .48, .30); m.add(.42, bowl(A4, .21, .02, .2), 0, .36, .5)
@sound(1.5, 3)
def noise_clear(m):                # a window opens
    let_go(m, .09); m.add(.16, air(m.rng, 1.0, lambda u: np.interp(u, [0, .35, 1], [.05, 1, 1]), hump(.3, .6)), 0, .55, 0)
    m.add(.28, bowl(A5, .22, .010, .6), -.5, .28, .8); m.add(.38, bowl(E6, .20, .010, .5), .5, .22, 1.); m.add(.50, bowl(A6, .12, .012, .3), 0, .07, 1.)
@sound(1.0, 4)
def noise_off(m): let_go(m, .09); m.add(.28, bowl(D5, .11, .006, .4), 0, .5, .3); m.add(.28, thump(190, .035, .2), 0, .3, .1)
@sound(1.7, 3)
def noise_smart(m):                # it listens, leans in, lets go, and settles
    let_go(m, .09)
    for at, f, to, p in ((.26, D5, A4, -.4), (.64, A4, E5, .4), (1.0, E5, D5, 0)):
        t = time(.36); m.add(at, np.sin(2 * np.pi * np.cumsum(to + (f - to) * np.exp(-t / .05)) / SR) * np.exp(-t / .10) * rise(t, .006), p, .42, .5)
    m.add(1.0, bowl(D4, .26, .02, .2), 0, .22, .5)

RUNGS = (D5, E5, FS5, A5, B5, D6, E6, FS6)
@sound(2.0)
def game_on(m):                    # the slab locks, the lights run outwards, and it is armed
    let_go(m)
    for p in (-.5, .5): m.add(.38 + (p > 0) * .022, click(m.rng, (880, 1900, 3500), .012, .6), p, .55, .1)
    m.add(.385, thump(82, .12, .9), 0, .8, .05); m.add(.38, air(m.rng, .52, lambda u: .2 + .7 * u, hump(.9, .1)), 0, .40, .05)
    for k, f in enumerate(RUNGS): p = (-1) ** k * k / 9; m.add(.54 + k * .036, click(m.rng, (1500 + 240 * k, 3100 + 300 * k, 5200), .005, .4), p, .20, .1); m.add(.54 + k * .036, bowl(f, .055, .001, 1.4), p, .15, .3)
    t = time(1.0); stab = sum(g * np.sin(2 * np.pi * f * t) for f, g in ((D3, .8), (A3, .6), (D4, .55), (A4, .35), (D5, .25)))
    m.add(.85, thump(50, .26, .5), 0, .9, .05); m.add(.85, np.tanh(stab * 1.5) * np.exp(-t / .19) * rise(t, .004), 0, .34, .45); m.add(.87, bowl(A5, .26, .004, 1.1), 0, .16, .9)
@sound(2.0, 2)
def game_off(m):                   # the lights run back in, the power falls away, and it is porcelain again
    let_go(m)
    for k, f in enumerate(RUNGS[::-1]): m.add(.50 + k * .028, bowl(f, .045, .001, 1.), (-1) ** k * (7 - k) / 9, .15, .3)
    t = time(.75); f = 58 + 290 * np.exp(-t / .16); m.add(.56, np.tanh(1.6 * np.sin(2 * np.pi * np.cumsum(f) / SR)) * np.exp(-t / .24) * rise(t, .02), 0, .42, .25)
    m.add(.87, air(m.rng, .40, lambda u: .75 * (1 - u), hump(.15, .8)), 0, .30, .05); m.add(1.14, click(m.rng, (640, 1400, 2500), .014, .3), 0, .34, .15); m.add(1.16, bowl(D5, .20, .008, .4), 0, .34, .4)

def strum(m, shape):               # the curve, played from the bass up; each band is as loud as it is raised
    let_go(m, .09)
    for k, (f, g) in enumerate(zip((D3, A3, D4, A4, D5, FS5, A5), shape)): m.add(.26 + k * .052, bowl(f, .26 - .02 * k, .005, .5), -.6 + k * .2, g * (1.35 if f < 300 else 1) * .42, .4)
@sound(1.5, 3)
def eq_0(m): strum(m, (.7, .7, .7, .7, .7, .7, .7))
@sound(1.5, 3)
def eq_1(m): strum(m, (1.5, 1.4, 1., .5, .3, .2, .15)); m.add(.26, thump(58, .14, .3), -.3, .7, .05)
@sound(1.5, 3)
def eq_2(m): strum(m, (.2, .3, .6, 1.1, 1.2, .9, .5))
@sound(1.5, 3)
def eq_3(m): strum(m, (.9, .7, .5, .5, .7, .9, .8))

@sound(2.2)
def space_on(m):                   # one tone walks a full circle around your head
    let_go(m); t = time(1.25); u = t / 1.25; a = 2 * np.pi * u
    for f, g in ((D5, .34), (A5, .16), (D6, .05)): m.add(.36, np.sin(2 * np.pi * f * t) * hump(.12, .55)(u) * (.72 + .28 * np.cos(a)), .95 * np.sin(a), g, .55)
    m.add(1.42, bowl(A5, .3, .01, .6), 0, .24, 1.)
@sound(1.5, 2)
def space_off(m): let_go(m); t = time(.5); u = t / .5; m.add(.34, np.sin(2 * np.pi * A5 * t) * hump(.1, .7)(u), .9 * np.cos(u * 9) * (1 - u), .28, .3); m.add(.74, bowl(D5, .2, .008, .4), 0, .42, .15)

@sound(2.2)
def bass_on(m):                    # a wave rolls through and settles; the overtones keep it audible on small speakers
    let_go(m)
    for at, g, f in ((.52, 1, 52), (.80, .72, 58), (1.08, .5, 65), (1.36, .3, 73)):
        t = time(.34); s = np.sin(2 * np.pi * f * t) * hump(.22, .75)(t / .34); m.add(at, np.tanh(s * 2.2), 0, g * .8, .05); m.add(at, bowl(f * 4, .12, .02, .1), 0, g * .16, .3)
@sound(1.4, 2)
def bass_off(m): let_go(m); m.add(.36, thump(88, .13, -.35), 0, .8, .05); m.add(.38, bowl(D4, .2, .012, .3), 0, .3, .4)

@sound(1.3, 3)
def move(m):                       # a breath of air carries two soft notes across
    let_go(m, .09); m.add(.24, air(m.rng, .46, lambda u: .25 + .6 * np.sin(np.pi * u), hump(.4, .5)), 0, .30, .1)
    m.add(.30, bowl(A4, .20, .010, .4), 0, .40, .5); m.add(.46, bowl(E5, .24, .008, .5), 0, .44, .6)
@sound(1.3, 5)
def talk(m):                       # the room is let in, very gently: somebody is about to say something
    let_go(m, .06); m.add(.24, air(m.rng, .8, lambda u: np.interp(u, [0, .4, 1], [.05, .9, 1]), hump(.4, .55)), 0, .5, 0); m.add(.34, bowl(FS5, .20, .02, .3), 0, .20, .8)
@sound(1.0, 3)
def mic_on(m): let_go(m, .08); m.add(.27, click(m.rng, (900, 1900, 3300), .008, .25), 0, .30, .1); m.add(.28, bowl(A4, .12, .006, .4), 0, .34, .3); m.add(.38, bowl(E5, .16, .006, .4), 0, .40, .4)
@sound(1.0, 3)
def mic_off(m): let_go(m, .08); m.add(.27, bowl(E5, .10, .006, .4), 0, .34, .3); m.add(.37, bowl(A4, .13, .006, .3), 0, .42, .3); m.add(.37, thump(120, .04, .2), 0, .30, .05)
@sound(1.5, 3)
def ask(m): let_go(m, .09); m.add(.30, bowl(D5, .20, .010, .4), -.2, .36, .5); m.add(.48, bowl(B5, .28, .012, .4), .2, .32, .8)       # left open, like a question
@sound(1.4, 3)
def kept(m):                       # the question's note, answered
    let_go(m, .09); m.add(.27, bowl(B5, .12, .006, .4), .2, .26, .4); m.add(.37, bowl(D5, .26, .010, .4), 0, .42, .5); m.add(.37, bowl(A5, .24, .012, .3), 0, .20, .7)


def loud(y):
    """The loudest 200 ms as an ear hears it (A-weighting, near enough), in dB."""
    w = sosfilt(butter(1, 500, "high", fs=SR, output="sos"), sosfilt(butter(1, 9000, "low", fs=SR, output="sos"), y, axis=0), axis=0)
    p = np.convolve((w ** 2).mean(1), np.ones(9600) / 9600, "valid"); return 10 * np.log10(p.max() + 1e-12)


def make(item):
    name, (f, seconds, quieter) = item
    m = Mix(seconds, seed=sum(map(ord, name))); f(m); y = m.out()
    y *= 10 ** ((-29 - quieter - loud(y)) / 20); peak = np.abs(y).max(); y *= min(1, .42 / peak)   # one loudness for all, never a jolt
    raw = (y * 32767).astype("<i2").tobytes()
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "s16le", "-ar", str(SR), "-ac", "2", "-i", "-", "-c:a", "libopus", "-b:a", "112k", str(OUT / f"{name}.opus")], input=raw, check=True)
    assert np.abs(y[:200]).max() < .01 and np.abs(y[-50:]).max() < 1e-3, f"{name} starts or ends with a click"
    spec = np.abs(np.fft.rfft(y.mean(1))) ** 2; hz = np.fft.rfftfreq(len(y), 1 / SR)
    return f"{name:12} {seconds:.1f} s  loudness {loud(y):6.1f} dB  peak {20 * np.log10(np.abs(y).max()):6.1f} dB  centre {int((spec * hz).sum() / spec.sum()):5} Hz  {(OUT / (name + '.opus')).stat().st_size / 1024:.0f} KB"


if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    with ThreadPoolExecutor(4) as pool: print(*pool.map(make, [i for i in SOUNDS.items() if i[0] in sys.argv[1:] or not sys.argv[1:]]), sep="\n")
