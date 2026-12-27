"""Boatwright's veranda, landing and foliage. X right, Y inland, Z up (metres)."""
from nacre import *

# Light centres shared by the per-vertex bounce bake and Unity's lamp halos.
lanterns=[]
def direction(k,n):
    a=k*tau/n
    return X*cos(a)+Y*sin(a)

def spar(path,w,h,shade,solid=False,up=Z):
    # Bevelled curved timber. Keep the same grain along the whole sweep.
    cut=min(w,h)*.17
    profile=[(-w/2+cut,-h/2),(w/2-cut,-h/2),(w/2,-h/2+cut),(w/2,h/2-cut),
        (w/2-cut,h/2),(-w/2+cut,h/2),(-w/2,h/2-cut),(-w/2,-h/2+cut)]
    rings=[]
    for j,p in enumerate(path):
        d=path[min(j+1,len(path)-1)]-path[max(j-1,0)]
        a,b=axes(d,up)
        rings.append([p+a*x+b*y for x,y in profile])
    sweep(rings,shade,solid)

def binding(p,r,count=4,thick=.029):
    path=[]
    for j in range(14*count+1):
        t=j/14
        path.append(p+direction(j,14)*r+Z*(thick*(2.02*t+.28*sin(3.7*t))))
    tube(path,thick,12,6)

def lantern(p,size=1):
    # Centred on the burner. Flared, faceted glazing between two rolled caps.
    lanterns.append((*p,size))
    def form(rows,c):
        tube([p+Z*h*size for h,w in rows],[w*size for h,w in rows],c,8)
    form([(-.31,.05),(-.245,.093),(-.21,.177),(-.166,.174)],11)
    form([(-.197,.186),(-.169,.186)],7)
    form([(-.169,.143),(.146,.175)],15)
    form([(.134,.194),(.164,.197),(.239,.086),(.275,.074)],11)
    form([(.145,.206),(.164,.202)],7)
    form([(.237,.094),(.26,.094)],7)
    for j in range(6):
        d=direction(j,6)
        tube([p+size*(d*.15-Z*.17),p+size*(d*.182+Z*.15)],.012*size,11,5)
    hoop(p+Z*.309*size,X*.055*size,Z*.06*size,.014*size,11,10)

def bracket(p,size=1,side=0):
    arm=(X*side-Y).normalized()
    q=p+arm*size*.385
    path=[p+arm*x*size+Z*z*size for x,z in [(0,.18),(.12,.31),(.27,.4),(.365,.39),(.385,.346)]]
    tube(path,.028*size,11,7)
    tube([p+Z*.17*size,p+Z*.43*size],.053*size,7,8)
    lantern(q,size)

def bollard(p,h,light=False):
    post(p-Z*3.45,.158,3.45+h,0,True,10)
    for z,w,t,c in [(-.17,.176,.062,11),(.06,.167,.045,7),(h-.08,.17,.056,11)]:
        post(p+Z*z,w,t,c,False,10)
    binding(p+Z*(h-.272),.166,3,.026)
    if light:lantern(p+Z*(h+.301),1.03)
    else:post(p+Z*h,.143,.027,1,False,10)

def hawser(a,b,dip=.17):
    path=[a.lerp(b,t)-Z*(sin(t*pi)*dip) for t in [k/16 for k in range(17)]]
    tube(path,.044,12,7,True)

def netting(p,q):
    # Sagging knotted mesh drawn up between the outside posts.
    def knot(i,j):
        u=i/12; v=j/5
        return p.lerp(q,u)-Z*(.25*sin(pi*u)+v*(.85-.13*sin(pi*u)))+Y*(-.23*v+.035*cos(i))
    for j in (0,5):tube([knot(i,j) for i in range(13)],.035,12,7)
    for a in range(2):
        for i in range(0,13):
            path=[knot(i+(.47 if j%2==a else 0),j) for j in range(6)]
            tube(path,.013,12,5)
    for j in range(1,5):
        for i in range(1,12,2):
            q=knot(i,j)
            post(q-Z*.018,.026,.045,12,False,5)

def coopers(p,r=.44,h=.92):
    # Bulged staves, recessed head, iron hoops with brass studs.
    p=V(p)
    for i in range(14):
        def section(t,s):
            return [p+Z*(h*t)+direction(i+f,14)*r*s*width
                for f,width in [(0,.91),(.002,.984),(.066,1),(.934,1),(.998,.984),(1,.91)]]
        sweep([section(t,s) for t,s in [(0,.845),(.19,.94),(.5,1),(.81,.94),(1,.845)]],0 if i%4 else 3,False)
    post(p,.787*r,.967*h,0,True,14)
    for y in [-.42,-.06,.3]:
        a=p+Y*y*r+Z*.97*h
        beam(a-X*r*.66,a+X*r*.66,r*.35,.016,0,False)
    for z,w in ((.123,.942),(.5,1.012),(.877,.942)):
        post(p+Z*h*(z-.034),w*r,h*.068,11,False,14)
        for j in (8,10,12):
            q=p+direction(j,14)*w*r+Z*h*z
            tube([q-Y*.016,q+Y*.018],.019,7,6)

