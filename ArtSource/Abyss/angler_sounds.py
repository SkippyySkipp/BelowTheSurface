"""Generate the four original mono angler cues with NumPy and SciPy."""
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

OUT = Path(__file__).resolve().parents[2] / 'Assets/BelowTheSurface/Resources/DiveSounds'
RATE = 44100


def render(name, length, seed):
    rng = np.random.default_rng(seed)
    t = np.arange(int(length * RATE)) / RATE

    def cloud(low, high):
        filt = butter(3, [low, high], btype='bandpass', fs=RATE, output='sos')
        noise = sosfilt(filt, rng.normal(size=len(t)))
        return noise / np.std(noise)

    def voice(freq):
        return np.sin(np.cumsum(freq + t*0) * (2*np.pi/RATE))

    def tail(at, decay, attack=.009):
        x = np.maximum(0, t-at)
        return (1-np.exp(-x/attack))*np.exp(-x/decay)

    water = cloud(62, 230)
    rattle = cloud(650, 3100)
    if name == 'Call':
        # A double ping above a pitch-bent, beating subharmonic.
        f = 93-15*t+2*np.sin(10*t)
        sound = (.59*voice(f)+.27*voice(f*1.48)+.16*water)*tail(0,1.4,.31)
        for time, pitch in [(0, 764), (.39, 571), (1.59, 382)]:
            sound += .13*voice(pitch+4*np.cos(13*t))*tail(time,.49)
    elif name == 'Jaw':
        sound = (.46*voice(68+49*t)+.23*water)*tail(.08,.78,.21)
        for i in range(12):
            sound += (.28*rattle+.41*voice(221+17*i))*tail(.07+i**1.32*.045,.044,.003)
    elif name == 'Rush':
        pitch = 202-104*t+12*np.sin(t*58)
        sound = (voice(pitch)*.32+.17*voice(pitch*2.08)+.19*water)*tail(0,.59,.12)
        sound += (.46*water+.11*rattle+.49*voice(75))*tail(.47,.38,.18)
    else:
        sound = (.62*water+.32*rattle)*tail(0,.061,.0018)
        sound += (.47*water+.94*voice(47+118*np.exp(-24*t)))*tail(.012,.34)
        sound += (.47*rattle+.47*voice(320))*tail(.083,.043,.002)
        sound += .17*voice(681+5*np.sin(24*t))*tail(.07,.49,.034)

    for seconds, gain in [(.082,.19), (.207,.14), (.329,.08)]:
        n = int(seconds*RATE)
        sound[n:] += sound[:-n]*gain
    sound = np.tanh(sound)*np.clip((length-t)/.18,0,1)
    wavfile.write(OUT/f'Angler{name}.wav', RATE, (sound*25700).astype('<i2'))


if __name__ == '__main__':
    for i, (cue, duration) in enumerate([('Call',3.6),('Jaw',1.56),('Rush',1.54),('Bite',1.32)]):
        render(cue, duration, 711+i)
