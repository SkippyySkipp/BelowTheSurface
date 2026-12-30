"""Blender sources for the fixed islands. Publish via publish_soundings.py, IDs 52–59.

The horizontal axes use fractions of the beach radii and Y uses the local
summit height. The final transform cancels the Divide authoring scale so
all islands can retain their chart, rotation and shared beach coordinates.
"""

import random
from math import cos, sin, tau

import numpy as np
from mathutils.bvhtree import BVHTree
from soundings_tools import V, mesh


# Long west faces, wind-sheltered eastern recesses. Heights in units of local relief.
# One long folded shoulder, then a series of shorter scallops and a lower tail.
folds = {
    0: [
        (-0.93, 0),
        (-0.68, 0.21),
        (-0.54, 0.38),
        (-0.38, 0.53),
        (-0.27, 0.47),
        (-0.17, 0.61),
        (-0.06, 0.62),
        (0.005, 0.48),
        (0.09, 0.51),
        (0.23, 0.8),
        (0.29, 0.83),
        (0.37, 0.97),
        (0.45, 0.995),
        (0.52, 0.936),
        (0.56, 0.74),
        (0.64, 0.63),
        (0.73, 0.45),
        (0.80, 0.22),
        (0.91, 0),
    ],
    1: [
        (-0.94, 0),
        (-0.72, 0.28),
        (-0.66, 0.42),
        (-0.56, 0.52),
        (-0.47, 0.48),
        (-0.29, 0.79),
        (-0.22, 0.69),
        (-0.17, 0.45),
        (-0.03, 0.39),
        (0.08, 0.55),
        (0.15, 0.85),
        (0.24, 1.04),
        (0.35, 1.0),
        (0.46, 0.86),
        (0.49, 0.51),
        (0.57, 0.42),
        (0.76, 0.21),
        (0.92, 0),
    ],
    3: [
        (-0.92, 0),
        (-0.72, 0.27),
        (-0.57, 0.34),
        (-0.5, 0.58),
        (-0.4, 0.63),
        (-0.32, 0.51),
        (-0.18, 0.41),
        (-0.10, 0.46),
        (-0.04, 0.74),
        (0.12, 0.96),
        (0.23, 1.02),
        (0.36, 0.94),
        (0.48, 0.61),
        (0.57, 0.28),
        (0.69, 0.20),
        (0.94, 0),
    ],
    4: [
        (-0.94, 0),
        (-0.73, 0.14),
        (-0.63, 0.38),
        (-0.57, 0.45),
        (-0.4, 0.49),
        (-0.33, 0.65),
        (-0.2, 0.68),
        (-0.07, 0.58),
        (0.05, 0.79),
        (0.15, 0.9),
        (0.22, 0.83),
        (0.29, 0.91),
        (0.37, 0.86),
        (0.46, 0.57),
        (0.53, 0.53),
        (0.63, 0.23),
        (0.91, 0),
    ],
    5: [
        (-0.92, 0),
        (-0.68, 0.3),
        (-0.55, 0.67),
        (-0.43, 0.8),
        (-0.32, 0.75),
        (-0.19, 0.81),
        (-0.07, 0.71),
        (-0.01, 0.51),
        (0.15, 0.32),
        (0.23, 0.35),
        (0.39, 0.59),
        (0.47, 0.60),
        (0.63, 0.33),
        (0.74, 0.22),
        (0.91, 0),
    ],
}
# Heavier escarpments with a cove on the lee side. The outlines are intentionally unequal.
crags = {
    1: [
        (-0.91, 0),
        (-0.68, 0.34),
        (-0.58, 0.43),
        (-0.54, 0.76),
        (-0.43, 0.95),
        (-0.35, 0.88),
        (-0.28, 0.58),
        (-0.23, 0.61),
        (-0.17, 0.84),
        (-0.13, 0.85),
        (-0.03, 0.32),
        (0.05, 0.26),
        (0.13, 0.48),
        (0.23, 1.16),
        (0.34, 1.26),
        (0.41, 0.94),
        (0.49, 0.57),
        (0.55, 0.41),
        (0.78, 0.23),
        (0.92, 0),
    ],
    2: [
        (-0.91, 0),
        (-0.73, 0.25),
        (-0.61, 0.38),
        (-0.54, 0.31),
        (-0.4, 0.54),
        (-0.28, 1.13),
        (-0.18, 1.19),
        (-0.13, 1.04),
        (-0.09, 0.73),
        (0.07, 0.92),
        (0.13, 0.81),
        (0.16, 0.52),
        (0.31, 0.35),
        (0.43, 0.39),
        (0.58, 0.62),
        (0.64, 0.32),
        (0.89, 0),
    ],
    3: [
        (-0.93, 0),
        (-0.71, 0.18),
        (-0.57, 0.26),
        (-0.46, 0.67),
        (-0.41, 0.76),
        (-0.33, 0.62),
        (-0.29, 0.3),
        (-0.17, 0.23),
        (-0.07, 0.36),
        (0.01, 0.72),
        (0.115, 0.79),
        (0.22, 0.77),
        (0.27, 1.07),
        (0.40, 1.14),
        (0.45, 1.03),
        (0.56, 0.48),
        (0.65, 0.35),
        (0.79, 0.2),
        (0.93, 0),
    ],
}