def blade(p,d,t,w,shade):
    # Folded leaf section, drooping toward its point.
    rings=[]
    across=Z.cross(d).normalized()
    for i in range(7):
        f=i/6
        a=p+d*f+Z*t*(sin(f*2.33)+.06*f)
        r=w*(.029+sin(f*pi)**.73)
        rings.append([a-across*r,a+Z*(r*.29),a+across*r,a-Z*(r*.16)])
    sweep(rings,shade,False,True)

def fern(p,size):
    for k in range(14):
        d=direction(k*5,14)*size*(1.2-.043*k)
        blade(p,d,size*(.47+k*.068),.175*size,6 if k%3==0 else 8)

def palm_tree(p,h,lean):
    p=V(p)
    for j in range(21):
        def trunk(t):return p+Z*t*h+X*lean*(t*t-.27*t)+Y*h*.105*t*t
        r=(.343-.183*j/21)*(h/6)**.75
        t=j/21
        tube([trunk(t),trunk(t+.04),trunk(t+.05)],[r*.88,r,r*.86],0 if j%3 else 3,9,False,.04)
    post(p,.237,1.57,0,True)
    p=trunk(1)
    for k in range(13):
        d=direction(k*5,13)
        side=Z.cross(d)
        l=R(2.39,3.52)
        # The low western crown ends outside the eave. The taller eastern
        # crown arches above the shingles instead of dropping through the wall.
        if p.x< -9 and d.x>.54:l=min(l,(abs(p.x)-7.57)/d.x)
        over_roof=p.x>0 and d.x<-.26
        drop=min(-.069,.49-k*.059) if over_roof else .49-k*.059
        def frond(t):
            return p+l*(d*t+Z*(.32*sin(pi*t)-t*t*drop))+side*(.19*t*t)
        tube([frond(j/10) for j in range(11)],[.009+.053*(1-i/10) for i in range(11)],8,5)
        for s in (-1,1):
            for j in range(13):
                t=.037+j*.069
                a=frond(t); b=frond(t+.082)
                w=R(.44,.69)*(.22+sin(pi*t)**.6)
                c=(b+a)*.5+w*(side*s*.72+d*(.68+t*.31)-Z*(.46+t*t))
                mid=(b+a)*.5
                sweep([[q+(a-mid)*f,q+Z*.04*f,q+(b-mid)*f,q-Z*.026*f] for q,f in
                    [(mid,1.08),(mid.lerp(c,.49)+Z*.114,.89),(c,.026)]],8 if (k+j)%4 else 6,False,True)
    for j in range(5):orb(p+direction(j,5)*.156-Z*.19,(.126,.131,.19),3,7)

def garland(p,length):
    for j in range(9):
        origin=p+X*R(-.34,.34)+Y*R(-.17,.08)
        scale=length*(1 if j==2 else R(.25,.89))
        path=[origin-Z*scale*i/10+X*(.096*sin(i*.7+j)) for i in range(11)]
        tube(path,.016,6,5)
        for i,q in enumerate(path):
            d=(X*(-1 if i%2 else 1)-Y*.62)*R(.075,.21)-Z*R(.13,.221)
            blade(q,d,.071,.114,8 if j%2 else 6)

def awning(s):
    # Weathered canvas stretched between the wall plate and the sheet lines.
    # A shallow double curve catches the light along each seam.
    def cloth(u,v):
        a=(2.34+1.84*u**1.8 if s<0 else 2.23+.57*u)
        z=3.34*(1-v)+a*v-u*(1-u)*v*.96-v*(1-v)*.91
        z+=.048*sin(25*u+v)*sin(pi*v)+.025*cos(47*u+2*v)*v
        span=3.62 if s<0 else 3.62-.93*v
        return V((s*(3.12+u*span),-5.86-v*3.4,z))
    for j in range(24):
        rings=[]
        for k in range(10):
            a=cloth(j/24,k/9);b=cloth((j+1)/24,k/9)
            a.x-=s*.002;b.x+=s*.002
            rings.append([a,b,b-Z*.021,a-Z*.021])
        sweep(rings,14 if s<0 else 10,False)
    for i in range(9):
        path=[cloth(i/8,j/9)+Z*.008 for j in range(10)]
        tube(path,.019 if i in (0,8) else .006,12 if i in (0,8) else (14 if s<0 else 10),5)
        q=path[-1]
        if i<8:
            rings=[]
            for j in range(7):
                a=cloth((i+j/6)/8,1)
                d=a-Y*R(.018,.056)-Z*(.04+(.071 if s<0 else .121)*sin(pi*j/6)+(.053 if j==3 else 0))
                rings.append([a,d,d+Y*.018,a+Y*.018])
            sweep(rings,14 if s<0 else 10,False)
        if i%2==0:
            hoop(q-Y*.023-Z*.028,X*.034,Z*.034,.008,7,8)
            tube([q,q-Y*.028-Z*.128,q+X*.024-Z*.218],.012,12,5)
    for u in (0,1):
        q=cloth(u,1)
        p=V((q.x-.07*s,-9.22,.085))
        if u:
            tube([p,q+Z*.21],[.214,.157],0,10,True)
            binding(q-Z*.184,.165)
            binding(p+Z*.98,.204,5,.038)
            bracket(q-Z*(.75 if s<0 else .54),1.24 if s<0 else .91,s)
            beam(q+X*s*.37,q-X*s*.25,.093,.089,0,False)
        else:
            # Suspend the low inner corner from the carved porch knee.
            tube([q,q+Y*.34+Z*.31,V((s*3.03,-6.62,3.52))],.035,12,7)
    garland(V((s*3.49,-7.29,3.59)),1.47 if s<0 else .92)

