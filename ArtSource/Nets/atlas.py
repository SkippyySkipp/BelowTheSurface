"""Bake the landing nets' trim sheet and selective glow. Run with Python, Pillow and NumPy."""
from pathlib import Path
import numpy as np
from PIL import Image

out = Path(__file__).resolve().parents[2] / 'Assets/BelowTheSurface/Models/FieldGear'
rng = np.random.default_rng(123)
size = 256
v, u = np.mgrid[0:size, 0:size] / (size - 1)
sin, cos, tau = np.sin, np.cos, 2*np.pi


def wash(nx, ny):
    patch = Image.fromarray(rng.normal(0, 1, (ny, nx)).astype('f'))
    return np.array(patch.resize((size, size), Image.Resampling.BICUBIC))


# U runs along the grain of the timber, V wraps around a cross section.
colors = ['b6642f','623328','e7a548','8c4825',
          '163046','138d89','ebce89','73402c',
          '45dbbf','267ca0','7751c7','f6d98a',
          '2afcff','ca67ff','25213f','b3d7db']
glows = {8:'146755', 9:'0a3d63', 10:'642cba', 12:'21ebff', 13:'de5aff'}
paints = np.zeros((4*size, 4*size, 3), dtype='uint8')
lights = np.zeros_like(paints)


def rgb(code):
    return np.frombuffer(bytes.fromhex(code), dtype=np.uint8)


for i, col in enumerate(colors):
    grain = wash(12, 54)
    noise = wash(210, 210)
    waves = v + .024*wash(4, 3) + .006*wash(7, 12)
    value = 1 + .07*wash(6, 6) + .04*grain + .022*noise
    value -= .10 * (1 + cos(tau*u))**2 / 4
    if i in (0, 1):
        rings = sin(tau*(waves*17 + .08*grain))
        value += .13*rings - .20*(rings < -.88) + .1*wash(3, 85)
        value += .19*(wash(6, 95) > 1.46)
    elif i in (6, 8, 9, 10):
        braid = sin(tau*(u*17 + v*3))
        value += .13*braid - .19*(braid < -.77) + .06*wash(8, 125)
    elif i in (12, 13):
        value += .25*cos(tau*(v+.2*u)) + .18*wash(5, 3)
    elif i in (5, 7):
        value += .10*sin(tau*waves*6) + .07*wash(36, 38)
        value += .22*((abs(u-.23)<.013) & (cos(tau*v*10) > -.5))
    else:
        # Burnished facets, broken highlights along rolled edges and fine wear.
        value += .08*sin(tau*v*3) + .13*wash(3, 15)
        edge = np.minimum(u, 1-u)
        value += .43*np.exp(-((edge-.084)*63)**2) - .21*np.exp(-((edge-.118)*82)**2)
        value += .32*(wash(7, 144) > 1.75)
    chips = (wash(40, 39)+.43*noise > 1.94)
    pigment = value[..., None]*rgb(col) + chips[..., None]*[31, 24, 18]
    row, x = divmod(i, 4)
    tile = np.s_[row*size:(row+1)*size, x*size:(x+1)*size]
    paints[tile] = np.clip(pigment, 0, 255)
    if i in glows:
        lights[tile] = np.clip(rgb(glows[i])*value[..., None], 0, 255)
Image.fromarray(paints).save(out / 'NetInlay.png')
Image.fromarray(lights).save(out / 'NetGlow.png')

