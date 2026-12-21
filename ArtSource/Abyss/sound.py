"""Seamless mono beds with periodic noise, inharmonic resonators and distant calls."""
from pathlib import Path
import math, random, wave, array
out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Abyss'
rate=22050
duration=24
for k,name in enumerate(['Galleon','Prism','Caldera','Temple','Maw']):
    rng=random.Random(131+k)
    noise=[rng.uniform(-1,1) for i in range(65536)]
    base=[55,110,39,73,43][k]
    data=array.array('h')
    for i in range(rate*duration):
        t=i/rate
        a=t*math.tau/duration
        def hiss(n):
            x=i*n/(rate*duration)
            j=int(x)
            return noise[j%65536]*(1-x+j)+noise[(j+1)%65536]*(x-j)
        s=math.sin
        foam=.07*hiss(2048)+.026*hiss(65536)
        sample=.12*s(base*24*a+2*s(3*a))+.09*s((base*36+2)*a+3*s(5*a))+foam
        if k==2:sample+=.33*hiss(4096)*(.7+.3*s(7*a))+.22*hiss(65536)**9
        elif k==4:sample+=.27*s(1393*a+68*s(a)+s(29*a))*((1+s(2*a))*.5)**14+.12*s(1299*a)*s(a)
        else:
            for j,m in enumerate([2,3,4,6,9]):
                pulse=((1+s((2+j%3)*a+j*4.3))*.5)**(9+k)
                sample+=pulse*.113*s(a*(24*base*m+j)+s(a*(j+4))*([28,1,0,4][k]))
        data.append(int(25500*sample))
    with wave.open(str(out/(name+'.wav')),'wb') as f:
        f.setparams((1,2,rate,0,'NONE','NONE'))
        f.writeframes(data.tobytes())
