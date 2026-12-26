"""Paint the rescue case trim sheet and its luminous inlays. Requires Pillow and NumPy."""
from pathlib import Path
from PIL import Image
import numpy as np

out = Path(__file__).resolve().parents[2] / 'Assets/BelowTheSurface/Models/FieldGear'
n = 256
v,u = np.mgrid[0:n,0:n] / (n-1)
x,y = (u-.5)*2, (v-.5)*2
tau = np.pi*2
sin,cos = np.sin,np.cos


def wash(a,b):
    noise = Image.fromarray(rng.normal(size=(b,a)).astype('f'))
    return np.asarray(noise.resize((n,n), Image.Resampling.BICUBIC))


def rgb(hexcode):
    return np.frombuffer(bytes.fromhex(hexcode),dtype=np.uint8)


def bake(folder, prefix, enamel, glow0, glow1):
    global rng
    rng = np.random.default_rng(7529)
    # Four rows of enamel, marine fittings, textiles and luminous ceramics.
    colors = [*enamel,'30262a',
              '162937','296268','bd682a','efa94c',
              '643424','19938d','f3e1cb','e3c084',
              'fff5dc','33dbd6','bcd8d5','173e49']
    light = {12:'dec8a2',13:'1bf8ef',1:glow1,0:glow0,10:'372d1e'}
    atlas = np.zeros((4*n,4*n,3),dtype=np.uint8)
    glow = np.zeros_like(atlas)
    for i,col in enumerate(colors):
        edge = np.maximum(abs(x),abs(y))
        grain = wash(90,90)
        dust = wash(213,215)
        mottle = wash(12,13)
        shade = 1+.055*wash(4,5)+.024*mottle+.016*grain+.014*dust
        chip = wash(29,38)+.43*wash(120,110)+.32*grain
        pigment = rgb(col)*shade[...,None]
        if i in (0,1,2,4,5,15):
            # Painted directional highlights, chipped edges and exposed copper undercoat.
            band = (1-v)*.19+.045*wash(3,22)
            lighting = band-.12-.26*edge**9
            pigment += lighting[...,None]*rgb('ffd9b1')
            w = np.where((edge>.76)&(chip>1.35),1,0)
            pigment = np.where(w[...,None],pigment*.45+rgb('a47241'),pigment)
            pigment += ((wash(5,98)>2.2)&(mottle>.6))[...,None]*[53,44,34]
        elif i in (6,7,11,14):
            # Broken burnished bands and small parallel tool marks.
            sheen = .20*sin(8*v+.7)+.085*sin(31*v)+.09*wash(3,10)+.045*wash(5,129)
            sheen += ((wash(12,127)+.21*dust)>1.83)*.28
            pigment += sheen[...,None]*rgb('ffffc8')
            pigment *= (1-.31*(abs(2*u-1)**12))[...,None]
        elif i==8:
            pigment += (.07*wash(8,75)+.1*wash(51,42))[...,None]*[129,78,49]
            pigment += ((abs(abs(y)-.77)<.026)&(cos(tau*14*u)>.04))[...,None]*[139,112,71]
        elif i==9:
            pigment *= (1+.14*cos(tau*(u*13+3*v))-.1*(sin(tau*(u*13+3*v))>.85))[...,None]
        elif i==10:
            # Cotton herringbone and two narrow selvedges follow the actual roll UVs.
            weave = sin(tau*(u*65+v*4))*cos(tau*(v*52))
            pigment *= (1+.095*weave+.03*dust-.22*abs(y)**8)[...,None]
            pigment = np.where(((abs(y)>.68)&(abs(y)<.81))[...,None],pigment*[.81,.19,.12],pigment)
        else:
            pigment *= (1-.14*(x*x+y*y)+.045*mottle)[...,None]
        row, column = divmod(i,4)
        tile = np.s_[row*n:(row+1)*n,column*n:(column+1)*n]
        atlas[tile] = np.clip(pigment,0,255)
        if i in light:
            glow[tile] = np.clip(rgb(light[i])*shade[...,None],0,255)
    for data,name in ((atlas,'Case'),(glow,'Glow')):
        Image.fromarray(data).save(folder / (prefix+name+'.png'))



def tiers():
    folder = out.parents[1] / 'Resources/Abyss'
    bake(folder,'Kit1',('1874ae','299cde','11437b'),'041f42','0c396a')
    bake(folder,'Kit2',('139b7c','2cc89b','09564f'),'023427','07503a')
    bake(folder,'Kit3',('8e60c1','b07ae5','582988'),'250f42','411c69')


if __name__ == '__main__':
    bake(out,'Rescue',('d33926','f04c2e','8b2218'),'3a0b04','53130b')
    tiers()
