"""The wreck of the Petrel. Metres, +Y aft, +Z up. Run via harbor.py -- --vault."""
from veranda import *
from residences import P
import os

# A turned, open bronze casting. Both rims have rolled bevels. Weld the long
# seam geometrically and keep just a UV seam in the fleet metal strip.
def turning(center,section,c,n=64,solid=False):
    target=kit.body if solid else kit.detail
    start=len(target.v)
    for depth,r in section:
        for k in range(n):
            a=tau*k/n
            target.v.append(center+P(r*cos(a),depth,r*sin(a)))
    for j in range(len(section)):
        m=(j+1)%len(section)
        for k in range(n):
            i=(k+1)%n
            u,v=k/n,(k+1)/n
            target.face((start+j*n+k,start+j*n+i,start+m*n+i,start+m*n+k),c,
                        [(u,0),(v,0),(v,1),(u,1)])

def rail(p,r,t,c,n=64):
    turning(p,[(t*sin(i*tau/10),r+t*cos(i*tau/10)) for i in range(10)],c,n)

def disc(p,rows,c,n=40,solid=False):
    tube([p+Y*d for d,r in rows],[r for d,r in rows],c,n,solid)

def lug(p,r=.023,c=7):
    disc(p,[(-r*.84,.79*r),(-r*.59,r),(.003,r)],c,8)

def spoke(a):
    return P(sin(a),0,cos(a))

def safe():
    p=P(0,0,1.02)
    # Deep barrel, blind end, double gasket, cast feet and reinforced rails.
    disc(p,[(.52,.68),(.60,.69),(.64,.62)],11,64,True)
    turning(p,[(0,.521),(-.018,.557),(.004,.66),(.064,.694),(.487,.694),
               (.557,.653),(.557,.521)],3,72,True)
    for d in (.075,.472):
        turning(p,[(d-.036,.688),(d-.028,.711),(d+.032,.711),(d+.04,.687)],9)
    rail(p-Y*.016,.573,.022,7)
    rail(p+Y*.002,.661,.026,7)
    rail(p+Y*.062,.552,.022,11)
    for i in range(28):
        a=i*tau/28
        lug(p+spoke(a)*.622-Y*.016,.022,7 if i%2 else 9)
        if i%2==1:
            v=spoke(a)
            tube([p+v*.69+Y*.082,p+v*.69+Y*.47],.024,9,8)
    for side in (-1,1):
        base=P(.439*side,.29,0)
        beam(base-X*.105*side+Z*.51,base+X*side*.08+Z*.12,.236,.448,11,True,up=Y)
        box(base+Z*.08,(.45,.75,.12),9,True)
        for j in (-1,1):post(base+Y*j*.29+Z*.134,.048,.036,7,False,8)
        for h in (-.218,.218):
            beam(p+X*.56*side+Z*h+Y*.16,p+X*.69*side+Z*h-Y*.06,.07,.107,9)
            k=p+X*.688*side+Z*h-Y*.06
            post(k-.077*Z,.061,.154,7,False,20)
            for z in (-.07,.05):post(k+Z*z,.068,.02,11,False,20)
    # Enamel escutcheon and moulded sun above the door.
    for i in range(-5,6):
        v=spoke(i*.096)
        r=.772+.11*(1-abs(i)/6)+(.046 if i%2==0 else 0)
        tube([p+v*.68+Y*.105,p+v*.743+Y*.068,p+v*r+Y*.04],[.032,.044,.006],7 if i%2==0 else 9,9)
    disc(p+Z*.73,[(.013,.072),(.055,.099),(.144,.105)],11,32)
    rail(p+Z*.73,.072,.014,7,36)
    orb(p+Z*.73,(.058,.043,.058),15,18)
    # Turned catch behind the rolled plan.
    for z in (.11,-.14):box(p+Y*.28+Z*z,(.74,.45,.023),9,False)

