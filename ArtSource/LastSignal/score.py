from scipy.io.wavfile import write
import numpy as np
rate=32000
loop=np.zeros(24*rate)
t=np.arange(rate*6)/rate
for i,chord in enumerate([(50,57,64,66),(47,54,59,62),(43,50,57,59),(45,52,59,61)]):
 for j,key in enumerate(chord+(69,66,64,62)):
  f=440*2**((key-69)/12)
  p=t*f*np.pi*2
  tone=(np.sin(p)+.21*np.sin(2.002*p)+.14*np.sin(.998*p))*(1-np.exp(-t*(7 if j<4 else 30)))*np.exp(-t*(.64 if j<4 else 1.3))
  tone*=np.minimum(1,(6-t)*2)
  loop[(int((i*6+j*.55)*rate)+np.arange(len(t)))%len(loop)]+=tone
write('Assets/BelowTheSurface/Resources/LastSignal/Return.wav',rate,np.int16(loop*7200))
