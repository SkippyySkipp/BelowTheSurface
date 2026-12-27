"""Salt lice, the keel limpet and a mason crab with a midden of worn shells.
+Y along the carapace. Suction cup and belly contact at z=0. Blender metres."""
from soundings import *

def shield(kind):
    w,d,h=[(.057,.117,.049),(.29,.534,.218),(.219,.25,.181)][kind]
    color=[8,2,9][kind]
    chitin=[10,8,6][kind]
    def profile(t):
        return max(.018,1-t*t)**.52*(1+.13*t+.071*sin(pi*3*t+kind))
    def shape(t,a):
        f=profile(t)
        return P(w*cos(a)*f,d*t,h*(.85+.74*f*sin(a))+.013*h*cos(t*21))
    rings=[[shape(t/20,a*tau/32) for a in range(32)] for t in range(-20,21)]
    sweep(rings,color,True,True)
    # Each overlapping scute has a curled lip that casts a narrow shadow beneath it.
    count=[8,6,4][kind]
    for i in range(count):
        t=.76-i*1.57/count
        rows=[]
        for offset,r in [(0,.96),(-.025,1.02),(-.081,1.046),(-.143,1.111),(-.165,1.082),(-.178,.97)]:
            verts=[]
            for j in range(25):
                a=j*pi/24
                y=t+offset*9/count+.089*cos(2*a)
                p=shape(max(-.989,y),a)
                p.x*=r
                p.z=p.z*r+h*.023*cos(8*a)
                verts.append(p)
            rows.append(verts)
        sweep(rows,chitin if i%4==0 else color,False)
        tube(rows[3],h*.036,7 if kind==2 else 10,7)
        for k in (3,6,18,21):
            p=rows[2][k]
            orb(p,(h*.081,h*.091,h*.071),7 if kind==2 else 6,8)
        for j in (3,12,21):
            tip=rows[3][j]
            tube([tip,tip+P(0,-.074*d,h*.115),tip+P(0,-.191*d,h*.137)],
                 [.093*h,.071*h,.008*h],chitin,9)
    for side in (-1,1):
        stalk=P(side*w*.46,.78*d,1.11*h)
        q=P(side*w*.64,d*.98,h*(1.471 if kind==2 else 1.09))
        tube([stalk,stalk.lerp(q,.61),q],[.27*h,.184*h,.21*h],color,14,True)
        orb(q,(.243*h,.214*h,.253*h),7,16)
        orb(q+Y*.13*h,(.197*h,.168*h,.19*h),11,17)
        orb(q+P(-side*.054*h,.288*h,.061*h),h*.061,15,9)
        for i in (0,1):
            p=P(side*w*.201,d*.91,h*(.74-i*.31))
            tube([p,p+P(w*side*.25,d*.191,h*.22),p+P(w*side*.34,d*.24,h*.25),
                  p+P(w*side*(.63+.4*i),d*(.4-.23*i),h*.63),p+P(w*side*(.97+.4*i),d*(.51-.34*i),h*.47)],
                  [h*.072,h*.061,h*.043,h*.028,h*.011],chitin,9)
        if kind==1:
            # Pressure vents run the length of the animal's flank.
            for j in range(7):
                t=(j-3)*.207
                p=shape(t,0 if side>0 else pi)
                tube([p+P(0,-.042,.048),p+P(.017*side,0,0),p+P(0,-.009,-.068)],
                     [.018,.027,.013],11,11)
                orb(p+P(.032*side,.012,.017),(.007,.008,.027),15,8)
    if kind==1:
        for r in (.186,.203,.237):
            pts=[P(r*cos(tau*k/36),r*1.83*sin(tau*k/36),.012) for k in range(37)]
            tube(pts,.012,9,9)
    if kind==2:
        # Glued fragments of blue pottery pattern the armour.
        for i in range(38):
            p=shape(R(-.54,.54),R(.39,2.67))
            orb(p+Z*R(.022,.033),(R(.014,.04),.029,.016),[2,10,7][i%3],9)

