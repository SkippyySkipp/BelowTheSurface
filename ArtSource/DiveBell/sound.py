"""Generate short mono marine hardware sounds. Run with Python 3."""
import math,random,wave,struct
from pathlib import Path
from math import sin,pi,exp
dst=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/DiveSounds'
rate=24000
def render(name,seconds,voice):
    rng=random.Random(824)
    lo=mid=0
    with wave.open(str(dst/(name+'.wav')),'wb') as f:
        f.setparams((1,2,rate,0,'NONE',''))
        out=bytearray()
        for i in range(int(seconds*rate)):
            t=i/rate
            noise=rng.uniform(-1,1)
            mid+=.47*(noise-mid)
            lo+=.085*(mid-lo)
            y=voice(t,lo,mid-lo)
            fade=min(1,t*120,(seconds-t)*42)
            out.extend(struct.pack('<h',int(math.tanh(y)*fade*29100)))
        f.writeframes(out)
def zipper(t,lo,hi):
    teeth=(t*66-1.4*sin(t*6))%1
    return (.54*hi+.57*lo+.16*sin(2*pi*790*t))*exp(-5*teeth)+.28*lo+.08*hi
def valve(t,lo,hi):
    return (.7*lo+.18*hi+.083*sin(2*pi*(234-64*t)*t))*exp(-2.4*t)+.17*sin(2*pi*670*t)*exp(-29*t)
def clutch(t,lo,hi):
    return .17*sin(2*pi*92*t)+.068*sin(2*pi*187*t)+(.42*lo+.18*hi)*exp(-7*((14*t)%1))
render('SealZip',1.55,zipper)
render('PressureVent',1.67,valve)
render('LiftRatchet',1,clutch)