def door():
    p=P(0,0,0)
    disc(p,[(-.14,.48),(-.129,.523),(-.075,.552),(-.023,.533),(.015,.50)],11,72,True)
    disc(p,[(-.151,.431),(-.146,.459),(-.135,.466)],2,64)
    for r,t,c in ((.506,.022,7),(.46,.012,9),(.41,.012,7),(.216,.016,9)):
        rail(p-Y*.148,r,t,c)
    for i in range(40):
        a=i*tau/40
        v=spoke(a); w=spoke(a+pi/2)
        tube([v*.423-Y*.153,v*(.451 if i%5==0 else .438)-Y*.153],.0053,7,6)
        if i%5: continue
        lug(v*.481-Y*.153,.016,7)
        length=.4 if i%10==0 else .33
        # Raised faceted compass points.
        tube([v*.141-Y*.163,v*.209-Y*.165,v*length-Y*.16],[.032,.055,.004],7,4)
        tube([v*.223-Y*.173,v*length-Y*.163],[.029,.005],9,4)
    for h in (-.218,.218):
        beam(P(-.687,-.066,h),P(-.42,-.12,h),.093,.068,7,False)
        for j in (-1,1):
            post(P(-.688,-.06,h+.089*j-.025),.059,.05,9,False,18)
    for s in (-1,1):
        rail(P(0,.02,0),.35+s*.073,.015,9,48)
    disc(P(0,.022,0),[(0,.138),(.041,.12)],7,32)

def helm():
    p=P(0,0,0)
    disc(p,[(-.052,.088),(-.033,.122),(.02,.128),(.112,.096)],9,40,True)
    rail(p,.317,.032,7)
    rail(p-Y*.027,.315,.009,9)
    for i in range(6):
        v=spoke(tau*i/6)
        tube([v*r for r in (.096,.124,.14,.245,.287,.319)],[.038,.04,.026,.019,.029,.026],7,12)
        lug(v*.318-Y*.028,.017,11)
    rail(p-Y*.052,.08,.014,7,32)
    orb(p-Y*.057,(.063,.029,.063),15,18)
    disc(p+X*.318,[(-.156,.033),(-.136,.046),(-.116,.036),(-.041,.025),(0,.03)],0,24)
    rail(p+X*.318-Y*.12,.033,.008,7,24)

def bolts():
    for h in (-.17,.17):
        tube([P(x,0,h) for x in (.31,.52,.613,.625)],[.039,.051,.051,.043],7,18,True)
        tube([P(.439,0,h),P(.473,0,h)],.06,9,18)
    tube([P(.445,0,-.18),P(.445,0,.18)],.025,11,12)

def plan():
    for i in range(2):
        p=P(0,.08*i,.071*i)
        tube([p+X*x for x in (-.28,-.276,.276,.28)],[.048,.055,.055,.046],10,24,True)
        for end in (-1,1):
            tube([p+X*.28*end,p+X*.305*end],[.042,.032],7,18)
        for x in (-.143,.143):
            tube([p+X*x,p+X*(x+.024)],.058,9,20)
    # Curled vellum lip, engraved scale, edging ferrules and tie.
    for j in range(18):
        x=(j-8.5)*.023
        length=.018 if j%4 else .034
        tube([P(x,-.056,-.014),P(x,-.057,-.014+length)],.0016,9,6)
    for side in (-1,1):
        for dx in (.162,.174,.229,.235):
            tube([P(dx*side,0,0),P((dx+.004)*side,0,0)],.056,7,26)
    tube([P(-.123,-.058,.02),P(0,-.073,-.102),P(.109,-.058,.02)],.012,12,8)
    disc(P(0,-.076,-.076),[(-.007,.052),(.015,.057)],7)
    rail(P(0,-.09,-.076),.037,.008,9,24)

def dial():
    p=P(0,0)
    disc(p,[(-.035,.104),(-.019,.136),(.037,.133),(.059,.11)],11,40,True)
    rail(p-Y*.03,.114,.012,7,40)
    for i in range(5):
        a=i*tau/5
        v=spoke(a)
        for j in range(i+1):
            u=spoke(a+(j-i*.5)*.182)
            disc(u*.085,[(-.044,.006),(-.038,.007),(-.028,.007)],10,10)
    disc(p,[(-.074,.036),(-.065,.053),(-.03,.058)],7,16)
    rail(p-Y*.072,.034,.007,9,24)