def limb():
    # One outward facing leg. Five plates, hook, suction lip and sensor pit.
    a=P(0,0,.0)
    b=P(.104,.024,.056)
    c=P(.214,.041,.029)
    d=P(.289,.035,-.111)
    for j,(u,v) in enumerate(((a,b),(b,c),(c,d))):
        r=[.046,.038,.029][j]
        path=[u.lerp(v,t) for t in (0,.13,.26,.63,.91,1)]
        tube(path,[r*x for x in (.63,.89,1,.94,.69,.47)],8 if j==0 else 9,12,True)
        orb(v,r*.69,2,12)
        tube([path[3],path[4]],[.95*r,.77*r],7,11)
        for k in (1,3):
            p=path[k]
            tube([p,p+P(-.017,-.011,.048),p+P(-.043,-.021,.066)],[r*.29,r*.24,r*.032],10,7)
    tube([d,d+P(.02,0,-.024),d+P(.008,0,-.042),d+P(-.021,0,-.049)],[.023,.018,.014,.005],11,11)
    p=d-Z*.045
    ring(p,.034,.008,6,17)
    tube([p,p+Z*.029],[.031,.019],10,13)
    for i in range(5):orb(b+P(i*.014,-.021,.028),.0048,6,7)

def tongs():
    # Saddled carrying pincers. Two contact teeth at the midpoint.
    path=[P(.079,.011,.0),P(.156,.116,.083),P(.135,.179,.113),P(.057,.253,.086),P(.005,.281,.057)]
    tube(path,[.046,.054,.067,.047,.016],6,22,True)
    p=path[2]
    tube([p,p+P(-.052,.031,-.051),p+P(-.115,.066,-.101)],[.043,.038,.01],9,15)
    for i in range(6):
        a=path[1].lerp(path[2],i*.19)
        orb(a+Z*.052,.013,10,9)
    for i in range(4):
        a=path[2].lerp(path[4],.24+.163*i)
        tube([a-Z*.019,a-Z*.057],[.014,.005],10,9)

def midden():
    # Six embedded ribs and an open roof. A row of perforated whelks marks the entrance.
    rim=[]
    for j in range(21):
        a=-pi*.35+pi*1.69*j/20
        r=R(.56,.71)
        p=P(cos(a)*r,sin(a)*r)
        h=R(.169,.36)
        tube([p-Z*.132,p,p+Z*h*.78,p+Z*h],[.213,.235,.184,.072],4,13,True,.084)
        rim.append(p+Z*h)
        for i in range(2):
            q=p+P(R(-.21,.21),R(-.21,.21),R(.047,.117))
            orb(q,(.149,.089,.135),[8,4,9][(i+j)%3],10)
    tube(rim,.018,9,9)
    for k in range(9):
        p=rim[5+k]
        tube([p,p+Z*.13,p*.86+Z*.246,p*.52+Z*.319],[.049,.041,.032,.009],10,12)
    for j in range(12):
        p=P(R(-.51,.51),R(-.792,-.514),.063)
        points=[]
        for k in range(22):
            t=k/21
            points.append(p+P(.063*(1-t)*cos(t*tau*2.1),.063*(1-t)*sin(t*tau*2.1),t*.084))
        tube(points,[.046-.04*k/21 for k in range(22)],7 if j%4==0 else 10,8)

def build_moult():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Louse',lambda:shield(0),P(-.53,0)),('Limpet',lambda:shield(1),P(0,0)),('Mason',lambda:shield(2),P(.72,0)),('Leg',limb,P(.53,.53,.17)),('Pincer',tongs,P(.7,.32,.11)),('Nest',midden,P(2,0))]:
        random.seed('moult-'+name)
        lanterns.clear()
        export('MarineMoult'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Moult.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
