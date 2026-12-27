"""Generate the short muffled rip and bubbles for the underwater knife action."""
import math, random, struct, wave
from pathlib import Path
rng=random.Random(851)
path=Path(__file__).resolve().parents[2]/"Assets/BelowTheSurface/Resources/DiveSounds/Sever.wav"
with wave.open(str(path),"wb") as clip:
    clip.setparams((1,2,44100,0,"NONE",""))
    low=0
    for j in range(22050):
        t=j/44100
        low=.79*low+.21*rng.uniform(-1,1)
        v=sum(math.exp(-abs(t-a)*130)*low for a in [.028,.053,.097,.112,.136,.15])
        for a,hz in ((.075,305),(.16,440),(.244,574),(.32,410)):
            u=t-a
            if u>0:v+=.17*math.sin(2*math.pi*hz*(u+.95*u*u))*math.exp(-34*u)*min(1,250*u)
        clip.writeframesraw(struct.pack("<h",int(30000*max(-1,min(1,v)))))
