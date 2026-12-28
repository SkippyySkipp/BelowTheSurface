"""Bake tileable shipwright inlays. Run from any directory with Python, numpy and OpenCV.
R and G are pigment masks. B and A store the signed horizontal and vertical relief normal.
The shader combines each engraved plate with ten curated paint and alloy sets.
"""
import math as m
import uuid
from pathlib import Path
import cv2 as cv
import numpy as np

root=Path(__file__).resolve().parents[2]
fleet=root/'Assets/BelowTheSurface/Resources/Fleet'
dest=fleet/'Inlay'
dest.mkdir(exist_ok=True)
base=(fleet/'MinnowView.png.meta').read_text()
def guid(s):
    return uuid.uuid5(uuid.NAMESPACE_URL,"belowthesurface/fleet/inlay/"+s).hex
def meta(p):
    path=Path(str(p)+'.meta')
    if path.exists(): return
    if p==dest:
        path.write_text(f"fileFormatVersion: 2\nguid: {guid('dir')}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n")
        return
    data=base.replace(base.splitlines()[1],'guid: '+guid(p.name))
    for old,new in [('sRGBTexture: 1','sRGBTexture: 0'),('alphaIsTransparency: 1','alphaIsTransparency: 0'),
                    ('filterMode: 1','filterMode: 2'),('aniso: 4','aniso: 8')]:
        data=data.replace(old,new)
    for axis in 'UVW':data=data.replace('wrap'+axis+': 1','wrap'+axis+': 0')
    path.write_text('\n'.join(x.rstrip() for x in data.splitlines())+'\n')
meta(dest)

