"""Harp Reef. A fractured lintel, a lost trap and two distinct recovery colonies.
Coordinates in metres. The east and west cliff faces always leave a 2.5 m throat.
"""
from gannet import *

def pad():
    basalt(P(0,0,-.59),1.21,.87,.7,4)
    for j in range(8):
        a=j*2.39996
        p=P(.89*cos(a),.58*sin(a),-.29)
        basalt(p,.31+.12*sin(a),.29,.43+.04*cos(11*a),j,13 if j%3==1 else 4)
        if j%3==0:
            for k in range(5):
                direction=P(cos(k*1.7),sin(k*1.7))
                q=p+direction*.11+Z*.41
                tube([q,q+direction*.027+Z*.071,q+Z*.107+direction*.041],[.059,.045,.028],10,8)
    for j in range(13):
        p=P(.8*cos(9*j),.49*sin(9*j),.094)
        orb(p,(.099,.13,.047),3,10)

def sponge():
    # Flared tube corals. An inward turning lip around a shadowed throat,
    # then raised septa climbing each calyx from the foot.
    for j in range(7):
        a=j*2.39996
        p=P(cos(a)*1.16,sin(a))*(.17+.063*j)
        dr=P(.21*cos(a),.19*sin(a))
        h=.47+.22*cos(a*3)+.068*(6-j)
        top=p+h*Z+dr
        rings=[]
        for height,r in [(0,.086),(.18,.085),(.61,.127),(.84,.15),(.96,.187),(1,.169),(.97,.146),(.89,.117),(.67,.068)]:
            rows=[]
            for k in range(24):
                t=tau*k/24
                radius=r*(1+.069*sin(7*t+a)+.1*cos(3*t))
                rows.append(p+Z*(height*h+.019*cos(3*t+a)*height)+dr*height**1.4+P(cos(t),sin(t))*radius)
            rings.append(rows)
        sweep(rings,8,True,True)
        orb(top-Z*.142,(.085,.088,.041),11,10)
        for k in range(j%3,24,3):
            path=[r[k] for r in rings[1:7]]
            tube(path,[.002,.005,.009,.008,.007,.006],2,6)
        for k in range(6):
            p0=rings[2][3*k]
            orb(p0,.015,6,8)

def fan():
    # Flattened candelabrum. Every fork continues the grain of its parent.
    p=P(.04,.015,0)
    for i in range(-4,5):
        u=i/4
        end=P(1.174*u,.163*cos(i*2.71),1.53-.63*u*u+.125*sin(i*8))
        path=[]
        for k in range(9):
            t=k/8
            path.append(p+P(end.x*sin(t*1.5)+.062*t*sin(t*11+i),end.y*t+.043*sin(9*t+i),end.z*t))
        tube(path,[.122,.085,.055,.052,.043,.032,.028,.024,.014],6,11,True,.071)
        for k in range(3,9):
            s=1 if (k+i)%2 else -1
            q=path[k]
            r=q+P(s*R(.059,.147),R(-.087,.076),R(.068,.116))
            b=r+P(s*.035,.041*cos(3*k),.124+.076*cos(i*17+k))
            m=q.lerp(r,.4)+P(.02*s,0,-.018)
            elbow=r.lerp(b,.45)+P(.011*s,.014,-.004)
            tube([q,m,r,elbow,b],[.028,.023,.021,.016,.009],6,9,True,.048)
            orb(b,(.013,.014,.019),10,8)
            d=r+P(-s*.043,-.033,R(.052,.093))
            tube([r,r.lerp(d,.53)-Y*.016,d],[.021,.015,.007],6,7)
            orb(d,.009,10,7)
            if k%2:
                n=q.lerp(r,.86)
                tube([n,n-Y*.057,n-Y*.081+Z*.044],[.017,.012,.008],6,7)
                orb(n-Y*.081+Z*.044,.011,10,7)
        orb(end.lerp(path[-1],.61),.023,10,8)

def snag():
    def knot(i,j):
        x=(i-6)*.145
        y=(j-5)*.104
        z=.58-.34*x*x-.99*y*y+.063*sin(7*x+4*y)
        return P(x,y,z)
    for a in range(13):
        tube([knot(a,b) for b in range(11)],.015 if a%6==0 else .008,1 if a%6 else 9,7,True)
    for j in range(11):
        tube([knot(i,j)+Z*.009 for i in range(13)],.016 if j%5==0 else .009,1 if j%5 else 9,7,True)
    for k in range(7):
        p=knot(2*k,0)
        orb(p,(.084,.065,.055),6 if k%2 else 10,14)
        hoop(p,Y*.068,Z*.057,.011,11,16)
    for k in range(3):
        p=knot(3+k*3,8)
        tube([p,p+Z*.21-Y*.06,p+Z*.18+Y*.13,p+Y*.204],[.02,.014,.018,.015],9,9)

