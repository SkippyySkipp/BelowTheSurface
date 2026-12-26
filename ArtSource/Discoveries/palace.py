"""Pearl fortress. Run patina.py --palace before authoring in Blender."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
sys.argv.append('--palace')
from nacre import *
random.seed(2631)

def bloom(p,d,h=1):
    # A flattened elkhorn fan, growing away from its host surface.
    u=Z.cross(d)
    q=p+d*h*.16
    color=random.choice([0,8])
    tube([p-d*.12,q,q+Z*h*.38],[h*.12,h*.093,h*.056],color,7)
    for k in range(-2,3):
        spread=u*k*.25
        a=q+Z*h*.18
        b=q+(Z*(.44-.048*abs(k))+spread+d*.12)*h
        c=b+(Z*R(.23,.47)+spread*.26+d*R(-.08,.14))*h
        tube([a,b,c,c+h*Z*.04],[.071*h,.056*h,.029*h,.012*h],color,6)
        for i in (-1,1):
            f=b.lerp(c,R(0,.6))
            g=f+(i*u*R(.07,.145)+Z*.1)*h
            tube([f,g,g+(Z*R(.06,.17)+u*.017*i)*h],[.038*h,.031*h,.014*h],color,5)

def kelp(p,d,h,hang=False):
    for k in range(5):
        angle=R(-1.2,1.2)
        f=d*cos(angle)+Z.cross(d)*sin(angle)
        u=Z.cross(f)
        z=Z*(-1 if hang else 1)
        size=R(.56,1.12)*h
        rings=[]
        for i in range(10):
            t=i/9
            w=(.01+.112*sin(t*pi)**.66*(1+.24*sin(i*1.9)))*min(1.42,h)
            a=angle+t*2.6
            v=u*cos(a)+f*sin(a)
            b=f*cos(a)-u*sin(a)
            q=p+z*(size*t-.07)+f*(t*R(.95,1.05)*.45+.13*sin(6*t)*t)+u*(.17*t*sin(6*t+k))
            rings.append([q-w*v,q+w*b*.35,q+w*v,q+w*b*.08])
        sweep(rings,1 if k%3 else 3,False,True)

def shelves(p,d,h):
    for j in range(5):
        q=p+Z*j*h*.18+Z.cross(d)*R(-.29,.29)*h
        r=R(.26,.56)*h
        tube([q+Z*z*r+d*r*.52 for z in (-.15,-.035,.07,.1)],
            [(r*a,r*a*.83) for a in (.55,1,.98,.66)],8 if j%2 else 0,12,False,.096)

def lintel(d,r,outer):
    # Local X runs along each wall. Central opening is 3.8 m wide.
    u=Z.cross(d)
    def at(x,y,z):return d*(r+y)+u*x+Z*z
    def stone(x,y,z,w,l,h,c,solid=True):
        beam(at(x-w/2,y,z),at(x+w/2,y,z),l,h,c,solid)
    for s in [-1,1]:
        stone(2.94*s,0,2.22,2.13,.68,5.62,4)
        for k in range(7):
            t=R(-.03,.035)
            stone(2.95*s,0,.32+.68*k,2.04,.76+t,.66,6 if k in (1,5) else 4,False)
        q=at(s*2,0,0)
        tube([q+Z*z for z in (-.42,.52,.8,3.03,3.26,3.43)],[.5,.49,.34,.31,.43,.53],5,12,True)
        for z in [.54,3.16]:post(q+Z*z,.455,.106,7,False,12)
        path=[at(s*x,0,z) for x,z in [(2,3.26),(1.72,3.75),(1,4.13),(.45,4.28),(0,4.66)]]
        tube(path,[.39,.31,.26,.24,.25],6,10,True)
        for sign in [-1,1]:
            tube([a+d*sign*.268 for a in path],.066,7,7)
            post(at(2.83*s,.43*sign,1.75),.205,.28,10,False)
            orb(at(2.83*s,.43*sign,2.3),(.129,.129,.45),14,7)
        if outer:
            for k in range(3):
                stone(s*(1.4+k*.95),0,5.63,.65,.72,R(.65,1.22),5)
            if random.random()<.82:shelves(at(s*3,.31,R(.45,2)),d,1)
            kelp(at(2.84*s,.44,5.46),d,R(1.25,3),True)
            bloom(at(s*1.76,.34,5.46),d,1.04)
        else:
            shelves(at(s*2.92,.33,.47),d,.74)
    stone(0,0,4.97,8.31,.76,.88,4)
    stone(0,0,5.32,8.6,.97,.26,6,False)
    stone(0,0,5.16,8.56,.94,.09,7,False)
    shell(at(0,.47,4.65),1.06,14)
    orb(at(0,.68,4.69),.19,14,8)
    if outer:
        for k in range(3):
            stone(0,.47+k*.46,.005-k*.075,4.9,.57,.5,5)
            stone(0,.7+k*.46,.266-k*.075,4.87,.064,.04,7,False)

def wing(d,j):
    # Four flooded galleries, each with its own relief and garden.
    u=Z.cross(d)
    lintel(d,3.62,False)
    lintel(d,8.66,True)
    def bar(x,r,z,w,l,h,c,solid=True):
        beam(d*r+u*(x-w/2)+Z*z,d*r+u*(x+w/2)+Z*z,l,h,c,solid)
    if j%2==0:
        for s in (-1,1):
            bar(s*2.92,6.13,-.27,2.02,5.26,.85,4)
            bar(0,6.13+s*2.26,-.27,3.82,.74,.85,4)
            bar(s*1.99,6.13,.18,.11,4.11,.077,14,False)
    else:bar(0,6.13,-.27,7.86,5.26,.85,4)
    bar(0,6.13,5.03,7.96,5.07,.47,4)
    for i in range(5):
        bar(0,4.12+i,5.29,7.96,.96,.18,6 if i==2 else 4,False)
    for s in (-1,1):
        bar(s*3.68,6.12,2.39,.72,5.32,5.66,4)
        bar(s*3.69,6.12,5.32,1,4.14,.33,6,False)
        for k in range(4):
            bar(s*3.21,4.52+k*1.06,2.52,.28,1,4.46,6 if k in (1,2) else 5,False)
            bar(s*3.04,4.52+k*1.06,2.5,.13,.084,4.51,7,False)
        for z in (.45,3.97):bar(s*3.05,6.12,z,.56,5.24,.29,6,True)
        for k in range(3 if j%2 else 0):
            if j%2:bar(s*(.89+k*.23),6.12,.17,.049,5.1,.044,7 if k!=1 else 13,False)
            else:
                for edge in (-1,1):
                    bar(s*(.89+k*.23),6.12+edge*2.3,.17,.049,.49,.044,7 if k!=1 else 13,False)
        p=d*6.13+u*s*2.86
        hoop(p+Z*2.32,d*1.22,Z*1.22,.088,7,24)
        hoop(p+Z*2.32,d*1.08,Z*1.08,.038,13,24)
        for k in range(6+j):
            a=tau*k/(6+j)
            q=d*cos(a)+Z*sin(a)
            tube([p+Z*2.32+q*t-u*s*v for t,v in [(.11,.13),(.64,.21),(.96,0)]],[.047,.146,.014],10,7)
        orb(p+Z*2.32-u*s*.22,.225,15 if j%2 else 14,9)
        kelp(p+d*1.59+Z*.29,-s*u,1.7)
        bloom(p-d*1.41+Z*.35,-s*u,1.41)
        q=p+Z*5.38
        kelp(q,d,R(.79,1.97))
        if s==1:bloom(q-d*1.2,d,1.67)
    for k in range(4):
        q=d*6.14+u*R(-2.92,2.92)+Z*5.32+d*R(-1.56,1.64)
        rock(q,R(.23,.62),R(.14,.42),4,False)
        if k%2:kelp(q,d,R(.61,1.28))

def palace():
    for i,d in enumerate([-Y,X,Y,-X]):wing(d,i)
    for i,(x,y,h) in enumerate([(-6.34,-6.34,7.29),(6.34,-6.34,6.71),(-6.34,6.34,10.1),(6.34,6.34,9.48)]):
        turret(x,y,h,2.21,True)
        base=V((x,y,0))
        for j in range(13):
            a=j*tau/13
            d=X*cos(a)+Y*sin(a)
            if d.dot(base)<-1:continue
            rock(base+d*2.28,R(.55,1.13),R(.56,1.6),4 if j%2 else 6,False)
            q=base+d*2.65+Z*.32
            kelp(q,d,R(1.52,3.95))
            if j%2:bloom(q,d,R(1.12,2.22))
            if j%3!=0:shelves(base+d*1.67+Z*R(1.59,h-2.4),d,R(.93,1.45))
            if j%3!=2:
                kelp(base+d*2.52+Z*(h+.14),d,R(1.51,3.94),True)
                if j%2:bloom(base+d*2.24+Z*(h+.18),d,1.27)
    # Treasury shell mosaic, sunken stair and broken reef inside the vault.
    box((0,0,-.29),(7.67,7.67,.76),4)
    post((0,0,.086),3.32,.028,6,False,40)
    for i in range(4):hoop(Z*.138,X*(1.2+i*.22),Y*(1.2+i*.22),.028,13 if i==1 else 7,32)
    for x in (-1,1):
        for y in (-1,1):
            q=V((x*3.13,y*3.13,.05))
            post(q,.48,5.13,5,True,14)
            for z in (.21,3.77,4.32,4.71):post(q+Z*z,.56,.198,7,False,14)
            d=-q.normalized()
            rock(q+d*.65,.81,.89,4,False)
            kelp(q+d*.99,d,2.48)
            bloom(q+d*.87+Z*.43,d,1.84)
            for j in range(4):
                t=q+d*.94+X*(j*.2-.3)
                l=R(.53,1.6)
                tube([t+Z*4.64,t+Z*(4.64-l)],.023,7,6)
                orb(t+Z*(4.64-l),.098,14,7)
    # Continuous load-bearing annulus keeps the oculus open.
    for k in range(24):
        a=tau*k/24
        d=X*cos(a)+Y*sin(a)
        u=Z.cross(d)
        p=d*3.59+Z*4.98
        beam(p-u*.57,p+u*.57,1.43,.62,6,True)
        beam(p-u*.49-Z*.22,p+u*.49-Z*.22,1.54,.12,7,False)
    for side in (-1,1):
        for k in range(4):
            q=V((side*(2.07+.34*k),side*8.91,2.37))
            kelp(q,Y*side,1.77+.41*k)
    # Clerestory above the four arches, then the ribbed high dome.
    kit.detail=stonePart
    for i in range(16):
        a=tau*i/16
        d=X*cos(a)+Y*sin(a)
        u=Z.cross(d)
        p=d*3.62
        tube([p+Z*z for z in [4.88,5.45,5.63,8.32,8.63,8.91]],[.52,.55,.29,.24,.41,.54],5,10,True)
        for z in [5.53,8.44]:post(p+Z*z,.43,.15,10,False,10)
        for s in [-1,1]:
            tube([p+Z*7.39,p+u*s*.21+Z*8.01,p+u*s*.74+Z*8.35],.107,7,7)
        orb(p+d*.34+Z*6.93,(.079,.079,.54),14,7)
        if i%2:
            kelp(p+d*.8+Z*8.89,d,R(.9,2.6),True)
            shelves(p+d*.29+Z*5.79,d,.72)
    for z,r,c in [(8.66,4.24,6),(8.96,4.53,7),(9.13,4.64,2),(9.45,4.58,7)]:
        post(Z*z,r,.32 if c!=7 else .13,c,c!=7,40)
    profile=[(4.47,9.52),(3.81,9.94),(3.22,10.65),(2.47,11.27),(1.41,11.91),(.91,12.62),(.69,13.17)]
    tube([Z*z for r,z in profile],[r for r,z in profile],2,40,True)
    for i in range(20):
        d=X*cos(i*pi/10)+Y*sin(i*pi/10)
        tube([Z*z+d*(r+.03) for r,z in profile],.094,7 if i%2 else 10,8)
        if i%5==0:shell(d*4.45+Z*9.23,1.28,14);kit.detail=stonePart
        if i%3==0:bloom(d*4.31+Z*9.47,d,1.34)
    post(Z*13.08,.84,.29,7,True,20)
    orb(Z*13.84,(.49,.49,.81),14)
    for i in range(6):
        d=X*cos(i*tau/6)+Y*sin(i*tau/6)
        tube([Z*13.3+d*.69,Z*14.27+d*.54,Z*15.17],[.13,.073,.04],7,7)
    post(Z*15.03,.052,.64,7,False)
    orb(Z*15.53,.14,14)
    kit.detail=gardenPart
    for i in range(4):
        d=X*cos(i*pi*.5)+Y*sin(i*pi*.5)
        u=Z.cross(d)
        for s in [-1,1]:
            p=d*9.18+u*3.51*s
            for j in range(4):
                q=p+u*R(-.77,.81)+d*R(-.21,.55)
                rock(q,R(.53,.89),R(.25,.91),4,False)
                if j%2:kelp(q+Z*.34,d,R(.91,2.53))
                else:bloom(q+Z*.28,d,1.36)
            for j in range(5):
                q=p-u*s*R(.3,1.48)+d*R(.42,1.18)
                rock(q,R(.12,.39),R(.1,.38),5,False)

# The ground and middle halls have separate shafts, so both floors have a purpose.
RISE=6.4
def ringfloor(z,axis,offset,half):
    a=axis
    b=Z.cross(a)
    w=11.93
    for s in [-1,1]:
        p=b*s*(w+half)/2+Z*(z-.22)
        beam(p-w*a,p+w*a,w-half,.44,4)
        p=a*s*(w+offset+half)/2+Z*(z-.22)
        beam(p-a*(w-offset-half)/2,p+a*(w-offset-half)/2,half*2,.44,4)
        q=a*s*offset+Z*(z+.05)
        for u in [a,b,-a,-b]:
            v=Z.cross(u)
            edge=q+u*(half+.09)
            beam(edge-v*(half+.12),edge+v*(half+.12),.14,.12,7,False)
            beam(edge-Z*.32-v*half,edge-Z*.32+v*half,.13,.13,14,False)
        for k in (-1,1):
            p=q+b*(half+.46)*k
            for h in (0,2,4):
                tube([p-Z*(h+.96),p-Z*(h+.62),p-Z*(h+.28)],[.04,.142,.012],14,6)
    p=Z*(z-.22)
    beam(p-a*(offset-half),p+a*(offset-half),2*half,.44,6)

def portal(d,r,w,z,kind):
    u=Z.cross(d)
    def at(x,y,h):return d*(r+y)+u*x+Z*(z+h)
    def block(x,h,l,height,c,y=0,depth=.71,solid=True):
        q=at(x,y,h)
        beam(q-u*l*.5,q+u*l*.5,depth,height,c,solid)
    gate=kind=='gate'
    outer=kind!='hall'
    for s in [-1,1]:
        block(s*(w+2.3)/2,2.81,w-2.3,6.48,4)
        q=at(s*2.44,0,0)
        tube([q+Z*h for h in [-.14,.58,.79,3.31,3.68]],[.58,.56,.34,.33,.52],5,10,True)
        for h in [.6,3.28]:post(q+Z*h,.48,.108,7,False,10)
        path=[at(s*x,0,h) for x,h in [(2.45,3.5),(2.11,4.18),(1.48,4.62),(.67,4.88),(0,5.29)]]
        tube(path,[.45,.42,.38,.32,.36],6,9,True)
        for b in (-1,1):
            tube([q+d*b*.35 for q in path],.086,7,6)
            q=at(s*3.19,b*.39,2.6)
            post(q,.224,.23,10,False)
            tube([q+Z*h for h in (.23,.61,1.14)],[.096,.18,.012],14,7)
        if outer:
            for h in (.31,1.05,4.6):
                block(s*(w+2.3)/2,h,w-2.3,.21,6,0,.94,False)
            for i in range(4 if gate else 3):
                x=(5.6+i*1.88 if gate else 4.79+i*2.05)
                q=at(x*s,.4,0)
                tube([q+Z*h for h in (1.25,3.81,4.47)],[.51,.49,.04],11,8)
                tube([q+d*.32+Z*h for h in (1.32,3.59,4.32)],[.16,.18,.012],13 if (i+int(s))%3==0 else 2,7)
            for i in range(7 if gate else 6):
                block(s*(1.09+i*1.89),6.64,1.02,R(.77,1.47),5,0,.91)
            for k in range(2):
                q=at(s*R(4.71,w-.5),.51,6.48)
                kelp(q,d,R(1.68,4.27),True)
                if k:bloom(q,d,1.35)
            shelves(at(s*R(4.91,w-.73),.34,R(.2,2.21)),d,R(.97,1.89))
        if gate:
            q=at(s*4.15,.25,0)
            h=R(8.04,9.15)
            tube([q+Z*i for i in (-.57,1.47,2.26,h-1,h)],[1.26,1.14,.88,.82,1.22],6,12,True)
            for y in (1.73,h-.12):post(q+Z*y,1.13,.18,7,False,12)
            tube([q+Z*i for i in (h,h+.36,h+1.7,h+3.21)],[1.42,1.38,.57,.08],2,12,True)
            orb(q+Z*(h+3.26),.19,14,7)
    block(0,5.77,2*w,1.2,4)
    block(0,6.17,2*w+.17,.46,6,0,1.12)
    block(0,5.89,2*w+.16,.086,7,0,1.16,False)
    if gate:
        block(0,6.81,7.92,1.35,6)
        for s in (-1,1):
            beam(at(s*4,.1,7.25),at(0,.1,8.71),1.11,.39,7,True)
        shell(at(0,.58,5.84),2.63,14)
        for j in range(6):
            block(0,.24-j*.11,5.89,.52,5,1.01+j*.51,.53)
    elif outer:
        orb(at(0,.54,5.29),.28,14,8)

def lowerKeep():
    box((0,0,-.53),(34.5,34.5,1.04),4)
    ringfloor(RISE,X,8,1.93)
    ringfloor(RISE*2,Y,6.12,1.84)
    for j,d in enumerate((-Y,X,Y,-X)):
        u=Z.cross(d)
        portal(d,17.32,15.41,0,'gate' if j==0 else 'wall')
        for z in [0,RISE]:
            portal(d,4.05,4.21,z,'hall')
            portal(d,11.58,11.91,z,'wall' if z else 'hall')
            for s in (-1,1):
                q=d*7.79+u*4.08*s+Z*z
                if not z:beam(q-d*3.69+Z*6.17,q+d*3.69+Z*6.17,.57,12.37,4)
                for i in range(3):
                    q=d*(5.21+i*2.46)+u*3.67*s+Z*z
                    tube([q+Z*h for h in (0,.64,.85,5.11,5.6,6.19)],[.49,.47,.29,.29,.47,.47],5,8,True)
                    post(q+Z*4.89,.36,.14,7,False,9)
                q=d*8.44+u*s*3.32+Z*(z+2.94)
                hoop(q,d*1.41,Z*1.41,.091,7,18)
                for k in range(5+j):
                    a=tau*k/(5+j)
                    f=Z*sin(a)+d*cos(a)
                    tube([q,q+f*.79,q+f*1.36],[.069,.168,.014],10,6)
                orb(q-u*s*.14,.23,14 if z else 15,7)
                if s==1:
                    kelp(q-Z*2.93-u*.31,-u,R(1.53,3.08))
                    bloom(q-Z*2.87-u*.32+d*1.2,-u,1.73)
        for s in [-1,1]:
            for h in [0,RISE]:
                for v in [.76,1.07]:
                    end=5.76 if (h>0 and j%2) else 11.25
                    beam(d*.2+u*s*v+Z*(h+.046),d*end+u*s*v+Z*(h+.046),.073,.067,7 if v>.8 else 13,False)
            for k in range(3):
                q=d*R(17.77,18.55)+u*R(4.86,14)*s
                rock(q,R(.76,1.32),R(.81,1.75),4,False)
                kelp(q+d*.48,d,R(1.41,3.4))
                if k%2:bloom(q+d*.81,d,R(1.54,2.61))
    # Thick outer donjons and buttresses rise above the curtain.
    for x in [-1,1]:
        for y in [-1,1]:
            q=V((x*15.76,y*15.76,0))
            h=(12.28 if y<0 else 16.3)+R(-.53,.66)
            tube([q+Z*z for z in (-.86,1.19,2.55,h-3.79,h-1.55,h)],[4.39,4.26,3.57,3.16,3.48,4.33],4,16,True)
            for z,r,c in [(1.44,4.16,6),(2.01,3.92,7),(h-4.21,3.4,6),(h-1.31,3.81,7),(h,4.62,6),(h+.43,4.74,7)]:
                post(q+Z*z,r,.38 if c==6 else .19,c,False,16)
            prof=[(4.89,.53),(4.73,1.02),(3.14,2.21),(1.42,4.38),(.71,5.85),(.29,7.47)]
            tube([q+Z*(h+z) for r,z in prof],[r for r,z in prof],2,24,True)
            for i in range(12):
                d=X*cos(i*pi/6)+Y*sin(i*pi/6)
                tube([q+d*r+Z*(h+z) for r,z in prof],.114,7,6)
                tube([q+d*r+Z*z for r,z in [(3.96,1.31),(3.55,2.55),(3.14,h-3.84),(3.74,h-1.07)]],[.24,.15,.13,.23],10,7)
                a=pi*(i+.5)/6
                d=X*cos(a)+Y*sin(a)
                for c,v,r in [(11,.54,.0),(13,.23,.31)]:
                    tube([q+d*(b+r)+Z*(h+z) for b,z in [(3.29,-3.77),(3.43,-2.24),(3.54,-1.62)]],[v,v*.86,.04],c,8)
                if q.dot(d)<-3:continue
                kelp(q+d*4.75+Z*(h+.27),d,R(2,5.8),True)
                if i%2:shelves(q+d*3.28+Z*R(2.41,6.83),d,2.31)
                if i%3==0:bloom(q+d*4.16+Z*(h+.46),d,2.1)
                kelp(q+d*4.39,d,R(1.44,4.79))
            orb(q+Z*(h+7.65),(.37,.37,.72),14,10)
            for k in range(3):
                a=V((x*(6.07+1.82*k),y*9.2,0))
                rock(a,1.23,R(.66,1.56),4,False)
                bloom(a+Z*.75,-Y*y,R(1.96,2.93))
                kelp(a+Z*.81,-Y*y,R(2.15,3.77))

if __name__=='__main__':
 # Keep secondary masonry and spires at mid distance. Only the reef garden and fine trim fade out.
 kit.index=0
 kit.body=Part()
 kit.detail=Part()
 gardenPart=kit.detail
 stonePart=Part()
 def structural(fn):
     def run(*args):
         kit.detail=stonePart
         fn(*args)
         kit.detail=gardenPart
     return run
 turret=structural(turret)
 shell=structural(shell)
 palace()
 for part in (kit.body,gardenPart,stonePart):
     part.v=[p+Z*(RISE*2) for p in part.v]
 lowerKeep()
 solid=kit.body.make('CourtSolid')
 stone=stonePart.make('CourtCrown')
 trim=gardenPart.make('CourtTrim')
 for ob in (solid,stone,trim):ob.select_set(True)
 bpy.context.view_layer.objects.active=solid
 bpy.ops.export_scene.fbx(filepath=str(out/'Court.fbx'),use_selection=True,bake_anim=False,
     apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_triangles=True,mesh_smooth_type='OFF')
 sc=bpy.context.scene
 for ob in sc.objects:
     if ob.type=='MESH':
         assert not ob.data.validate()
         assert min(p.area for p in ob.data.polygons)>1e-11
         print('AUDIT',ob.name,ob.dimensions[:],len(ob.data.polygons))
 sc.render.engine='CYCLES'
 sc.cycles.samples=6
 sc.cycles.use_denoising=True
 sc.render.resolution_percentage=100
 sc.render.resolution_x=1040
 sc.render.resolution_y=860
 sc.world=bpy.data.worlds.new('Lagoon')
 sc.world.color=(.16,.26,.33)
 sc.view_settings.view_transform='AgX'
 sc.view_settings.look='AgX - Medium High Contrast'
 bpy.ops.object.camera_add()
 cam=sc.camera=bpy.context.object
 for xyz,col in [((-28,-37,48),(1,.89,.72)),((40,1,32),(.44,.77,1)),((0,43,38),(.5,1,.92))]:
     bpy.ops.object.light_add(type='AREA',location=xyz)
     l=bpy.context.object;l.data.color=col
     l.data.energy=45100;l.data.shape='DISK';l.data.size=16
     l.rotation_euler=(Z*11-l.location).to_track_quat('-Z','Y').to_euler()
 for p in [(0,0,4),(0,0,10),(0,0,16),(0,-8,3),(0,-14,4),(8,0,8)]:
     bpy.ops.object.light_add(type='POINT',location=p)
     l=bpy.context.object;l.data.energy=750;l.data.color=(.54,.94,1);l.data.shadow_soft_size=1.5
 for suffix,loc,target,lens in [('front',(24,-76,36),(0,0,11.9),47),('back',(-49,72,49),(0,0,12.4),48),('hall',(0,-14.61,2.8),(0,0,2.72),23),('shaft',(5.32,.01,4.15),(8.2,0,6.7),21)]:
     cam.data.lens=lens
     cam.location=loc
     cam.rotation_euler=(V(target)-cam.location).to_track_quat('-Z','Y').to_euler()
     sc.render.filepath=str(out/('Court'+suffix+'.png'))
     bpy.ops.render.render(write_still=True)
 bpy.ops.wm.save_as_mainfile(filepath=str(root/'Palace.blend'),compress=True)
 