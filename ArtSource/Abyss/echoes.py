"""Deterministic, nonverbal sound design for abyss encounters. Python + NumPy."""
from pathlib import Path
import wave
import numpy as np

root = Path(__file__).resolve().parents[2]/"Assets/BelowTheSurface/Resources/DiveSounds"
rate = 32000
rng = np.random.default_rng(9151)


def seconds(n):
    return np.arange(int(rate*n))/rate


def export(name, x):
    edge = np.minimum(np.arange(x.size), np.arange(x.size)[::-1])
    x *= np.minimum(1, edge/(rate*.012))
    x /= max(.01, np.max(np.abs(x)))
    with wave.open(str(root/(name+".wav")), "wb") as f:
        f.setparams((1, 2, rate, 0, 'NONE', 'NONE'))
        f.writeframes(np.rint(23500*x).astype('<i2').tobytes())


def band(t, center, width):
    freq = np.fft.rfftfreq(t.size, 1/rate)
    spectrum = np.fft.rfft(rng.normal(size=t.size))
    x = np.fft.irfft(spectrum*np.exp(-.5*((freq-center)/width)**2), n=t.size)
    return x/np.std(x)


def tone(t, hz):
    return np.sin(np.cumsum(np.broadcast_to(hz,t.shape))*(2*np.pi/rate))


def echo(x, delay, damping):
    y = x.copy()
    for i in range(1, 5):
        n = int(i*delay*rate)
        y[n:] += damping**i*x[:-n]
    return y


for name, fundamental, tail in [('KeelKnock', 83, .31), ('VisorKnock', 234, .17)]:
    x = np.zeros_like(seconds(3.1))
    for start, gain in [(.07, .81), (.52, .68), (1.29, 1)]:
        t = seconds(1.56)
        ring = sum(a*tone(t, fundamental*f*(1+.06*np.exp(-50*t)))*np.exp(-t*d/tail)
                   for f, a, d in [(1,1,1),(1.67,.47,1.42),(2.81,.23,.9),(6.4,.21,3)])
        hit = ring + .82*band(t, 690, 410)*np.exp(-79*t)
        k = int(start*rate)
        x[k:k+len(t)] += hit*gain
    export(name, echo(x,.074,.21))

t = seconds(4.8)
lung = .63*np.exp(-((t-.94)/.54)**2)+np.exp(-((t-2.94)/.89)**2)
x = lung*(.35*band(t,330,140)+.14*band(t,1070,230)+.09*band(t,2100,680))
export('OtherBreath', echo(x+.17*lung*tone(t,84+12*lung), .086, .39))
t = seconds(4.1)
gate = np.clip(1.3*np.sin(7*t)+.52*np.sin(19*t)+.22*band(t,12,5),0,1)
x = gate*(tone(t,461+46*np.sin(8*t)+19*np.sin(31*t))+.42*tone(t,696+8*np.sin(17*t)))
export('DeadChannel', (.17*band(t,1820,540)+.18*band(t,700,150)*gate+.37*x)*np.sin(t*np.pi/4.1)**.56)
t = seconds(1.16)
export('Undertone', (tone(t,61+45*np.exp(-11*t))+.48*tone(t,129-26*t)+.16*band(t,204,52))
       *(1-np.exp(-26*t))*np.exp(-3*t))
t = seconds(7)
wail = 79+13*np.cos(.77*t)+1.24*np.sin(5.2*t)
x = tone(t,wail)+.34*tone(t,wail*1.52)+.29*tone(t,2*wail+1.5)+.13*band(t,117,68)
export('ShelfSong',echo(x*np.sin(np.pi*t/7)**2,.28,.53))

