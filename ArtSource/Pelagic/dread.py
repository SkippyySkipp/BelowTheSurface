"""Render five short, positional creature calls. Run with Python and NumPy."""
from pathlib import Path
import wave
import numpy as np

out = Path(__file__).resolve().parents[2] / "Assets/BelowTheSurface/Resources/DiveSounds"
rate = 44100
rng = np.random.default_rng(8172)

for k, (root, sweep, decay, clicks) in enumerate([
    (74, 265, .35, 3), (121, 460, .48, 1), (57, 125, .73, 6),
    (146, 320, .28, 8), (88, 530, .61, 2)
]):
    t = np.arange(round((1.85 + decay)*rate))/rate
    tau = 2*np.pi
    def env(x, release, attack=.008):
        x = np.maximum(x, 0)
        return (1 - np.exp(-x/attack))*np.exp(-x/release)

    def voice(hz):
        return np.sin(np.cumsum(hz)*tau/rate)

    def murmur(size):
        n = len(t)//size + 2
        return np.interp(t*rate/size, np.arange(n), rng.standard_normal(n))

    # A descending chest note, an unstable second voice and a short wet inhale.
    hz = root + sweep*np.exp(-t/(.048+.022*k)) + 6*np.sin(tau*t*(13-k))
    hz *= 1+.07*murmur(480)
    body = .57*voice(hz)+.32*voice(1.021*hz)+.4*voice(.493*hz)
    rasp = np.tanh(2.4*voice(hz*2.16))*(.4+.16*murmur(90))
    audio = env(t, decay,.017)*(body+rasp+.22*murmur(64))
    audio += .27*env(t-.12, .36, .09)*voice(1.41*hz+72*np.sin(t*5))
    for j in range(clicks):
        x = t - j*.068 - .036*rng.random()
        audio += env(x,.023,.002)*(.7*murmur(20)+.24*voice(4*hz))
    for delay, gain in [(.071,.28),(.126,.17),(.192,.13),(.283,.085)]:
        d = int(delay*rate)
        audio[d:] += gain*audio[:-d]
    audio *= np.clip((t[-1]-t)*5,0,1)
    audio = np.tanh(audio*1.18)
    with wave.open(str(out/f"Dread{k}.wav"), "wb") as f:
        f.setparams((1,2,rate,0,"NONE","not compressed"))
        f.writeframes((audio*23900).astype("<i2").tobytes())
