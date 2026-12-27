"""Hand-tied lures. Swivel, sinker with a Turk's head and the three streaming tails are separate attachments."""
from soundings import *
from demitasse import loft

def bead():
    for i in range(3):
        v=X if i%2 else Z
        a=P(0,.307+i*.077,.009)
        tube([a+Y*(.063*cos(tau*j/32))+v*(.034*sin(tau*j/32)) for j in range(33)],.01,7,10)
    tube([P(0,.157),P(0,.269),P(0,.287)],[.037,.029,.024],9,16,True)
    for j in range(5):
        disc(P(0,.164+.02*j),[(0,.041),(.009,.041)],7,14)
    for side in (-1,1):
        q=P(side*.115,.114,.057)
        orb(q,.046,7,21)
        orb(q+X*.018*side,.036,11,22)
        orb(q+X*.048*side+Z*.014,.009,10,11)

def bell(style):
    bead()
    body=[(-.281,.041,.043),(-.213,.068,.077),(-.113,.127,.121),(.034,.156,.163),(.156,.123,.12),(.206,.051,.079),(.217,.021,.028)]
    rows=[]
    for y,r,h in loft(body,4):
        row=[]
        for i in range(52):
            a=tau*i/52
            lift=1+.078*cos(14*a+.62*y)
            row.append(P(r*cos(a)*lift,y,h*sin(a)*lift+.019*cos(6*y)))
        rows.append(row)
    sweep(rows[::-1],[10,6,2][style],True)
    for j in range(0,52,4):
        tube([row[j] for row in rows],.005,7 if j%3 else 10,8)
    for k in range(7):
        q=P(0,-.302+.017*k)
        disc(q,[(0,.052),(.011,.059)],2 if k%2 else 7,20,True)
    if style==0:
        for j in range(6):
            q=P(0,.051*j-.139,.045)
            tube([q,q+Z*.147,q+Z*.172-Y*.043],[.031,.023,.003],10,13)
    elif style==1:
        for s in (-1,1):
            p=P(s*.092,.078,.037)
            tube([p,p+X*.139*s-Y*.144,p+X*.227*s-Y*.28],[.021,.037,.004],6,14)
            for j in range(6):
                q=p+P(s*(.11+j*.017),-.107-j*.02)
                tube([q,q-Y*(.152-j*.013)],.011,7,9)
    else:
        for k in range(4):
            q=Y*(.072*k-.104)
            orb(q+Z*.146,(.047,.023,.034),15,15)
        for s in (-1,1):
            for k in range(9):
                orb(P(s*.102,k*.025-.117,.112),.014,10,10)

def tassel(style):
    for i in range((18,9,14)[style]):
        a=tau*i/(18,9,14)[style]
        u=P(cos(a),0,sin(a))
        path=[]
        for j in range(15):
            x=j/14
            spread=(.033+(.119+.043*sin(i*4))*x*(1.035+.213*sin(7*x+i)))
            p=u*spread-Y*x*(.482+.082*sin(i*1.74)+.062*style)+X*x*x*.096
            path.append(p)
        col=([10,6,7],[8,2,10],[6,2,7])[style][i%3]
        tube(path,[.008+.01*sin(j*pi/14) for j in range(15)],col,9,True)
        if style==1:
            for k in range(2,13):
                v=Y.cross(u)
                for s in (1,-1):
                    p=path[k]
                    tube([p,p+v*s*.031-Y*.034,p+v*s*.052-Y*.082],[.006,.007,.002],10 if k%5==0 else 8,7)
        if style==2:
            orb(path[-1],(.021,.047,.022),15,13)
    for k in range(4):
        disc(P(0,-.011*k),[(0,.051),(.006,.056)],9 if k%2 else 7,18)

def weight():
    post(-Z*.081,.008,.172,9,True,14)
    orb(-Z*.17,(.071,.064,.091),11,28)
    for j in range(3):
        path=[]
        for k in range(73):
            a=tau*k/72
            r=.074+.007*cos(6*a+j*tau/3)
            path.append(P(r*cos(a),r*sin(a),-.17+.032*sin(3*a+j*tau/3)))
        tube(path,.007,7 if j==0 else 9,9)
    ring(-Z*.084,.031,.009,7,27)

def kelp():
    # A loose holdfast, paired floats and twisted, fluted straps.
    for i in range(11):
        a=tau*i/11
        d=P(cos(a),sin(a),0)
        side=Z.cross(d)
        tube([Z*.24,Z*.13+d*.08,d*.12+side*.087+Z*.084,d*.21+side*.037+Z*.035,d*.265],
             [.026,.034,.026,.016,.006],9,8)
    for i in range(8):
        a=2.401*i
        d=P(cos(a),sin(a),0)
        s=Z.cross(d)
        steps=22
        rings=[]
        rib=[]
        height=1.15+.54*cos(4.694*i)
        for j in range(steps+1):
            t=j/steps
            pt=Z*(.13+height*t)+d*(.035+.492*t**1.8)+s*(.14*sin(t*7+i)*t)+Y*t*t*.315
            phi=a+1.83*sin(5*t+i)+t*.49
            u=P(cos(phi),sin(phi),0)
            v=Z.cross(u)
            width=.016+.084*(sin(t*pi)**.76)*(.91+.18*sin(t*26+i))
            thick=.006+.007*(1-t)
            strip=[]
            for k in range(12):
                angle=tau*k/12
                y=sin(angle)
                x=cos(angle)
                strip.append(pt+u*width*x+v*(thick*y+.041*x*x*sin(i+t*19)*sin(pi*t)))
            rings.append(strip)
            rib.append(pt+v*thick)
            if j==8 and i%2==0:
                for mult in (1,-1):
                    pivot=pt+u*mult*width
                    tip=pivot+u*mult*.036+Z*.071
                    tube([pivot-Z*.041,tip],[.009,.006],8,7)
                    orb(tip,(.036,.039,.064),7,12)
        sweep(rings,8 if i%3 else 6)
        tube(rib,[.0084-.0058*j/steps for j in range(steps+1)],7,6)

def build_cormorant():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Conch',lambda:bell(0),P(-.8,0)),('Wing',lambda:bell(1),P(0,0)),('Pearl',lambda:bell(2),P(.8,0)),('Thread',lambda:tassel(0),P(-.8,-.29)),('Weed',lambda:tassel(1),P(0,-.29)),('Fuse',lambda:tassel(2),P(.8,-.29)),('Sinker',weight,P(0,0,-.11)),('Kelp',kelp,P(2,0))]:
        random.seed('cormorant-'+name)
        lanterns.clear()
        export('MarineCormorant'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Cormorant.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