def wreck():
    # Splintered bulkhead, exposed ribs, hull and capstan base.
    for j in range(16):
        x=(j-7.5)*.262
        high=2.15+.35*sin(x*3)+R(-.34,.27)
        if x>1.1:high-=.29
        beam(P(x,.797,-.38),P(x+R(-.04,.04),.836+.047*x*x,high),.252,.135,0 if j%3 else 3,True,.072,up=X)
    for j in (-1,1):
        path=[P(j*(1.35+.66*sin(t*2.1)),.723-.98*t**2,1.86*t) for t in [i/14 for i in range(15)]]
        spar(path,.19,.18,1,True,Y)
        for p in path[2:-1:3]:lug(p-Y*.08,.037,11)
        p=P(j*1.19,.13,1.48)
        post(p-Z*.49,.076,.36,0,True,19)
        for a in (-.18,-.137):
            post(p+Z*a,.102,.038,9,False,28)
        post(p-Z*.114,.128,.031,7,False,32)
        lantern(p,.63)
        for k in range(7):
            t=k*tau/7
            tube([P(j*1.48,.48,.04),P(j*1.53+.16*cos(t),.34+.18*sin(t),.22),P(j*1.61+.28*cos(t),.25+.24*sin(t),R(.34,.77))],[.035,.051,.009],8,6)
    for j in range(10):
        box(P((j-4.5)*.31,.15,-.063),(.304,1.84,.129),0 if j%2 else 1,True)
    for side in (-1,1):
        beam(P(side*1.21,.17,-1.08),P(side*1.21,.17,1.47),.142,.149,3,True)
        beam(P(side*.59,.59,-1.12),P(side*.85,-.46,-.031),.117,.122,1,True)
        # Frayed hemp lashings and dowelled crossmembers where the deck has split.
        for h in (1.16,.31):
            for band in range(6):
                a=[i*tau/20 for i in range(21)]
                tube([P(side*1.21+.113*cos(t),.17+.112*sin(t),h+.016*band+.007*sin(t)) for t in a],.009,12,7)
        for i in range(3):
            x=side*(.81+i*.29)
            beam(P(x,-.51,-.046),P(x+side*.139,-1.11-.48*sin(i*2),-.18),.148,.098,1)
        for j in range(14):
            x=side*(.84+R(0,.52))
            y=R(-.57,-.17)
            post(P(x,y,.001),R(.012,.041),R(.031,.062),4,False,10)
    for z in (.56,1.42):
        beam(P(-1.66,.66,z-.16),P(1.86,.64,z+.24),.146,.132,3)
    # Three notched combination dials below the drum.
    box(P(0,-.077,.192),(1.24,.201,.34),3,True)
    for z in (.026,.346):box(P(0,-.185,z),(1.21,.037,.023),7,False)
    for x in (-.36,0,.36):
        tube([P(x,-.237,.373),P(x,-.26,.313)],[.036,.004],7,8)
    for x in (-.563,.563):
        for z in (.105,.264):lug(P(x,-.184,z),.028,7)

