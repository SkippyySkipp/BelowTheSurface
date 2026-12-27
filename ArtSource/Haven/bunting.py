"""Salt-worn folding shade with reef ties and a porous shelter crib."""
from soundings import *
from veranda import spar

def shade():
    for side in (-1,1):
        foot=P(side*1.161,0,0)
        tube([foot+Z*z for z in (-.442,.093,.219,1.742,1.931)],[.085,.134,.082,.057,.063],9,18,True)
        for z in (.161,1.52,1.716,1.885):ring(foot+Z*z,.087,.019,7,24)
        orb(foot+Z*1.941,(.07,.07,.106),15,16)
        for j in range(5):
            p=foot+Z*(.43+.079*j)
            tube([p,p+Z*.035],.081,10 if j%2 else 2,14)
        q=foot-X*side*.202-Y*.476
        tube([q,foot+Z*.569,foot-Y*.27+Z*1.395,foot-Y*.837+Z*1.431],.04,7,12,True)
        for j in range(3):
            p=foot+Z*(.127*j+.433)
            tube([p+X*.098*side-Y*.12,p+X*.116*side-Y*.24],.027,6,12)
    def pt(t,u):
        return P(t*1.141,u*1.319+.13,1.62+.287*u-.289*(1-t*t)*(.51+.42*u)+.111*sin(2.41*t+u*2))
    for k in range(7):
        l=k/3.5-1
        mesh=[]
        for i in range(21):
            u=i*.1-1
            strip=[pt(l+j/28,u) for j in range(9)]
            mesh.append(strip+[v-Z*.022 for v in strip[::-1]])
        sweep(mesh,6 if k in (0,3,6) else 10,True)
        tube([pt(l,i*.1-1)+Z*.009 for i in range(21)],.016,9,10)
        for i in range(13):
            p=pt(l,i*.147-.924)
            tube([p-X*.048+Z*.019,p+X*.048+Z*.026],.008,7,8)
    for side in (-1,1):
        tube([pt(i*.05-1,side) for i in range(41)],.033,2,14)
        tube([pt(side,i*.1-1) for i in range(21)],.026,10,14)
        rope=[pt(side,-1),P(side*1.22,-1.213,1.091),P(side*1.18,-1.473,.116)]
        tube(rope,.021,9,10)
        orb(rope[-1],(.227,.214,.193),4,17)
        for i in range(9):
            p=rope[1].lerp(rope[2],.041*i)
            ring(p,.027,.007,10,14)

def crib():
    # Two sizes of stacked ceramic refuges with a continuous open bore.
    for k in range(3):
        for j in range(4-k):
            r=.289+.016*sin(j*2.748+k)
            ctr=P((j-(3-k)/2)*.619,.086*cos(k+j),.298+k*.526)
            rows=[]
            for i in range(41):
                a=tau*(i%40)/40
                v=X*cos(a)+Z*sin(a)
                rows.append([ctr+Y*y+v*(r*size+.008*cos(a*7+k)) for y,size in
                             ((-.423,.95),(-.386,1),(.334,.984),(.411,1),(.442,.917),(.416,.817),(.156,.804),(-.372,.837),(-.428,.856))])
            sweep(rows,10 if k%2 else 6,True)
            rail(ctr-Y*.413,r*.968,.023,9,35)
            for i in range(5):
                p=ctr+spoke(tau*i/5)*r
                orb(p-Y*.42,(.019,.034,.024),7,11)
    for side in (-1,1):
        p=X*1.093*side
        for j in range(12):
            v=direction(j,12)
            orb(p+.358*v,(.193,.141,.129),4,12)

def tether():
    # Weathered picket with a sleeve and twin strand lanyard, stretched to the bed at runtime.
    for side in (-1,1):
        x=side*1.16
        for shoulder in (0,-1.47):
            p=P(x,shoulder)
            r=.036 if shoulder else .062
            tube([p+Z*z for z in (-.093,.005,.069,.136,.863,.939,.999)],[r*1.6,r*1.8,r*1.44,r,r,r*1.28,r],9,16,True)
            for i in range(6):
                ring(p+Z*(.11+.143*i),r*1.131,.009,7 if i!=4 else 10,13)
            for j in range(4):
                q=p+direction(j,4)*.129
                orb(q,(.137,.121,.079),4,14)
        tube([P(x,0,.064),P(x,-.68,.386),P(x,-1.47,.824)],.024,9,12,True)
        tube([P(x,0,.628),P(x,-.68,.343),P(x,-1.47,.08)],.019,9,12)

def build_bunting():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Shade',shade,P(0,0)),('Crib',crib,P(3,0)),('Tether',tether,P(-3,0))]:
        random.seed('bunting-'+name)
        lanterns.clear()
        export('MarineBunting'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Bunting.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
