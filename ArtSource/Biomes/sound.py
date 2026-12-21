"""Seamless 16-second ambient loops with tide, popping shrimp, creaking fronds and harmonic calls."""
import numpy as np, wave
from pathlib import Path
out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Seafloor'
rng=np.random.default_rng(751)
rate=24000
t=np.arange(16*rate)/rate
tau=np.pi*2
f=np.fft.rfftfreq(len(t),1/rate)
for i,band in enumerate(['Reef','Canopy','Dusk']):
    w=np.fft.rfft(rng.normal(size=len(t)))
    w*=np.exp(-((f-[480,185,96][i])/[465,104,55][i])**2)*np.minimum(1,f/65)
    bed=np.fft.irfft(w)
    bed=bed/bed.std()*(.075+.021*np.sin(t*tau/8))
    for j in range([108,14,10][i]):
        a=(t-rng.uniform(0,16))%16
        hz=rng.choice([[1370,2850,3960],[95,125,180],[146.812,220,329.628,440]][i])
        duration=[.032,1.7,3.6][i]
        phase=tau*(hz*a+[14,4,2][i]*np.sin(a*[35,6,1.8][i]))
        bed+=.18*np.sin(phase)*np.sin(np.pi*np.minimum(1,a/duration))**2
    with wave.open(str(out/(band+'.wav')),'wb') as w:
        w.setparams((1,2,rate,0,'NONE','NONE'))
        w.writeframes((32760*bed.clip(-1,1)).astype('<i2').tobytes())