def sat(a):
    return np.clip(a, 0, 1)


def s(a, b, val):
    u = sat((val - a) / (b - a))
    return u * u * (3 - 2 * u)


def spline(knots, x, hard):
    a, b = np.array(knots).T
    k = np.searchsorted(a, x).clip(1, len(a) - 1)
    t = sat((x - a[k - 1]) / (a[k] - a[k - 1]))
    t = t * (0.44 if hard else 0.23) + s(0, 1, t) * (0.56 if hard else 0.77)
    return b[k - 1] * (1 - t) + b[k] * t


def sculpt(i, hard):
    seed = 713 + 193 * i + 61 * hard
    rng = np.random.default_rng(seed)
    lat = rng.uniform(-1, 1, (256, 256))

    def field(x, z, offset=0):
        x = x + offset * 7.179
        z = z + offset * 11.63
        u, v = np.floor(x).astype("i"), np.floor(z).astype("i")
        a, b = s(0, 1, x - u), s(0, 1, z - v)
        return ((1 - a) * lat[v % 256, u % 256] + a * lat[v % 256, (u + 1) % 256]) * (1 - b) + (
            (1 - a) * lat[(v + 1) % 256, u % 256] + a * lat[(v + 1) % 256, (u + 1) % 256]
        ) * b

    X = 201
    Z = 121
    x, z = np.meshgrid(np.linspace(-0.936, 0.936, X), np.linspace(-0.918, 0.918, Z))
    # Rock structure runs obliquely through the island and continues into the low bluffs.
    phase = i * 1.39 + 0.58
    p = field(x * 3.2, z * 2.7, 1)
    tilt = 0.062 * np.sin(6 * x + phase) + 0.051 * np.cos(11 * x + phase * 0.6)
    u = (
        x
        + (0.14 * np.cos(phase) + 0.09 * np.sin(4 * x - 2.11)) * z
        + 0.032 * p
        + 0.011 * field(19 * x, 9 * z, 7)
    )
    w = z + 0.014 * field(17 * x, 14 * z, 2) + 0.047 * field(4 * x, 4 * z, 4)
    r = np.hypot(x, z)
    centre = 0.078 + 0.067 * np.cos(i * 1.54) + tilt + 0.079 * field(x * 4, 0 * x, i)
    if i == 0:
        centre -= 0.094 * s(-0.14, 0.47, u)
    across = w - centre
    # Erosion channels follow the fall line, widening into fans below the escarpment.
    flow = (
        u
        + 0.12 * across * np.sin(7 * u + phase)
        + 0.028 * field(5 * u, across * 4, 9)
        + 0.012 * field(14 * u, across * 7, 6)
    )
    rib = (
        0.63 * field(10 * flow, 2 * across, 9)
        + 0.24 * field(26 * flow, across * 4, 3)
        + 0.13 * field(43 * flow, across * 6, 5)
    )
    gully = (1 - np.abs(field(flow * 9.2, 2.2 * across, 21))) ** 4
    gully2 = (1 - np.abs(field(flow * 28, 4.2 * across, 11))) ** 3
    width = (0.51 + 0.12 * np.cos(8 * u + phase) + 0.14 * rib - 0.064 * gully) * np.sqrt(
        sat(1.09 - 1.24 * u * u)
    )
    radial = np.abs(across) / np.maximum(0.02, width * np.where(across < 0, 1.07, 0.9))
    long = spline((crags if hard else folds)[i], u, hard)
    relief = (1 - s(0.00, 1.1, radial)) ** (0.66 if hard else 0.94)
    relief = relief * (0.93 if hard else 0.75) + sat(1 - radial) ** 1.2 * (0.07 if hard else 0.25)
    h = long * relief

    # Layer a fore-ridge and a back spur. Their saddles carry down past the crown.
    def merge(a, b, k=0.038):
        return np.maximum(a, b) + sat(1 - np.abs(a - b) / k) ** 2 * k * 0.25

    for k in range(9):
        side = 1 if k % 2 else -1
        cx = (k - 4) * 0.132 + rng.uniform(-0.11, 0.11)
        cz = side * rng.uniform(0.17, 0.44)
        dx = rng.uniform(0.158, 0.325)
        dz = rng.uniform(0.21, 0.4)
        t = ((u - cx) + rng.uniform(-0.65, 0.65) * (w - cz)) / dx
        dist = np.hypot(t, (w - cz) / dz)
        summit = rng.uniform(0.18, 0.54) * (1 - 0.64 * abs(cx))
        if k == 2 or k == 5:
            summit += 0.129
        spur = summit * (1 - s(0, 1, dist)) ** 0.85
        h = merge(h, spur)
    foot = s(0.88, 0.12, r)
    h = h + 0.056 * foot + 0.057 * p * foot
    h -= s(0.12, 0.65, h) * (0.089 * gully + 0.047 * gully2) * (0.44 + 0.56 * s(0, 0.27, np.abs(across)))
    # Outcrop ledges, exposed seams and the broken rim of each ridge.
    h += s(0.0, 0.32, h) * (
        0.064 * rib
        + 0.037 * field(24 * x, 12 * z, 11)
        + 0.019 * field(51 * x, 33 * z, 8)
        + 0.011 * field(87 * x, 57 * z, 10)
    )
    beds = 8.4 * h + 2.58 * u + 1.7 * w + 0.19 * field(x * 6, z * 5, 11)
    h -= (0.013 if hard else 0.008) * np.sin(beds * tau) * s(0, 0.28, h)
    h = merge(h, 0.14 * s(0.86, 0.22, r) + 0.053 * field(6 * x, 5 * z, 15) * s(0.84, 0.46, r), 0.04)
    h = h * s(0.866, 0.64 if i == 0 else 0.59, r + 0.035 * p) - 0.021
    h += s(0.08, 0.34, h) * 0.009 * field(89 * x, 93 * z, 18)
    if i == 0:
        # The inlet at the west end of Mariana cuts into this low spur.
        # Bury the last few metres beneath the beach without moving the crest.
        inlet = s(-0.54, -0.74, x) * s(0, 0.11, z) * s(0.4, 0.28, z)
        h -= (h + 0.021) * inlet * s(0.71, 0.78, r)
    # Push caprock over joints as the slope changes.
    dx = (0.02 * field(6 * x, 9 * z, 18) - 0.019 + 0.006 * field(32 * x, 36 * z, 12)) * s(0.03, 0.74, h)
    dz = (0.021 * field(5 * x, 7 * z, 21) + 0.007 * field(29 * x, 21 * z, 16)) * s(0.03, 0.74, h)
    coords = np.stack(((x + dx) * 213 / 0.33, h * 161, (z + dz) * 400 / 0.47), axis=-1).reshape(-1, 3)
    faces = []
    for iz in range(Z - 1):
        for ix in range(X - 1):
            a = iz * X + ix
            if max(h[iz, ix], h[iz, ix + 1], h[iz + 1, ix], h[iz + 1, ix + 1]) < -0.019:
                continue
            faces.append((a, a + X, a + X + 1, a + 1))
    pigment = np.clip(
        np.stack((0.31 + 0.115 * h, 0.37 + 0.12 * h, 0.34 + 0.21 * h), axis=-1) * (1 + 0.16 * p[:, :, None]),
        0,
        1,
    )
    # Drop the unused square corners outside the buried rim from the editable source.
    used, remap = np.unique(np.asarray(faces).ravel(), return_inverse=True)
    coords = coords[used]
    faces = remap.reshape(-1, 4).tolist()
    obj = mesh(
        "Storm-cut elevation",
        coords.tolist(),
        faces,
        pigment.reshape(-1, 3)[used].tolist(),
        1,
        detail=h.ravel()[used].tolist(),
    )
    obj["horizon"] = 0
    return coords, faces


