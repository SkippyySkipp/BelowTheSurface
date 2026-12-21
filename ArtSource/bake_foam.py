"""Bake a seamless linear data texture for wave caps and spray. NumPy, SciPy, Pillow."""
from pathlib import Path
import numpy as np
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree
from PIL import Image

size = 512
rng = np.random.default_rng(5551)
grid = np.indices((size, size), dtype=np.float32) / size


def turbulence(scale):
    field = np.zeros((size, size))
    for octave, amplitude in enumerate([1, .58, .33, .19, .11, .07]):
        n = scale * 2**octave
        noise = rng.standard_normal((n, n))
        field += amplitude * map_coordinates(noise, grid*n, order=3, mode="grid-wrap")
    return field / field.std()


def cells(n, uv):
    # The gap between the two closest air pockets forms the thin wet film.
    sites = (np.indices((n, n)).reshape(2, -1).T + rng.random((n*n, 2))) / n
    distances = cKDTree(sites, boxsize=1).query(uv.transpose(1, 2, 0) % 1, k=2)[0] * n
    return np.exp(-5.4 * (distances[..., 1] - distances[..., 0]))


warp = grid + np.array([turbulence(5), turbulence(5)]) * .021
lace = cells(17, warp) * .66 + cells(43, warp) * .34
spray = turbulence(7)
pockets = cells(91, grid) * .25 + rng.random((size, size)) * .3
channels = [lace, .18 + pockets + .16*turbulence(29), .5 + .205*spray]
pixels = np.rint(np.clip(np.stack(channels, -1), 0, 1) * 255).astype(np.uint8)
out = Path(__file__).resolve().parents[1] / "Assets/BelowTheSurface/Resources/BreakerFoam.png"
Image.fromarray(pixels).save(out)