def flask():
    # Stove fuel flask, dents, double seams, a crimped lid, bail and a cork.
    tube([Z*h for h in (-.26,-.251,-.213,.1,.14,.183,.211,.266)],
         [.083,.11,.121,.12,.106,.064,.054,.053],8,23,True,.027)
    for z in (-.236,-.128,.053,.098,.26):
        r=.121 if z<.2 else .055
        hoop(Z*z,X*r,Y*r,.008,9,28)
    post(Z*.253,.051,.042,0,False,15)
    tube([X*.113+Z*.078,X*.154+Z*.151,X*.139+Z*.233,X*.05+Z*.229],.013,7,9)
    tube([Z*-.11,Z*.021],.123,10,28)
    disc(P(0,-.126,-.043),[(-.007,.046),(.012,.046)],6,21)

def basket():
    # Lobster-pot salvage hamper, flared staves and a hanging marker.
    post(Z*-.064,.498,.17,1,True,36)
    for j in range(19):
        d=direction(j,19)
        tube([d*.44,d*.513+Z*.29,d*.594+Z*.79],[.034,.028,.038],0,9,True)
    for j in range(10):
        r=.477+.014*j
        hoop(Z*(.105+.071*j),X*r,Y*r,.026 if j%3 else .035,7 if j in (0,9) else 1,48)
    for s in (-1,1):
        p=X*.617*s+Z*.762
        hoop(p,Y*.137,Z*.103,.023,7,20)
    tube([Y*.472,Y*.622+Z*1.64],.036,9,14,True)
    for h,r,c in [(1.34,.107,9),(1.41,.126,15),(1.53,.134,7)]:
        post(Y*.604+Z*h,r,.12,c,False,22)
    orb(Y*.604+Z*1.67,(.127,.13,.069),2,16)

def pillars():
    for side in (-1,1):
        for k in range(5):
            p=P(side*(2.66+.12*cos(k*5)),.09*sin(k*3),k*.91-.94)
            basalt(p,1.28-.061*k,1.68-.144*k,1.34+.23*sin(k*17),k*side,4 if k%2 else 13)
            for v in (-1,1):
                q=p+P(.14*cos(k),1.06*v,.77)
                basalt(q,.69,.51,.49+.13*cos(k),k,4,False)
        for i in range(3):
            q=P(2.28*side,1.23+.24*i,-.81)
            basalt(q,.81,.68,1.57-.27*i,i,13)
        # Water-worn knees curve into the opening. Leave both exits open.
        for i in range(4):
            x=side*(1.99-i*.295)
            basalt(P(x,-.13,1.77+i*.319),.69,.94,1.27+.15*cos(i*8),i+4,13 if i%2 else 4)
        for j in range(5):
            p=P((3.29+.23*cos(3*j))*side,.26*sin(j*3),-.84)
            v=P((.87+.31*cos(j))*side,-1.29+j*.55,0)
            basalt(p+v,.978+.26*cos(j),.91,2.8+.88*sin(j*4)+side*.62,j,4)
        for j in range(6):
            p=P((2.47+.54*sin(j*4.79))*side,-1.26+.036*j,.94+.457*j)
            basalt(p,.64+.18*sin(j),.51,.17+.05*cos(j),j,13,False)
            basalt(p+Z*.108-X*.19,.43,.49,.159,j,4,False)
            for k in range(3):
                q=p+P((k-1)*.13,-.32,.12)
                orb(q,(.059,.079,.052+.021*sin(j+k)),8,8)
    basalt(P(-.41,0,3.15),3.39,1.05,1.37,2)
    basalt(P(-1.52,.14,3.63),2.27,1.4,1.94,7,13)
    basalt(P(1.7,.081,3.77),1.63,1.03,.68,4)
    for j in range(15):
        p=P(-2.9+.344*j,-.84+.31*cos(j*1.9),4.17+.57*cos(j*.39-1.58))
        basalt(p,.37,.51,.41+.26*sin(4*j),j,4,False)
        for k in range(3):
            q=p+P(.14*k-.13,-.17,.3)
            tube([q-Z*.22,q-Y*.031,q+P(.13,-.129,.21+.11*cos(k+j))],[.103,.072,.013],8,9)
    for j in range(13):
        p=P((j-6)*.392,.32*sin(j*8),3.86)
        tube([p,p-Z*.62,p-Z*R(.71,.98)],[.24,.119,.016],4,10,False,.08)

def plug():
    for j in range(4):
        for i in (-1,1):
            basalt(P(.69*i-.14,.103*sin(j),j*.96-.82),1.17,1.1,1.51+.11*i,j,4 if j%2 else 13)
    for i in range(-3,4):
        p=P(.41*i,-.91,.013)
        tube([p,p+P(.08,.21,.85),p+P(-.029,.09,1.3)],[.083,.11,.024],9,11)
    for i in range(9):
        p=P(.32*(i-4),-1.09,.24+.24*sin(i))
        orb(p,(.123,.112,.149),3,11)

def shard():
    basalt(P(0,0,-.19),.61,.48,.58,7)
    basalt(P(-.13,.016,.186),.35,.32,.29,2,13,False)

def build_harp():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Shelf',pad,P(-7,0)),('Flutes',sponge,P(-7,0,.1)),('Fan',fan,P(-7,1)),('Snag',snag,P(6,0)),('Flask',flask,P(6,2,1)),('Basket',basket,P(-6,-4)),('Span',pillars,P(0,0)),('Seal',plug,P(0,0)),('Stone',shard,P(5,-3))]:
        random.seed('harp-'+name)
        lanterns.clear()
        export('MarineHarp'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Harp.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