# Work in twice the destination resolution. Coordinates wrap over a 2:1 sheet.
W,H=2048,1024
v,u=np.mgrid[0:H,0:W].astype(np.float32)
v=(v+.5)/H
u=(u+.5)/W
pi=m.pi
def s(a):return np.sin(2*pi*a)
def c(a):return np.cos(2*pi*a)
def ring(a):return np.abs((a+.5)%1-.5)
def f(a):return np.clip(a,0,1)
def band(d,w):return f((w-np.abs(d))*600+.5)
def lattice(x,y,n,k):return np.hypot(ring(x*n)*2/n,ring(y*k)/k)
def art(i):
    x,y=u,v
    wave=s(2*x+.13*s(3*x))
    if i==0:return band(y-.5,.14),band(abs(y-.5)-.18,.009)
    if i==1:return band(y-.52,.06)+band(y-.29,.03),band(y-.68,.014)
    if i==2:return band(ring(y-2*x),.17),band(ring(y-2*x-.24),.016)
    if i==3:return band(y-.47-.09*wave,.21),band(y-.68-.09*wave,.016)
    if i==4:return band(ring(y+2*ring(x*2)),.14),band(ring(y+2*ring(x*2)+.19),.009)
    if i==5:return f(.5+20*s(6*x)*s(3*y)),band(ring(3*y),.025)
    if i==6:return band(ring(4*x+2*y),.08),band(ring(4*x-2*y),.032)
    if i==7:return band(ring(3*y+.28*wave),.22),band(ring(3*y+.28*wave-.33),.031)
    if i==8:return band(y-.5,.29),band(y-.5,.025)+band(lattice(x,y-.5,18,1)-.029,.008)
    if i==9:return band(ring(3*x+2*y),.21),band(ring(3*x+2*y-.3),.02)+band(ring(3*x+2*y-.4),.01)
    if i==10: # interlocked rope
        a,b=y-.5-.23*s(4*x),y-.5+.23*s(4*x)
        d=np.where(np.where(c(4*x)>0,abs(a)<.085,abs(b)>.085),a,b)
        return band(d,.06),band(abs(d)-.06,.008)+band(ring(x*60+d*8),.04)*band(d,.053)
    if i==11:
        d=lattice(x,y,5,3)
        return band(d,.144),band(d-.121,.008)+band(d-.097,.003)
    if i==12: # overlapping scallops
        d=np.hypot(ring(5*x+.5*np.floor(y*4))*.4,(y*4%1)*.24)
        return f(d*4),band(ring(17*d),.062)
    if i==13:
        d=3*y+.55*s(x*3+.17*s(y))+.22*c(6*x-3*y)
        return f(.35+.48*c(d)),band(ring(d+.4),.027)+band(ring(d+.31),.009)
    if i==14:
        d=5*x+.48*s(y)+.2*s(3*y)
        return band(ring(d),.23),band(ring(d-.28),.033)+band(ring(d+.29),.01)
    if i==15:
        d=abs(ring(4*x)*2-ring(2*y)*2)
        return f(.92-d*2),band(d-.3,.025)+band(d-.44,.012)
    if i==16:
        d=ring(x*6)+ring(y*3)
        return band(d,.42),band(d-.46,.021)+band(d-.2,.025)
    if i==17: # sounding chart
        d=(2*s(x+.35*c(y))+s(y-.15*s(x))+s(3*x-y*.0+.32*c(2*y))+.32*c(6*x+2*y))
        return f(.54+.20*d),band(ring(d*2),.036)+band(ring(d*.5),.016)
    if i==18:
        d=4*y+.6*c(3*x+.21*s(y))+.25*c(6*x-2*y)
        return f(.5+.45*s(d-.17)),band(ring(d),.022)+band(ring(3*d),.032)*f(s(d))
    if i==19:
        d=s(4*x)+c(2*y)+.18*s(8*x+4*y)
        return f(.4+d),band(abs(d)-.28,.04)+band(abs(d)-.52,.017)
    if i==20:
        d=np.arctan2(s(4*x),c(2*y))
        r=np.hypot(s(4*x),c(2*y))
        return f(.44+.36*np.cos(8*d+4*r)),band(r-.76,.018)+band(r-.9,.012)+band(np.sin(4*d+2*r),.064)
    if i==21:
        d=5*x+.55*s(2*y)+.1*c(3*y-4*x)
        return f(.41+.4*c(d)*s(y)),band(ring(d),.022)+band(ring(d*2+.17*s(y*12)),.022)
    if i==22:
        d=2*y+.31*s(3*x)+.23*c(4*x+2*y)
        return f(.44+.45*s(d)),band(ring(d),.04)+band(ring(d*5),.041)*f(s(d))
    if i==23:
        a=2*x+.22*c(y)+.07*s(4*y+2*x)
        b=y+.12*s(a)+.03*c(6*x+3*y)
        d=s(2*a)+c(2*b)+.23*s(3*(a+b))
        return f(.5+.4*d),band(ring(d*3),.04)+band(ring(d),.026)
    d=3*y+.48*c(2*x+.16*s(y))+.13*s(6*x-y)
    return f(.44+.45*c(d)),band(ring(d*2),.035)+band(ring(d*7),.04)*f(s(d))

