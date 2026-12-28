"""Original non-musical Kestrel Foley. Run with Python, NumPy and SciPy."""
from pathlib import Path
import numpy as np
from scipy import signal
from scipy.io.wavfile import write

out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/DiveSounds'
rng=np.random.default_rng(2413)
rate=32000

def noise(t,lo,hi):
    filt=signal.butter(3,[lo,hi],btype='bandpass',fs=rate,output='sos')
    raw=rng.normal(size=len(t))
    data=signal.sosfilt(filt,np.r_[raw[-rate//2:],raw])[rate//2:]
    return data/np.std(data)

def save(name,x,peak):
    x=np.tanh(.48*x)
    x*=peak/np.max(np.abs(x))
    assert np.all(np.isfinite(x)) and abs(np.mean(x))<.002
    write(out/(name+'.wav'),rate,np.round(x*32767).astype('<i2'))
    print(name, 'peak',round(float(np.max(np.abs(x))),3),'rms',round(float(np.std(x)),3))

# Circular noise and integer cycles produce a continuous bed without a hard seam.
t=np.arange(rate*17)/rate
gust=.48+.21*np.sin(t*np.pi*4/17)+.13*np.sin(t*np.pi*10/17+.4)+.06*np.sin(t*np.pi*26/17)
lift=np.exp(-((t-7.4)/1.6)**2)+.62*np.exp(-((t-13.7)/.97)**2)
airy=noise(t,125,610)*.24+noise(t,500,1650)*.12+noise(t,85,172)*.28
cable=noise(t,553,584)*.09+noise(t,816,864)*.045
save('KestrelWind',airy*(.38+gust)+(.08+lift)*cable+.042*noise(t,1800,4750)*gust,.57)

# A wire takes up slack, binds twice on a corroded fairlead, then slips.
# Excite the frame with friction and impacts. Never sequence pitches.
t=np.arange(int(rate*2.72))/rate
drag=np.zeros_like(t)
for start,w,gain in [(.31,.11,.4),(.74,.173,.67),(1.19,.093,.79),(1.46,.084,.52)]:
    drag+=np.exp(-((t-start)/w)**2)*gain
slip=np.maximum(0,noise(t,14,66)+.41)
x=noise(t,145,520)*drag*.185+noise(t,590,1870)*drag*.08*slip
x+=noise(t,298,317)*drag*.46+noise(t,558,570)*drag*.18
for at,force in [(.11,.48),(.55,.16),(1.57,.79),(1.673,.31),(1.917,.13)]:
    dt=t-at
    hit=np.where(dt>=0,np.exp(-np.abs(dt)*104),0)
    x+=force*hit*noise(t,131,4050)
    for f,loss,w in [(111,7,.77),(217,6,.38),(371,8,.21),(723,11,.19),(1202,17,.14)]:
        x+=force*w*np.sin(dt*f*2*np.pi)*np.exp(-loss*np.abs(dt))*(dt>=0)
save('KestrelWire',x*np.clip(t*40,0,1)*np.clip((2.72-t)*8,0,1),.62)
