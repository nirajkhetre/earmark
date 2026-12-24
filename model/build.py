"""Builds buds.bin: the 3D model of the Nord Buds 4 Pro, their case, and the ear they go into.
Builds common.bin: the design every other model is shown with. It borrows the ear and the ear tips.

    python model/build.py [common]        (needs numpy, scipy, scikit-image)

Everything is in millimetres. The smooth organic parts are distance fields turned into meshes, with
normals taken from the field itself. The case shell and the ear tip are laid out point by point, so
their creases stay crisp. Slots, grilles, pins, the touch groove and the logo are drawn by the shader.

A bud's origin is the centre of its round body, sitting as it does in the left of the case:
+x towards the middle of the case, +y up, +z to the front. The other bud is the mirror image.
"""
import json
import pathlib
import struct
import sys

import numpy as np
from scipy.interpolate import CubicSpline
from scipy.ndimage import map_coordinates
from skimage.measure import marching_cubes

V = lambda *a: np.array(a, float)
length = lambda p: np.sqrt((p * p).sum(-1))
unit = lambda p: p / np.maximum(length(p), 1e-9)[..., None]


def smin(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * h * k / 6


def ellipsoid(p, r):
    k0, k1 = length(p / r), length(p / (r * r))
    return k0 * (k0 - 1) / np.maximum(k1, 1e-9)


# ---------------------------------------------------------------- the bud

TIP = unit(V(0.82, -0.36, -0.40))                    # where the ear tip points
STEM_X, STEM_TOP, STEM_END = -8.7, 8.0, -23.6        # stage.js counts on these for both designs
BODY, BLEND = V(9.0, 8.85, 8.4), 6.0                 # half sizes, and how softly the stem grows out of it
STEM_R, STEM_WIDE, STEM_K = 2.72, 0.79, 2.5          # radius, how much it is stretched to the front, how flat its faces are


def stem(p):
    """A flattened pill, a touch fuller at the top where it turns into the lobe."""
    up = np.clip((p[..., 1] + 2) / 8, 0, 1)
    up = up * up * (3 - 2 * up)
    r = STEM_R + up * 0.62
    y = p[..., 1] - np.clip(p[..., 1], STEM_END + 2.9, STEM_TOP - 3.34)
    x, z = np.abs(p[..., 0] - STEM_X), np.abs(p[..., 2]) * np.minimum(STEM_WIDE + 0.11 * up, 1)
    k = np.maximum(STEM_K - 0.4 * up, 2)
    flat = (x ** k + z ** k + 1e-9) ** (1 / k)
    return np.sqrt(flat * flat + y * y) - r


def bud(p):
    body = ellipsoid(p, BODY)
    h = p @ TIP
    nozzle = np.maximum(length(p - h[..., None] * TIP) - 3.4, np.abs(h - 6) - 7.4)
    return smin(smin(body, nozzle, 2.4), stem(p), BLEND - 1.6 * np.clip((-4 - p[..., 1]) / 5, 0, 1))


def tip_solid(p):
    """Roughly the ear tip, for shading and for the hollow in the case."""
    h = p @ TIP
    r = length(p - h[..., None] * TIP)
    dome = lambda R, H: np.sqrt((r / R) ** 2 + (np.maximum(h - 7.1, 0) / H) ** 2) - 1
    return np.maximum(np.maximum(dome(6.95, 8.7) * 6, -dome(6.1, 7.4) * 5), 7.1 - h)


# ---------------------------------------------------------------- the case

A, B, N = 31.0, 25.0, 3.0            # half width, half height, how square the outline is
ZB, DOME, P = 6.7, 6.3, 2.4          # half thickness of the side band, bulge of the faces
SEAM = 8.5                           # height at which the lid parts from the base
SEAT = V(-14.7, SEAM + 3.0, 1.0)     # where a bud's centre sits in the case

if COMMON := sys.argv[1:] == ["common"]:             # a pebble, and a bud with a slim round stem
    BODY, BLEND, STEM_R, STEM_WIDE, STEM_K = V(8.7, 8.9, 8.2), 7.4, 2.55, 1.0, 2.0
    A, B, N, ZB, DOME, P, SEAM = 33.0, 24.6, 2.65, 4.5, 9.0, 2.3, 7.4
    SEAT = V(-14.7, SEAM + 3.0, 0.8)

rho = lambda x, y: (np.abs(x / A) ** N + np.abs(y / B) ** N) ** (1 / N)
half_width = lambda y: A * np.maximum(1 - np.abs(y / B) ** N, 0) ** (1 / N)
face = lambda x, y: ZB + DOME * (1 - np.minimum(rho(x, y), 1) ** P)


def inside(x, y, z):
    """Distance-like: how far a point of the slice at height y is outside the outline."""
    e = 0.01
    slope = (face(x + e, y) - face(x - e, y)) / (2 * e)
    return np.maximum(np.abs(x) - half_width(y), (np.abs(z) - face(x, y)) / np.sqrt(1 + slope ** 2))


def hollow(p):
    """Room for both buds, kept clear all the way up so that they can be lifted out."""
    d = np.full(p.shape[:-1], 1e9)
    for side in (1, -1):
        for t in np.linspace(0, 22, 23):
            q = p * V(side, 1, 1) - SEAT - V(0, t, 0)
            d = np.minimum(d, np.minimum(bud(q), length(q - TIP * 9.6) - 7.0))
    return d - 0.55


DECK, ROOF = SEAM + 1.15, SEAM + 1.4


def tray(p):
    return -smin(-(p[..., 1] - DECK), hollow(p), 2.2)


def lid_inside(p):
    dents = np.minimum(*(ellipsoid(p * V(s, 1, 1) - V(-14.0, SEAM, 0), V(12.9, 12.4, 9.9)) for s in (1, -1)))
    return -smin(-(ROOF - p[..., 1]), dents, 1.6)


# ---------------------------------------------------------------- the ear

# A left ear seen from the side, sculpted like a plaster relief: +x to the back of the head, +y up,
# +z out of the wall it grows from (z = 0). The right one is its mirror image.
smax = lambda a, b, k: -smin(-a, -b, k)
EAR_LO, EAR_HI = (-25, -38, -2), (30, 42, 24)


def curve(points, m, closed=False):
    q = np.array(points + points[:1] if closed else points, float)
    s = np.concatenate([[0], np.cumsum(length(np.diff(q[:, :2], axis=0)))])
    return CubicSpline(s, q, bc_type="periodic" if closed else "natural")(np.linspace(0, s[-1], m))


def tube(p, c):
    """Distance to a bent tube; the rows of c are x, y, z, radius."""
    d = np.full(p.shape[:-1], 1e9)
    for a, b in zip(c[:-1], c[1:]):
        ab = b[:3] - a[:3]
        h = np.clip(((p - a[:3]) @ ab) / (ab @ ab), 0, 1)
        d = np.minimum(d, length(p - a[:3] - h[..., None] * ab) - (a[3] + (b[3] - a[3]) * h))
    return d


HELIX = curve([(3, .4, -.8, 1.2), (-3, 2.4, 1.6, 1.7), (-8.8, 6, 5.4, 2.1), (-12.2, 12, 7.4, 2.5), (-12.2, 20, 9, 2.8), (-7.2, 27.8, 11, 3), (2, 31, 13.2, 3.05), (11.2, 28, 15.2, 3.05), (17, 20.5, 16.2, 2.95), (18.2, 10.5, 16.2, 2.75), (16.6, 0, 15, 2.5), (13.2, -10, 12.6, 2.4), (9, -18, 9, 2.4), (4.5, -23.5, 5.6, 2.2)], 80)
ANTI = curve([(2.4, -13.4, 7.6, 2.2), (7.8, -9.2, 10, 2.8), (10.9, -1.5, 11.6, 3.1), (10.8, 7.5, 12, 3.3), (7.8, 15, 11.2, 3.2), (4, 21.5, 8.8, 2.8), (1.4, 26, 5.6, 2.2)], 30)
CRUS = curve([(9.4, 10.6, 11.2, 2.9), (3, 14, 9, 2.6), (-4, 15, 6.6, 2.2), (-10, 15, 4, 1.8)], 14)


def outline_map(step=0.25):
    """How far outside the ear's outline each point of the wall is, looked up from a grid."""
    ring = curve([(-13, 14), (-12.5, 23), (-6, 30.5), (3, 33), (12, 30), (18, 22), (19.5, 11), (18, 0), (14.5, -10), (10, -18), (5.5, -25.5), (-1.5, -29.5), (-8, -27), (-10.5, -20), (-12.5, -12), (-14, -4), (-14, 5)], 90, True)
    x, y = (np.arange(a - 1, b + 1 + step, step) for a, b in zip(EAR_LO[:2], EAR_HI[:2]))
    q = np.stack(np.meshgrid(x, y, indexing="ij"), -1)
    d, in_ = np.full(q.shape[:-1], 1e9), np.zeros(q.shape[:-1], bool)
    for a, b in zip(ring[:-1], ring[1:]):
        ab = b - a
        h = np.clip(((q - a) @ ab) / (ab @ ab), 0, 1)
        d = np.minimum(d, length(q - a - h[..., None] * ab))
        in_ ^= ((a[1] > q[..., 1]) != (b[1] > q[..., 1])) & (q[..., 0] < ab[0] * (q[..., 1] - a[1]) / (ab[1] + 1e-12) + a[0])
    d = np.where(in_, -d, d)
    return lambda p: map_coordinates(d, [(p[..., 0] - x[0]) / step, (p[..., 1] - y[0]) / step], order=1, mode="nearest")


outline = outline_map()


def ear(p):
    x, y, z = np.moveaxis(p, -1, 0)
    back = 4.5 + 0.30 * (x + 14)                     # an ear stands away from the head towards the back
    f = smax(outline(p) + 1.2, (z - back) * 0.95, 5)
    f = smin(f, tube(p, HELIX[12:]), 3.4)
    f = smin(smin(f, tube(p, ANTI), 6), tube(p, CRUS), 5.5)
    f = smin(f, ellipsoid(p - V(-1.5, -22.5, 5), V(8.4, 8.2, 5.2)), 6)              # lobe
    bowl = smin(ellipsoid(p - V(0.5, -3, 11), V(9.4, 10.4, 10.3)), ellipsoid(p - V(1.2, 7.4, 11.5), V(8.2, 4.4, 7.4)), 2)
    f = smax(f, -bowl, 3)
    f = smin(f, tube(p, HELIX[:20]), 3.4)                                            # the root of the rim runs into the bowl
    f = smin(f, ellipsoid(p - V(-12.2, -2.8, 4.2), V(4.6, 5.8, 4.8)), 7)             # tragus
    f = smin(f, ellipsoid(p - V(3.2, -13.8, 7), V(4.6, 3.2, 3.8)), 5)                # antitragus
    f = smax(f, -ellipsoid(p - V(-6.6, -2.4, 5), V(3.2, 3.8, 4.8)), 2)               # the canal, only a dimple: a bud covers it
    return smin(f, z, 7)                                                             # it grows out of the wall


# ---------------------------------------------------------------- meshing

def grad(f, p, e=0.02):
    return np.stack([f(p + e * a) - f(p - e * a) for a in np.eye(3)], -1) / (2 * e)


def from_field(f, lo, hi, step, keep=None):
    axes = [np.arange(a, b + step, step) for a, b in zip(lo, hi)]
    grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1)
    vol = np.concatenate([f(s) for s in np.array_split(grid, 12)])
    v, t, _, _ = marching_cubes(vol, 0, spacing=(step,) * 3)
    v = v + V(*lo)
    for _ in range(4):                               # settle every point exactly onto the surface
        g = grad(f, v)
        v = v - (f(v) / np.maximum((g * g).sum(-1), 0.2))[:, None] * g
    n = unit(grad(f, v))
    # wind every triangle the way its normals point
    face_n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    flip = (face_n * n[t[:, 0]]).sum(-1) < 0
    t[flip] = t[flip][:, ::-1]
    if keep is not None:
        t = t[keep(v)[t].any(1)]
        used, t = np.unique(t, return_inverse=True)
        v, n, t = v[used], n[used], t.reshape(-1, 3)
    return v, n, t