# Enamel and gilt heraldry. Each plate has a unique badge, edging and repeat.
def strike(A,B,n,k):
    ink=np.dstack((f(A),f(B))).astype(np.float32)
    dark=(0.,0.)
    metal=(0.,1.)
    color=(1.,0.)
    cx,cy=round(.235*W),H//2
    rad=int((.108 if n<10 else .164 if n<22 else .204)*H)
    def point(x,y):return round(cx+x*rad),round(cy+y*rad)
    def disc(x,y,r,col=metal,t=-1):
        cv.circle(ink,point(x,y),round(rad*r),col,t)
    def shape(ps,col=metal):cv.fillPoly(ink,[np.int32([point(*p) for p in ps])],col)
    def line(ps,w,col=metal):cv.polylines(ink,[np.int32([point(*p) for p in ps])],False,col,max(1,int(rad*w)))
    def polar(i,l,r):return (r*m.sin(i*m.tau/l),-r*m.cos(i*m.tau/l))
    for j in [-1,1]:
        def stroke(y,w,col=metal):cv.line(ink,(0,cy+j*int(y*H)),(W,cy+j*int(y*H)),col,w)
        stroke(.456,96,dark)
        stroke(.411,8)
        stroke(.42,2)
        for r in range(k+1):stroke(.435+.014*r,3,color if r%2==0 else metal)
        for h in range((8+4*k)):
            x=round((h+.5)*W/(8+4*k))
            cv.circle(ink,(x,cy+j*int(.454*H)),6,metal,-1)
    if n>16:
        for side in (-1,1):
            for j in range(8):
                a=.3+j*.111
                line([(side*t,sign*(1.28-.26*j/8)*m.exp(-.42*(t-.2))+.055*m.sin(t*4+a*2))
                     for sign in [side] for t in np.linspace(.1,2.05-j*.115,60)],.014)
    disc(0,0,1.057,dark)
    disc(0,0,.984,metal,4)
    disc(0,0,.874,color,3)
    for j in range(48):
        line([polar(j,48,.91),polar(j,48,.964 if j%3==0 else .928)],.013)
    if k==0: # wind rose
        for j in range(8):
            p=polar(j,8,.83 if j%2==0 else .53)
            l,r=polar(j-.5,8,.28),polar(j+.5,8,.28)
            shape([l,p,(0,0)])
            shape([r,p,(0,0)],color)
        disc(0,0,.12,dark);disc(0,0,.068)
    if k==1: # diving ray
        shape([(0,-.38),(.25,-.29),(.48,-.37),(.79,-.19),(.41,-.07),(.09,.32),(.02,.21),(0,.77),(-.05,.27),(-.21,.21),(-.48,-.1),(-.78,-.19),(-.42,-.38),(-.21,-.29)])
        for side in (-1,1):
            for j in range(3):line([(side*(.14+.098*j),-.2),(side*(.08+.056*j),-.02)],.028,dark)
    if k==2: # lighthouse with fresnel lens
        shape([(-.27,.47),(-.13,-.24),(.13,-.24),(.27,.47)])
        shape([(-.22,-.46),(0,-.67),(.22,-.46)])
        for side in (-1,1):
            shape([(side*.23,-.35),(side*.72,-.51),(side*.78,-.19)],color)
        disc(0,-.34,.084)
        line([(-.13,-.08),(.19,.082)],.132,dark)
        for j in range(2):line([(t,.5+j*.073+.03*m.sin(16*t)) for t in np.linspace(-.49,.49,45)],.027)
    if k==3: # spiral nautilus
        for j in range(22):
            a=j*.289
            def coil(b,d):
                r=.744*m.exp(-.17*b)*d
                return .055+r*m.cos(b),-.058+r*m.sin(b)
            shape([coil(a+t,.98) for t in (0,.125,.25)]+[coil(a+.27,.374),coil(a+.1,.393)],metal if j%3 else color)
        disc(.09,-.01,.127)
    return ink

def bake(n,k,a,b):
    img=strike(a,b,n,k)
    img=cv.resize(img,(W//2,H//2),interpolation=cv.INTER_AREA)
    height=img[:,:,0]*.20+img[:,:,1]*.72
    h=cv.GaussianBlur(np.pad(height,5,mode='wrap'),(9,9),1.45)[5:-5,5:-5]
    dx=(np.roll(h,1,1)-np.roll(h,-1,1))*.67
    dy=(np.roll(h,-1,0)-np.roll(h,1,0))*.67
    z=1/np.sqrt(1+dx*dx+dy*dy)
    p=dest/f'Plate{4*n+k:02}.png'
    out=np.uint8(np.rint(255*np.dstack((dx*z*.5+.5,img[:,:,1],img[:,:,0],dy*z*.5+.5))))
    assert cv.imwrite(str(p),out,[cv.IMWRITE_PNG_COMPRESSION,6])
    meta(p)
if __name__=='__main__':
    cv.setNumThreads(2)
    for n in range(25):
        a,b=art(n)
        for k in range(4):bake(n,k,a,b)
    print('100 engraved inlays, 1024 x 512, packed masks and XY relief')
