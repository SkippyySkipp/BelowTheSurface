"""One original nonverbal contact against a pressure visor. No samples or voices.
Trigger twice, with dead space between hits. Keep the family signal exclusive to Story.
"""
import math
from pathlib import Path
import random
import struct
import wave

def tap(path):
    sample_rate = 48000
    noise = random.Random(71)
    texture = 0.0
    samples = []
    for i in range(19200):
        t = i / sample_rate
        texture += (noise.uniform(-1, 1) - texture) * .36
        impact = texture * math.exp(-239 * t)
        for f, decay, level in ((106, 34, .46), (316, 42, .27), (727, 54, .166),
                                (1193, 87, .063), (2427, 156, .043)):
            impact += level * math.sin(math.tau * f * t * (1 + .015 * math.exp(-38 * t))) * math.exp(-t * decay)
        samples.append(impact * (1 - math.exp(-4270 * t)))
    gain = 23000 / max(map(abs, samples))
    with wave.open(str(path), 'wb') as stream:
        stream.setparams((1, 2, sample_rate, len(samples), 'NONE', 'not compressed'))
        stream.writeframes(b''.join(struct.pack('<h', round(v * gain)) for v in samples))

if __name__ == '__main__':
    tap(Path(__file__).resolve().parents[2] / 'Assets/BelowTheSurface/Resources/DiveSounds/RimTap.wav')
