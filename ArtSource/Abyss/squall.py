"""Original transient, shoal voice and weather cues."""
from pathlib import Path
import numpy as np, wave
root=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources'
rng=np.random.default_rng(47)
fs=32000
for name,duration in [('SurfThunder',4.2),('VeilSong',4.1),('VeilCry',1.9),('FalseVoice',1.5),('ReelSteel',.68),('Edge',.32),('Patch',.6)]:
 t=np.arange(int(fs*duration))/fs
 def osc(hz):return np.sin(np.cumsum(hz+t*0)*(np.pi*2/fs))
 def wind(w):
    n=rng.normal(size=len(t))
    return np.convolve(n,np.ones(w)/np.sqrt(w),'same')
 if name=='SurfThunder':
    s=(wind(110)*(.62+.36*osc(2.1))*np.exp(-.64*t)+wind(7)*np.exp(-18*t)+.4*wind(60)*np.exp(-6*abs(t-.43))+.25*osc(35+50*np.exp(-3*t))*np.exp(-.75*t))
 elif name=='VeilSong':
    f=342+6*osc(5.2)+26*osc(.35)+48*np.tanh((t-1.84)*5)
    s=(osc(f)+.58*osc(f*1.496)+.3*osc(f*2.008)+.14*osc(f*.492)+.053*wind(21))*(.55+.4*osc(.62))
 elif name in ('VeilCry','FalseVoice'):
    f=105+396*np.exp(-1.8*t)+204*np.sin(5*t)**2+24*osc(33)
    if name=='FalseVoice':f*=.56+.14*np.sign(osc(9))
    s=np.tanh((osc(f)+.71*osc(f*1.43)+.36*osc(f*2.37)+.22*wind(15)+.5*osc(f*.25))*1.4)*np.exp(-1.2*t)
 elif name=='Patch':
    s=wind(11)*.3*np.exp(-7*t)+.45*osc(495+165*(t>.2))*np.sin(np.pi*t/duration)**2
 else:
    s=(wind(9)*.7+.42*osc(330+760*t/duration)+.21*osc(724+900*t))*np.sin(np.pi*t/duration)**3
 dry=s.copy()
 for m in range(1,7):
    lag=int(fs*.093*m)
    if lag<len(s):s[lag:]+=dry[:-lag]*.53**m
 s*=np.clip(t/(.53 if name=='VeilSong' else .013),0,1)*np.clip((duration-t)/min(.55,duration*.26),0,1)
 with wave.open(str(root/'DiveSounds'/(name+'.wav')),'wb') as file:
    file.setparams((1,2,fs,len(t),'NONE',''))
    file.writeframes(np.int16(29200*s/np.max(abs(s))).tobytes())
# Field portraits are rendered by ArtSource/portraits.py.