def sampled(f, lo, hi, step=0.7):
    """The field on a grid, quick to look up; open space outside it."""
    axes = [np.arange(a, b + step, step) for a, b in zip(lo, hi)]
    vol = np.stack([f(s) for s in np.stack(np.meshgrid(*axes, indexing="ij"), -1)])
    return lambda p: map_coordinates(vol, ((p - V(*lo)) / step).T, order=1, cval=9)


def shade(p, n, solid, reach=9.0, rays=48, steps=9):
    """How open the sky is above each point, by walking rays through the field."""
    rng = np.random.default_rng(4)
    u, w = (np.arange(rays) + 0.5) / rays, np.arange(rays) * 2.399963
    d = np.stack([np.sqrt(u) * np.cos(w), np.sqrt(u) * np.sin(w), np.sqrt(1 - u)], -1)
    a = np.where(np.abs(n[:, :1]) > 0.9, V(0, 1, 0), V(1, 0, 0))
    tx = unit(np.cross(a, n))
    ty = np.cross(n, tx)
    open_ = np.zeros(len(p))
    for k in d:
        ray = k[0] * tx + k[1] * ty + k[2] * n
        clear = np.ones(len(p))
        for s in np.linspace(0.35, 1, steps) ** 2 * reach:
            clear = np.minimum(clear, np.clip(0.5 + solid(p + n * 0.12 + ray * s) / (0.18 * s + 0.1), 0, 1))
        open_ += clear
    return open_ / rays