def rift():
    # Layered pressure dome. Follow a distorted ellipse, preserve the swim lane.
    def stone(pos,rx,ry,h,c,solid,phase):
        bands=[]
        for r,z in ((.77,0),(.94,.13),(1,.34),(.96,.69),(.78,.91),(.44,1)):
            ring=[]
            for j in range(22):
                a=j*tau/22
                k=r*(1+.067*sin(3*a+phase)+.039*sin(7*a+.28+z)+.075*cos(2*a-z))
                ring.append(pos+P(rx*(cos(a)*k+.079*z),ry*sin(a)*k,h*z+.046*sin(4*a+phase)+.04*k*cos(a)))
            bands.append(ring)
        sweep(bands,c,solid,True)
    # Concave undercut, exposed striations and a weathered saddle.
    for k in range(3):
        stone(P(.22*k,.02,4.24+.39*k),4.21-.28*k,4.33-.41*k,1.04-.09*k,4 if k==2 else 13,True,1+k*.36)
    for j in range(16):
        a=j*tau/16+pi/16
        center=P(sin(a)*3.15,cos(a)*3.29,0)
        bridge=abs(cos(a))>.83
        low=2.58 if bridge else -1.56
        for k in range(2 if bridge else 5):
            p=center+P(.14*sin(k*2+a),.08*cos(k),low+k*(.96 if bridge else 1.19))
            stone(p,1.25+R(0,.27),1.11+R(0,.22),1.67,13 if (k+j)%3 else 4,True,a)
        if not bridge:
            for k in range(4):
                p=center*1.38+P(R(-.6,.6),R(-.6,.6),-1.4)
                stone(p,R(.55,1.26),R(.51,1),R(1.2,3.4),4,False,a)
        for k in range(4):
            p=center*.817+P(R(-.14,.14),R(-.15,.15),4.67)
            tube([p,p-Z*.32,p-Z*R(.45,1.21)],[R(.113,.235),.113,.019],4,9,False,.12)
    # The fracture floor sinks into the shelf, including at the low end of
    # the accepted height range. Keep the entrance open below the sill.
    stone(P(0,.39,-3.27),3.92,4.32,3.015,13,True,2.4)
    for k in range(33):
        a=k*tau/33
        r=R(1.96,3.12)
        if abs(sin(a))<.53: continue
        p=P(r*sin(a),r*cos(a),-.67)
        stone(p,R(.28,.68),R(.33,.89),R(.5,1.33),4 if k%2 else 13,False,a)
    for side in (-1,1):
        # Shelves worn into the entry faces, with anemones and tube worms.
        for layer in range(7):
            p=P(side*(1.83+.18*cos(layer)), -2.78+.1*sin(layer*2),.07+layer*.29)
            stone(p,R(.56,.83),R(.68,.91),R(.28,.44),4 if layer%3==0 else 13,True,layer*.86)
            for clump in range(3):
                b=p+P(-side*R(.13,.44),-.42,.25)
                for q in range(4):
                    v=P(R(-.082,.082),R(-.085,.085),R(.069,.186))
                    tube([b,b+v*.71,b+v],[.016,.022,.012],8,7)
                    if q==1:orb(b+v,.016,15,9)
    # Feathered sugar kelp. Short new leaves bend over the holdfast.
    # The outer mature blades twist with the current and frame the lamp.
    # Reserve the two metres between them for the crew and their sightline.
    def blade(p,side,h,span,lean,drift,spin,angle,color):
        rings=[]
        for row in range(21):
            t=row/20
            arch=sin(t*pi)
            bend=(.5-.5*cos(t*pi))*.8+.2*t
            x=side*(lean*bend+.111*arch*sin(6.5*t+spin)+.09*arch)
            along=drift*bend+.153*arch*sin(4.5*t+spin)
            height=h*(t+.047*arch)+.07*arch*sin(6*t+angle)
            center=p+P(x,along,height)
            yaw=angle+.79*sin(t*5.6+spin)+t*.9
            width=span*(.075+(.38+.83*t)*max(0,arch)**.65)
            curl=.47*sin(9*t+spin)+.31*t
            across=P(cos(yaw),sin(yaw),.28*sin(6.1*t+spin))
            facing=P(-sin(yaw),cos(yaw),0)
            ring=[]
            for j in range(12):
                f=tau*j/12
                u=cos(f)
                edge=u*u
                ripple=.18*sin(t*28+spin+u*1.92)+.073*sin(t*38-u*2.04)
                w=u*width*(1+edge*ripple*.48)
                rib=.082+.117*max(0,1-abs(u)*2)
                camber=width*(edge*(curl+ripple)+rib*sin(f))
                ring.append(center+across*w+facing*camber)
            rings.append(ring)
        sweep(rings,color,False,True)
    for side in (-1,1):
        group=((-1.86,-4.04,1.45),(-2.31,-4.39,2.93),(-2.89,-3.99,2.14),
               (-3.51,-3.26,1.53),(-3.94,-2.61,1.78)) if side<0 else (
               (1.69,-4.2,1.17),(2.17,-4.05,2.12),(2.69,-4.36,2.74),
               (3.12,-4.11,1.65),(3.67,-3.15,2.08))
        for k,(x,y,h) in enumerate(group):
            p=P(x,y,-.61)
            for i in range(4):
                a=i*2.4+k*.74
                r=(.65,1,.48,.84)[i]
                leaf=p+P(.127*cos(a),.115*sin(a),-.07)
                lean=.086+.41*cos(a)
                if abs(x)<1.92:lean=max(.14,lean)
                blade(leaf,side,.64+h*r,R(.085,.164),lean,.51*sin(a)-.055,a,side*R(-.96,.96),6 if i%3 else 8)
            if k%2:
                # Pairs of little floats on a slender waving stipe.
                trail=[p+P(.09*sin(i*.63+k),-.21+.105*cos(i*.46),i*.161) for i in range(14)]
                tube(trail,[.019-.00068*j for j in range(14)],8,8)
                for j in (6,8,9,11,13):
                    tip=trail[j]+P((1 if j%2 else -1)*.068,0,.081)
                    tube([trail[j],tip],.009,8,7)
                    orb(tip,.039,6,10)
            # A fan of worn fragments breaks up the root/sediment line.
            for chip in range(3):
                q=p+P(R(-.22,.25),-.12-chip*.16,.18)
                stone(q,.32-chip*.059,.35-chip*.071,.61-chip*.061,13,False,side*k+chip*.92)
        for k in range(6):
            p=P(side*(1.96+.122*k),-3.86+.16*sin(k),-.45)
            for i in range(3):
                d=P(.13*sin(i*5+k),.12*cos(i+k),R(.13,.32))
                tube([p,p+Z*.59,p+Z*.63+d,p+Z*.81+d],[.038,.035,.025,.012],5,7)
                orb(p+Z*.81+d,.031,15,8)
    lantern(P(-.97,-3.63,1.89),.88)
    tube([P(-.97,-3.63,2.13),P(-1.13,-3.65,2.99)],.021,9,10)

