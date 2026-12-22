"""Bake painted colour, relief shading, crevice occlusion and highlights into sixteen UV tiles."""
import numpy as np
from PIL import Image
from pathlib import Path
import wave
out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Colossi'
palettes={
'Reef':'387d78 62af92 ffdfa0 24465b 295955 408778 559576 e3ac5b 03182b f39b48 ff634c ff9b68 bd3673 94d649 52ffd3 fffbd9',
'Veil':'396dc8 458add 58dbfa 362671 6147d8 b850db 4764c1 e8bbff 142a77 9e72ee ffa4db e078ff ff6fc9 7bfaff 69e6ff fff1fa',
'Trench':'203452 38547a 648699 0b132c 253263 2a5472 40787a 528990 060b21 963f50 47568f 957ad6 44fff8 379cff fa936f ffecc6'}
n=512
v,u=np.mgrid[0:n,0:n]/(n-1)
v=1-v
rng=np.random.default_rng(921)
def noise(s):
    return np.asarray(Image.fromarray(rng.standard_normal((s,s)).astype('f')).resize((n,n),Image.Resampling.BICUBIC))
grain=sum(noise(2**j)*(.63**j) for j in range(2,9))
for k,(name,pal) in enumerate(palettes.items()):
    atlas=Image.new('RGB',(n*4,n*4))
    for i,code in enumerate(pal.split()):
        rgb=np.array(list(bytes.fromhex(code)))
        h=u+.006*grain
        t=v+.008*grain
        a=2*np.pi*h
        def hill(x,w):return np.exp(-(x/w)**2)
        # Directional wash with irregular broken highlights along raised scute edges.
        value=.83+.25*v+.081*grain
        z=np.zeros_like(u)
        if i<8 and k==0:
            if 4<=i<=6:
                z=.65*hill(t-.22,.035)+.45*hill(t-.74,.046)+.12*np.sin(t*48)
                value+=.19*hill(t-.2,.025)+.16*np.sin(9*a+.5*np.sin(t*15))*v**2-.33*hill(t-1,.14)
            else:
                dx=np.cos(a*12)*np.cos(44*t)
                z=.4*dx+.23*np.sin(24*a+t*10)
                value+=.26*hill(dx-.85,.28)-.24*hill(dx+.9,.25)
        elif i<8 and k==1:
            lace=np.cos(8*a+.34*np.sin(t*19))
            value+=.32*hill(lace-.93,.2)+.14*np.sin(16*a)*t+.25*hill(t-.94,.024)
            z=.5*lace+.3*np.sin(62*t+3*np.sin(3*a))
        elif i<8 and k==2:
            z=np.sin(24*a+4*np.sin(11*t))*.25
            value+=.25*hill(np.sin(a*15+.6*np.cos(25*t))-.93,.1)*hill(np.cos(50*t)-.8,.34)+z*.17
        elif i in (8,9):
            value=.61+.65*v+.11*np.cos(a*24)
        else:
            z=.28*np.sin(9*a+t)
            value+=.16*np.cos(7*a+t*3)+.2*hill(t-.82,.09)
        gy,gx=np.gradient(z)
        value=np.clip(value-.65*gx+gy*.92,.36,1.55)
        col=np.clip(value[...,None]*rgb+np.maximum(0,value[...,None]-1.12)*46,0,255)
        atlas.paste(Image.fromarray(col.astype('uint8')),(n*(i%4),n*(3-i//4)))
    atlas.save(out/(name+'.png'))
    rate=24000
    x=np.arange(rate*9)/rate
    swell=np.sin(np.pi*x/9)**2
    f0=[95,212,48][k]
    angle=2*np.pi*f0*(x+.046*np.sin(1.8*x)+x*x*[.013,-.004,-.008][k])
    y=np.zeros_like(x)
    for j,ratio in enumerate([[1,1.51,2,3.01,4.02],[1,1.5,2.01,2.25,3.03],[1,1.992,2.04,3,4.09,5]][k]):
        y+=np.sin(angle*ratio+.7*np.sin((j+1)*x))*(.77+.23*np.sin(2*x+j))**3/(1+j*.65)
    if k==1:
        y*= (.5+.5*np.sin(2.8*x))**3
        for j,f in enumerate([424,636,848,1060,1272,1696]):
            y+=.47*np.sin(x*f*6.283)*np.exp(-((x-2.8-j*.44)/.55)**2)
    if k==2:y+=.5*np.sin(angle*2.5+2*np.sin(x*5))*np.sin(x*11)**2
    y*=swell
    with wave.open(str(out/(name+'.wav')),'wb') as file:
        file.setparams((1,2,rate,len(x),'NONE',''))
        file.writeframes((y/np.max(np.abs(y))*21500).astype('<i2').tobytes())