def strips(loops, closed):
    """Joins equally long rows of (points, normals) into one surface."""
    v = np.concatenate([a for a, _ in loops])
    n = np.concatenate([b for _, b in loops])
    m, t = len(loops[0][0]), []
    i = np.arange(m if closed else m - 1)
    j = (i + 1) % m
    for r in range(len(loops) - 1):
        a, b = r * m, (r + 1) * m
        t += [np.stack([a + i, b + i, a + j], -1), np.stack([a + j, b + i, b + j], -1)]
    t = np.concatenate(t)
    area = length(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]))
    t = t[area > 1e-7]
    face_n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    flip = (face_n * (n[t].sum(1))).sum(-1) < 0
    t[flip] = t[flip][:, ::-1]
    return v, unit(n), t


FRONT, SIDE = 72, 9


def around(front, side):
    """One loop round the case: front face, right band, back face, left band."""
    fp, fn = front
    sp, sn = side
    back = V(1, 1, -1)
    left = V(-1, 1, 1)
    p = np.concatenate([fp, sp, (fp * back)[::-1], (sp * left)[::-1]])
    n = np.concatenate([fn, sn, (fn * back)[::-1], (sn * left)[::-1]])
    return p, n


def shell_loop(t, top, last=False):
    """A loop of the outer skin. t runs from the crown (or the foot) of the outline to the side."""
    s = 1 if top else -1
    xo, yo = A * np.cos(t) ** (2 / N), s * B * np.sin(t) ** (2 / N)
    k = 0.984
    # crowd the points towards the creases, where the surface turns fastest
    u = np.sin(np.linspace(-1, 1, FRONT) * np.pi / 2)
    x, y = u * xo * k, np.full(FRONT, SEAM if last else max(yo * k, SEAM) if top == "lid" else yo * k)
    z = face(x, y)
    e = 0.01
    fn = np.stack([-(face(x + e, y) - face(x - e, y)) / (2 * e), -(face(x, y + e) - face(x, y - e)) / (2 * e), np.ones(FRONT)], -1)
    w = np.linspace(1, -1, SIDE)
    o = unit(V(np.abs(xo / A) ** (N - 1) / A, s * np.abs(yo / B) ** (N - 1) / B, 0))
    puff = 0.45
    sp = V(xo, yo, 0) + np.outer(puff * (1 - w ** 2), o) + np.outer(w * (ZB - 0.35), V(0, 0, 1))
    sn = o + np.outer(w * puff * 2 / ZB, V(0, 0, 1))
    return around((np.stack([x, y, z], -1), unit(fn)), (sp, unit(sn)))