def wood(i, coords, faces):
    rng = random.Random(213 * i + 1025)
    bvh = BVHTree.FromPolygons(coords.tolist(), faces, all_triangles=False)
    verts = []
    poly = []
    tone = []
    heat = []
    for j in range(46):
        angle = rng.uniform(0, tau)
        d = rng.uniform(0.29, 0.73)
        x0, z0 = d * cos(angle), d * sin(angle)
        for k in range(rng.randint(5, 16)):
            x = x0 + rng.gauss(0, 0.052)
            z = z0 + rng.gauss(0, 0.073)
            p, n, _, _ = bvh.ray_cast(V(x * 213 / 0.33, 260, z * 400 / 0.47), V(0, -1, 0))
            if p is None or p.y < 5.2 or p.y > 59 or n.y < 0.826:
                continue
            stalk = rng.uniform(4.6, 11.5) * min(1, 1.34 - p.y / 65)
            rr = rng.uniform(0.163, 0.234) * stalk
            pitch = rng.uniform(-0.16, 0.11) * stalk
            origin = len(verts)
            spin = rng.uniform(0, 6.28)
            for j1, (y, radius) in enumerate(
                (
                    (-0.254, 0.19),
                    (0.157, 1),
                    (0.33, 0.49),
                    (0.41, 0.79),
                    (0.535, 0.41),
                    (0.607, 0.627),
                    (0.76, 0.27),
                )
            ):
                for t in range(5):
                    a = spin + t * tau / 5 + j1 * 0.28
                    f = rr * radius * rng.uniform(0.76, 1.22)
                    verts.append(
                        p
                        + V(
                            pitch * y + cos(a) * f * 1.84,
                            stalk * (y + rng.uniform(-0.048, 0.035)),
                            sin(a) * f * 4.18,
                        )
                    )
                    tone.append("24524b")
                    heat.append(y)
                for t in range(5):
                    a = origin + 5 * j1 + t
                    b = origin + 5 * j1 + (t + 1) % 5
                    if j1 > 0:
                        poly.append((a - 5, a, b, b - 5))
                    if j1 == 6:
                        poly.append((a, origin + 35, b))
            verts.append(p + V(pitch, stalk, 0))
            tone.append("458269")
            heat.append(1.0)
    if poly:
        ob = mesh("Contoured tree line", verts, poly, tone, 2, detail=heat)
        ob["horizon"] = -3


def build(name):
    profile = int(name[-1])
    ice = name.startswith("Crown")
    verts, faces = sculpt(profile, ice)
    # The exposed eastern crest and the two high ice fields are bare.
    # Northwind's sheltered shelf still has a line of frosted conifers.
    if profile not in (1, 2):
        wood(profile, verts, faces)