def waterfront():
    # An uninterrupted walkable core supports the short, individually fitted boards.
    # Keep the landing, flared ends and 3.7 m approach on the same level.
    box((0,-9.13,-.059),(14.96,4.99,.298),3)
    for i in range(15):
        y=-6.82-.331*i
        split=R(-1.34,1.44)
        spans=[-7.5,-3.69+R(-.94,1),split,3.69+R(-1,1),7.5]
        for x1,x2 in zip(spans,spans[1:]):
            beam((x1+.004,y,.066),(x2-.004,y,.066),.326,.083,1 if i%5 else 0,False)
            for x in (x1+.085,x2-.085):post((x,y,.102),.017,.008,11,False,6)
    box((0,-11.54,-.091),(15.07,.182,.238),0,False)
    for i in range(18):
        y=-18.2+.37*i
        box((0,y,.011),(3.7,.362,.19),1 if i%4 else 0)
        for s in (-1,1):post((s*1.54,y,.1),.02,.01,11,False,6)
    for s in (-1,1):
        moor=[V((s*1.71,-18.13+.036*k+.37*i,.105)) for k,i in enumerate((0,8,17))]
        for i,p in enumerate(moor):
            bollard(p,.671,i!=1)
            if i==1:hawser(moor[i-1]+Z*.49,p+Z*.49)  # Second span is fitted per neighbor in Unity.
        last=moor[-1]+Z*.49
        for i in range(3):
            p=V((s*(3.48+1.894*i),-11.428,.107))
            bollard(p,.762)
            hawser(last,p+Z*.586,.204)
            last=p+Z*.586
            beam(p-Z*1.14,p-X*.79*s-Z*.217,.159,.16,0,False)
        for i in range(3):
            p=V((s*7.24,-9.12+i*2.33,.085))
            bollard(p,.89)
            hawser(last,p+Z*.73)
            last=p+Z*.73
        # Heavy bollards carry the tied-in canvas. Open the middle for boarding.
        awning(s)
        if s<0:netting(V((s*6.68,-9.37,1.38)),V((s*4.45,-9.68,.965)))
        else:coopers((4.64,-9.73,.108),.329,.671)
        coopers((s*3.54,-9.15,.105),.425,.868)
        coopers((s*5.66,-7.39,.105),.521,1.07)
        coopers((s*5.03,-7.96,.105),.351,.684)
        planter=V((s*2.94,-7.45,.104))
        coopers(planter,.351,.557)
        fern(planter+Z*.485,.69)
        fern(V((s*5.57,-6.72,.1)),.67)
        fern(V((s*(6.58 if s<0 else 5.69),-9.18,.1)),.65)
        # Mooring rail under the windows and a smaller lantern on each return.
        for x in (3.39,5.88,7.16):
            a=V((s*x,-6.848,.105))
            beam(a,a+Z*.861,.154,.152,0,False)
            binding(a+Z*.717,.112,2,.022)
        beam((s*3.221,-6.845,.91),(s*7.26,-6.845,.91),.152,.112,0,False)
        mast=V((7.24*s,-6.79,.086))
        post(mast,.134,3.18,0,True,9)
        binding(mast+Z*2.78,.142,3)
        bracket(mast+Z*2.294,.98,s)
        tube([mast+Z*2.824,V((s*(6.74 if s<0 else 5.81),-9.26,4.18 if s<0 else 2.8))],.029,12,6)
        if s<0:
            cargo((-3.69,-8.88,.974),.403)
            palm_tree((-8.46,-7.11,-.19),6.63,1.98)
            palm_tree((-9.76,-3.42,-.12),4.83,.76)
        else:
            palm_tree((8.13,-4.17,-.28),5.39,-.66)
        for j in range(6):
            p=V((s*R(8.05,8.83),-10.72+.91*j,-1.21))
            h=R(1.32,1.86)
            rock(p,R(.88,1.46),h,4 if j%3 else 5,False)
            fern(p+Z*h*.84,R(.49,1.02))