def rim_loop(y, inset, normal):
    """A loop at one height, a given distance in from the outer edge."""
    X = half_width(SEAM) - inset
    x = np.sin(np.linspace(-1, 1, FRONT) * np.pi / 2) * X
    e = 0.01
    slope = (face(x + e, SEAM) - face(x - e, SEAM)) / (2 * e)
    z = face(x, SEAM) - inset * np.sqrt(1 + slope ** 2)
    out_f = unit(np.stack([-slope, 0 * x, np.ones(FRONT)], -1))
    sp = np.stack([np.full(SIDE, X), np.full(SIDE, y), np.linspace(z[-1], -z[-1], SIDE)], -1)
    out_s = np.tile(V(1, 0, 0), (SIDE, 1))
    if not isinstance(normal, str):
        out_f, out_s = np.tile(normal, (FRONT, 1)), np.tile(normal, (SIDE, 1))
    p, n = around((np.stack([x, np.full(FRONT, y), z], -1), out_f), (sp, out_s))
    return p, (-n if normal == "in" else n) if isinstance(normal, str) else n


UP, DOWN = V(0, 1, 0), V(0, -1, 0)


def case_shell(top):
    t0 = np.arcsin((SEAM / B) ** (N / 2))
    # the outline is written from crown/foot to side; the base goes past the side up to the seam
    if top:
        ts = np.pi / 2 - (np.pi / 2 - t0) * np.linspace(0, 1, 46)
        rows = [shell_loop(t, "lid") for t in ts]
        rim = [rim_loop(SEAM, 0.28, DOWN), rim_loop(SEAM, 1.3, DOWN), rim_loop(SEAM, 1.3, "in"), rim_loop(ROOF + 0.02, 1.3, "in")]
    else:
        low = [shell_loop(t, False) for t in np.pi / 2 * (1 - np.linspace(0, 1, 60) ** 0.9)]
        high = [shell_loop(t, True, t == t0) for t in np.linspace(0, t0, 16)[1:]]
        rows = low + high
        rim = [rim_loop(SEAM, 0.28, UP), rim_loop(SEAM, 1.5, UP), rim_loop(SEAM, 1.5, "out"), rim_loop(DECK - 0.22, 1.5, "out"),
               rim_loop(DECK, 1.72, UP), rim_loop(DECK, 1.9, UP)]
    return strips(rows + rim, True)