def register():
    # Brass tally board with three vertical slots, pins are placed by the world seed.
    for i in range(7):
        box(P(0,0,i*.112), (1.37,.095,.11),1 if i%2 else 0,True)
    for x in (-.68,-.225,.225,.68):
        box(P(x,-.051,.337),(.041,.046,.787),9,False)
        for z in (0,.672):lug(P(x,-.081,z),.019,7)
    for z in (-.047,.722):box(P(0,-.063,z),(1.43,.042,.034),7,False)
    for j in range(2):
        x=(2*j-1)*.491
        tube([P(x,0,.72),P(x,0,1.58)],.024,12,10)
    lantern(P(0,-.036,.955),.61)
    for r,z,h,c in ((.079,.745,.046,7),(.052,.788,.035,9),(.122,.819,.018,7)):
        post(P(0,-.036,z),r,h,c,False,26)
    tube([P(0,-.036,1.086),P(0,-.036,1.57)],.017,9,9)
    for side in (-1,1):
        # Fluted hook plates through the top rail.
        for z in (.7,.744,.774):
            post(P(side*.49,0,z),.061,.022,7,False,22)
        beam(P(side*.691,0,.736),P(side*.487,0,.951),.043,.046,9)
    for j in range(3):
        for i in range(5):
            rail(P((j-1)*.45,-.052,.09+i*.122),.051,.004,9,24)

def tally():
    disc(P(0,0),[(-.034,.037),(-.022,.054),(0,.061)],7,22,True)
    disc(P(0,0),[(-.048,.022),(-.028,.026)],15,16)

def build_vault():
    # The separate parts use one shared shading contract and one pivot per mechanism.
    # Authoring file opens on the assembled mechanism; exports have zero origins.
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    poses=[('Drum',safe,P(0,0)),('Hatch',door,P(0,0,1.02)),('Wheel',helm,P(0,-.258,1.02)),
        ('Lock',bolts,P(0,-.017,1.02)),('Scroll',plan,P(0,.13,.96)),
        ('Dial',dial,P(0,-.214,.187)),('Ribs',wreck,P(0,0)),('Tally',register,P(0,-.53,3.0)),
        ('Stud',tally,P(0,-.59,3.09)),('Grotto',rift,P(0,-1.57,0))]
    for name,fn,offset in poses:
        random.seed('saltglass-'+name)
        lanterns.clear()
        if name not in ('Grotto','Tally'):lanterns.extend([(-1.19,.13,1.48,.72),(1.19,.13,1.48,.72)])
        export('MarineVault'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            if name in ('Dial','Stud'):
                points=([P(x,-.214,.187) for x in (-.36,.36)] if name=='Dial' else
                    [P((i-1)*.45,-.59,3.09+j*.122) for i,n in enumerate((3,2,4)) for j in range(n) if (i,j)!=(1,0)])
                for loc in points:
                    child=ob.copy()
                    bpy.context.collection.objects.link(child)
                    child.location=loc
            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(not any(math.isnan(v) for v in vert.co) for vert in m.vertices)
    # Keep the editable assembly outside Unity. Link the project's original trim
    # sheets instead of storing another copy of the fleet atlas in the blend.
    scene_path=Path(__file__).resolve().with_name('Tidevault.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,scene_path.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    destination=Path(os.environ.get('BTS_HAVEN_SOURCE',scene_path.parent)).resolve()
    destination.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(destination/scene_path.name),compress=True,relative_remap=False)
