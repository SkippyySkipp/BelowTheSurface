"""Render the Meridian receiver key, a felted stop and lighter spring return."""
from math import exp, sin, tau
from pathlib import Path
from random import Random
from struct import pack
import wave


def render():
    rate = 48000
    noise = Random(1977)
    samples = [0.0] * 2592
    for delay, gain, pitch in [(0, 1, 1), (.016, .30, 1.36)]:
        last = 0
        start = round(rate * delay)
        for i in range(start, len(samples)):
            t = (i - start) / rate
            last += .27 * (noise.uniform(-1, 1) - last)
            impact = last * exp(-420 * t)
            for hz, level, damping in [(488, .34, 165), (1041, .26, 264), (2478, .17, 390)]:
                impact += level * sin(tau * hz * t * pitch) * exp(-damping * t)
            samples[i] += gain * impact * min(1, t * 2400, (len(samples)-1-i)/100)
    peak = max(map(abs, samples))
    with wave.open(str(Path("Assets/BelowTheSurface/Resources/LastSignal/Frequency/KeyTap.wav")), "wb") as out:
        out.setparams((1, 2, rate, 0, "NONE", ""))
        out.writeframes(b"".join(pack("<h", round(sample * 25200 / peak)) for sample in samples))


if __name__ == "__main__":
    render()
