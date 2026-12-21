"""Bake the mono crest impact for DiveAudio with Python and NumPy."""
from pathlib import Path
import wave
import numpy as np

rate = 44100
rng = np.random.default_rng(10473)
t = np.arange(round(rate * 2.45)) / rate
freq = np.fft.rfftfreq(len(t), 1 / rate)


def band(low, high):
    noise = np.fft.rfft(rng.standard_normal(len(t)))
    shape = (1 - np.exp(-(freq / low)**4)) * np.exp(-(freq / high)**2)
    sound = np.fft.irfft(noise * shape, len(t))
    return sound / sound.std()


def swell(delay, onset, release):
    age = np.maximum(0, t - delay)
    return (1 - np.exp(-age / onset)) * np.exp(-age / release)


# The wind strips the lip before the low impact. Successive pockets of
# trapped air break up the wash as it settles.
air = band(950, 7400) * swell(.03, .15, .57)
wash = band(135, 1700) * swell(.22, .065, .59)
wash *= np.maximum(0, 1 + .18 * band(4, 16))
impact = band(41, 174) * (swell(.31, .038, .3) + .4 * swell(.49, .06, .42))
mix = .25 * air + .57 * wash + .83 * impact
for _ in range(85):
    start = rng.uniform(.32, 1.31)
    mix += rng.uniform(.02, .09) * band(620, 4100) * swell(start, .002, rng.uniform(.01, .06))
mix *= np.clip((t[-1] - t) / .25, 0, 1)
samples = (np.tanh(mix * .59) * 26500).astype("<i2")
out = Path(__file__).resolve().parents[1] / "Assets/BelowTheSurface/Resources/DiveSounds/Breaker.wav"
with wave.open(str(out), "wb") as clip:
    clip.setparams((1, 2, rate, len(samples), "NONE", "not compressed"))
    clip.writeframes(samples.tobytes())