def tip_mesh():
    H0, H, R = 7.1, 8.7, 6.95
    a = np.linspace(0, 1, 40)
    h = H * np.sin(a * np.pi / 2 * 0.73)
    outer = np.stack([R * (1 - (h / H) ** 2.25) ** (1 / 2.05), H0 + h], -1)
    r1, h1 = outer[-1]
    lip = [(r1 - 0.42 * np.sin(q) - 0.0, h1 - 0.42 * (1 - np.cos(q)) - 0.02) for q in np.linspace(0.15, np.pi / 2, 7)]
    bore = [(lip[-1][0] - 0.06 * k, lip[-1][1] - 0.62 * k) for k in range(1, 5)]
    edge = [(R - 0.42 + 0.42 * np.cos(q), H0 - 0.42 * np.sin(q)) for q in np.linspace(np.pi, 0.12, 9)]
    inner = np.stack([(R - 0.84) * (1 - (np.linspace(0.9, 0, 18) ** 2.3)) ** 0.5, H0 + (H - 1.8) * np.linspace(0.9, 0, 18)], -1)
    core = [(3.3, H0 - 2.6), (3.3, H0 + 3), (3.3, H0 + (H - 1.8) * 0.8)]
    prof = np.concatenate([np.array(core), inner, np.array(edge), outer[1:], np.array(lip), np.array(bore)])
    d = np.gradient(prof, axis=0)
    pn = unit(np.stack([d[:, 1], -d[:, 0]], -1))
    pn[:3] = V(1, 0)                                 # the hidden core faces out
    a = np.where(abs(TIP[1]) > 0.9, V(1, 0, 0), V(0, 1, 0))
    ex = unit(np.cross(a, TIP))
    ey = np.cross(TIP, ex)
    th = np.linspace(0, 2 * np.pi, 88, endpoint=False)
    ring = np.outer(np.cos(th), ex) + np.outer(np.sin(th), ey)
    loops = [(r * ring + h * TIP, nr * ring + nh * TIP) for (r, h), (nr, nh) in zip(prof, pn)]
    v, n, t = strips(loops, True)
    # the grille: a flat disc at the bottom of the bore, its pattern drawn by the shader
    r, h = bore[-1]
    c = len(v)
    v = np.concatenate([v, [h * TIP], (r + 0.05) * ring + h * TIP])
    n = np.concatenate([n, np.tile(TIP, (len(th) + 1, 1))])
    i = np.arange(len(th))
    disc = np.stack([np.full(len(th), c), c + 1 + i, c + 1 + (i + 1) % len(th)], -1)
    return v, n, np.concatenate([t, disc]), h


def check(name, v, n, t):
    """Fails loudly if a mesh came out broken."""
    assert np.isfinite(v).all() and np.isfinite(n).all(), name
    fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    wrong = ((fn * n[t].sum(1)).sum(-1) < -1e-6).mean()
    assert wrong < 0.01, f"{name}: {wrong:.1%} of the triangles face the wrong way"
    assert len(v) < 65536, f"{name}: {len(v)} points do not fit 16-bit indices"


def main():
    parts = {}
    both = sampled(lambda p: np.minimum(bud(p), tip_solid(p)), (-22, -34, -20), (26, 18, 18))
    v, n, t = from_field(bud, (-13, -25.5, -10), (15, 10, 10), 0.42)
    parts["bud"] = (v, n, t, shade(v, n, both))

    v, n, t, grille = tip_mesh()
    parts["tip"] = (v, n, t, shade(v, n, both, reach=6))

    for name, f, lo, hi in (("tray", tray, (-30.5, -16, -13), (30.5, DECK + 0.6, 13)), ("roof", lid_inside, (-30.5, ROOF - 0.6, -13), (30.5, 23, 13))):
        v, n, t = from_field(f, lo, hi, 0.55, keep=lambda q: inside(q[:, 0], np.full(len(q), SEAM), q[:, 2]) < -1.0)
        parts[name] = (v, n, t, shade(v, n, sampled(f, lo, hi, 0.5), reach=16))

    for name, top in (("base", False), ("lid", True)):
        v, n, t = case_shell(top)
        parts[name] = (v, n, t, np.ones(len(v)))

    if not COMMON:
        v, n, t = from_field(ear, EAR_LO, EAR_HI, 0.7)
        parts["ear"] = (v, n, t, shade(v, n, sampled(ear, EAR_LO, EAR_HI, 1.0), reach=14, rays=32, steps=6))

    # nothing may poke through the case, and the buds may not touch each other
    b, tp = parts["bud"][0], parts["tip"][0]
    seated = np.concatenate([b, tp]) + SEAT
    print("gap between the seated buds %.1f mm, room to the shell %.1f mm" % (-2 * seated[:, 0].max(), -max(inside(*seated.T).max(), 0) or -inside(*seated.T).max()))
    assert seated[:, 0].max() < 0, "the buds overlap in the case"
    assert inside(*seated.T).max() < 0, "a bud pokes through the case"

    if COMMON:
        del parts["tip"]
    head, blob = {"parts": {}, "tip": TIP.tolist(), "grille": grille, "seat": SEAT.tolist(), "seam": SEAM, "hinge": [0, SEAM, -float(face(0, SEAM)) + 1.4],
                  "outline": [A, B, N, ZB, DOME, P]}, b""
    for name, (v, n, t, ao) in parts.items():
        check(name, v, n, t)
        scale = float(np.abs(v).max()) / 32767
        rec = np.zeros(len(v), dtype=[("p", "<i2", 3), ("ao", "<u2"), ("n", "i1", 4)])
        rec["p"] = np.round(v / scale)
        rec["ao"] = np.round(np.clip(ao, 0, 1) * 65535)
        rec["n"][:, :3] = np.round(n * 127)
        head["parts"][name] = {"at": len(blob), "points": len(v), "indices": int(t.size), "scale": scale}
        blob += rec.tobytes() + t.astype("<u2").tobytes()
        blob += b"\0" * (-len(blob) % 4)
        print(f"{name:5} {len(v):6} points {len(t):6} triangles")
    h = json.dumps(head).encode()
    h += b" " * (-len(h) % 4)
    out = pathlib.Path(__file__).resolve().parent.parent / ("common.bin" if COMMON else "buds.bin")
    out.write_bytes(struct.pack("<I", len(h)) + h + blob)
    print(f"{out.name}: {out.stat().st_size / 1024:.0f} KB")


if __name__ == "__main__":
    main()
