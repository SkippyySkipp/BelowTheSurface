"""Moving fittings for the shared boat rig. Blender 5.3, run from the repo root.

All pivot points are at the origin. Blender +Y faces the helmsman. The
installed mechanical stops, spindle and stanchion use prefab units.
"""
import bpy,sys,random,shutil,math
from math import sin,cos,pi,tau
from pathlib import Path
from importlib.util import module_from_spec,spec_from_file_location
from collections import defaultdict

here=Path(__file__).resolve().parent
root=here.parents[1]
out=root/'Assets/BelowTheSurface/Resources/Fleet'
tmp=root/'Library/Tidefin'
tmp.mkdir(parents=True,exist_ok=True)
for k in ('Color','Normal'):
    t='Tidefin_'+k+'.png'
    shutil.copyfile(root/'Assets/BelowTheSurface/Models/Boats/Tidefin'/t,tmp/t)
sys.dont_write_bytecode=True
sys.path.insert(0,str(here))
spec=spec_from_file_location('loft',here.parent/'Tidefin/build.py')
b=module_from_spec(spec)
spec.loader.exec_module(b)
from finish import finish,studio_finish
studio_finish(b)
b.body.name='FleetLacquer'
X,Y,Z,V=b.X,b.Y,b.Z,b.V
O=V((0,0,0))
iron,steel,bronze,gold,cream,red,aqua,ink,glow,bark,amber,edge,tin,sea,night,orange=range(16)
def p(x,y,z):return V((x,y,z))
def axis(a):return cos(a)*X+sin(a)*Z
def drum(origin,direction,profile,surface,n=None):
    b.tube([origin+direction*z for z,r in profile],[r for z,r in profile],surface,n or turns)
def disc(origin,d,r,length,c,n=None):
    b.collar(origin,d,r,c,length,n or turns)
def hoop(origin,R,w,c):
    slices=[64,36,22][lod]
    b.tube([origin+axis(i*tau/slices)*R for i in range(slices+1)],w,c,[12,8,6][lod],Y)
def block(at,width,depth,height,c,ch=.009):
    b.beam(at-X*width*.5,at+X*width*.5,depth,height,c,ch)
def screw(origin,d,r):
    disc(origin,d,r,r*.69,gold,8)
    if not lod:
        tangent=d.orthogonal().normalized()
        b.rod(origin-tangent*r*.59+d*r*.352,origin+tangent*r*.59+d*r*.352,r*.091,bronze,5)

def wheel(style):
    # Turned ash, forged steel or split swept spokes with an inlaid rim.
    spokes=[8,6,6][style]
    band=['oak',night,aqua][style]
    trim=[gold,steel,gold][style]
    hoop(O,.247,.023,band)
    hoop(O,.224,.006,trim)
    if lod<2:
        hoop(Y*.021,.25,.0037,trim)
        hoop(-Y*.021,.25,.0037,trim)
    drum(O,Y,[(-.076,.052),(-.049,.079),(-.024,.087),(.027,.087),(.054,.069)],aqua,turns*2)
    drum(O,Y,[(.042,.072),(.051,.079),(.064,.074),(.072,.059)],trim,turns*2)
    disc(Y*.072,Y,.055,.01,night)
    for i in range(spokes):
        a=i*tau/spokes+(pi*.5 if spokes==6 else 0)
        radial,across=axis(a),axis(a+pi*.5)
        if style==0:
            drum(O,radial,[(.064,.019),(.094,.021),(.108,.016),(.119,.02),(.154,.011),(.185,.013),(.212,.019),(.242,.017)],'honey')
        elif style==1:
            b.beam(radial*.071,radial*.237,.043,.024,steel,.005,Y)
            if lod<2:b.beam(radial*.091+Y*.012,radial*.213+Y*.012,.022,.006,aqua,.002,Y)
        else:
            for s in (-1,1):
                path=[axis(a+s*.2*i/5)*(.063+.034*i)+Y*.017*sin(pi*i/5) for i in range(6)]
                b.tube(path,[.016,.012,.009,.008,.009,.012],trim if s>0 else aqua,turns,Y)
        disc(radial*.211,radial,.024,.025,trim)
        disc(radial*.274,radial,.024,.023,trim)
        drum(O,radial,[(.274,.018),(.295,.015),(.32,.021),(.342,.022),(.354,.016),(.358,.01)],'dark' if style==0 else night)
        disc(radial*.353,radial,.015,.009,trim)
        if lod<2:
            for k in range(4):
                disc(radial*(.301+.009*k),radial,.0205+.002*sin(k*.91),.003,'rope' if not style else bronze)
            screw(radial*.066+Y*.067,Y,.006)
            for side in (-1,1):
                disc(axis(a+side*.092)*.246,axis(a+side*.092+pi*.5),.024,.008,trim)
    # A relief compass rose and knurled axle nut, with a pale top index.
    for i in range(8 if lod<2 else 4):
        d=axis(i*pi/(4 if lod<2 else 2))
        drum(Y*.081,d,[(.006,.008),(.024,.006),(.05 if i%2==0 else .037,.001)],trim,5)
    disc(Y*.087,Y,.013,.024,bronze,6)
    disc(Z*.321,Z,.024,.049,cream)
    disc(Z*.351,Z,.019,.006,red)

def post(style):
    trim=gold if style!=1 else steel
    band=['oak',aqua,night][style]
    drum(O,Z,[(0,.163),(.02,.18),(.041,.172),(.06,.129),(.105,.116),(.128,.088)],trim)
    drum(O,Z,[(.067,.103),(.19,.101),(.233,.082),(.704,.072),(.812,.099),(.902,.098)],band)
    for h,r in ((.167,.107),(.227,.091),(.683,.084),(.776,.104)):
        disc(Z*h,Z,r,.018,trim)
    for side in (-1,1):
        b.tube([X*side*x+Z*z for x,z in ((.153,.028),(.152,.095),(.085,.26),(.065,.45),(.089,.759),(.111,.84))],
               [.023,.021,.018,.012,.016,.023],bronze,turns)
    centre=Z*.91
    drum(centre,Y,[(-.14,.077),(-.118,.104),(.059,.105),(.102,.087),(.127,.061),(.184,.04)],band,turns*2)
    for y,r in ((-.107,.109),(.065,.112),(.113,.078),(.157,.053)):
        disc(centre+Y*y,Y,r,.017,trim)
    if lod<2:
        for i in range(8):
            d=X*cos(i*pi/4)+Y*sin(i*pi/4)
            screw(d*.146+Z*.039,Z,.012)
        for i in range(16):
            d=axis(i*pi/8)
            b.rod(centre+d*.103+Y*.025,centre+d*.103-Y*.075,.008,bronze,6)

def sweep(royal,wide):
    # The grip length alone changes with the station spacing.
    inside=1.361 if wide else .715
    far=1.95 if wide else 1.68
    trim=gold if royal else bronze
    drum(O,X,[(-inside-.109,.021),(-inside-.085,.024),(-.17,.033),(-.04,.036),(.177,.036),(.56,.032),(.95,.027)],'cedar')
    drum(O,X,[(-inside-.103,.024),(-inside-.089,.031),(-inside+.067,.03),(-inside+.088,.026)],'dark')
    for t in (-inside-.087,-inside+.073,-.118,.12,.67):
        disc(t*X,X,.037 if t>-.2 else .032,.015,trim)
    disc(O,X,.043,.168,night)
    if lod<2:
        for i in range(7):disc((-inside-.053+i*.017)*X,X,.031,.014,'rope')
    base=.735
    def blade(t):return base+(far-base)*t
    rows=[(0,.058,.053),(.09,.105,.047),(.267,.195,.037),(.65,.247,.032),(.913,.244,.027),(.977,.208,.023),(1,.146,.018)]
    b.sweep([[p(blade(t),y,z) for y,z in b.border(w,h,.006)] for t,w,h in rows],'oak',.53)
    for s in (-1,1):
        b.tube([p(blade(t),s*(w*.5-.004),0) for t,w,h in rows],.007,trim if royal else 'honey',turns)
        b.tube([p(blade(t),0,s*h*.49) for t,w,h in rows[:-1]],[.016,.019,.016,.009,.005,.002],trim if royal else 'honey',turns)
    for t,w,c in ((.71,.087,aqua),(.79,.016,trim),(.856,.04,cream)):
        block(X*blade(t),w,.25,.039,c,.006)
    if royal and lod<2:
        for s in (-1,1):
            for i in (-1,0,1):
                q=p(blade(.472),i*.031,s*.021)
                b.rod(q,q+X*(.097-.029*abs(i))+Y*(i*.029),.008,gold,7)

def lock():
    block(-Z*.118,.132,.176,.059,bronze,.017)
    block(-Z*.08,.145,.178,.023,gold)
    for s in (-1,1):
        q=Y*(s*.071)
        b.rod(q-Z*.082,q+Z*.038,.015,bronze,turns)
        disc(q+Z*.042,Z,.021,.017,gold)
        screw(q+X*.04-Z*.065,Z,.008)
    disc(-Z*.052,Z,.062,.031,steel)

def socket(x,blue):
    q=X*x
    block(q,.161,.12,.208,bronze,.016)
    block(q+Y*.057,.143,.026,.193,gold)
    block(q+Y*.069,.126,.018,.177,night)
    for s in (-1,1):
        for v in (-1,1):screw(q+p(.053*s,.079,.073*v),Y,.006)
        block(q+p(.043*s,.086,-.014),.014,.066,.067,steel,.005)
    disc(q+p(0,.082,.051),Y,.023,.017,gold)
    disc(q+p(0,.092,.051),Y,.017,.009,night)
    if lod<2:
        for j in range(-3,4):
            r=q+p(j*.009,.08,-.073+(.004*sin(j*1.2) if blue else 0))
            disc(r,Y,.005,.009,aqua if blue else edge,6)

def panel():
    block(-Z*.641,.421,.263,.051,bronze,.015)
    block(-Z*.375,.132,.125,.512,aqua,.016)
    for s in (-1,1):
        b.tube([p(s*x,-.025,z) for x,z in ((.164,-.629),(.154,-.564),(.067,-.387),(.067,-.245),(.126,-.127))],.019,gold,turns)
    for z in (-.594,-.541,-.213):block(Z*z,.165,.146,.026,bronze)
    block(-Y*.065,.436,.154,.286,aqua,.036)
    block(-Y*.013,.454,.071,.258,gold,.024)
    block(-Y*.007,.435,.073,.239,'dark',.022)
    for s in (-1,1):socket(s*.105,s==1)

def rocker():
    disc(O,X,.021,.092,steel)
    drum(O,Y,[(0,.016),(.042,.012),(.063,.016)],gold)
    block(.061*Y,.071,.031,.038,aqua,.011)
    block(.078*Y,.053,.008,.017,cream,.003)

def bearing():
    # A cantilevered roller bearing. The inboard face is open for the
    # rotating crank. The cast shoe straddles the drum at table height.
    block(p(.05,0,-.124),.312,.363,.024,bronze,.005)
    for side in (-1,1):
        q=p(.154,0,0)
        b.beam(q+Y*(side*.137)-Z*.119,q+Y*(side*.036),.063,.045,aqua,.009,X)
        block(p(.073,side*.144,-.097),.246,.04,.035,gold,.008)
        for x in (-.021,.147):screw(p(x,side*.144,-.076),Z,.011)
    drum(O,X,[(.078,.034),(.134,.034),(.136,.062),(.163,.068),(.194,.061),(.204,.042)],aqua)
    disc(X*.175,X,.069,.01,gold)
    disc(X*.202,X,.043,.012,bronze)
    disc(X*.214,X,.024,.018,gold,8)
    screw(X*.227,X,.011)

def fairlead():
    # The rope rises at x=.229 and turns back onto the drum at z=.204.
    # Leave a rounded channel between two flanges around that quarter circle.
    q=p(.105,-.117,.081)
    drum(q,Y,[(-.051,.09),(-.046,.116),(-.034,.12),(-.027,.108),(-.018,.101),
              (.018,.101),(.027,.108),(.034,.12),(.046,.116),(.051,.09)],bronze,turns*2)
    for s in (-1,1):
        disc(q+Y*(s*.045),Y,.091,.02,aqua)
        disc(q+Y*(s*.051),Y,.056,.018,gold)
        end=q+Y*(s*.061)
        b.beam(end,p(.16,-.106+s*.055,-.089),.028,.036,steel,.006,Y)
        disc(end,Y,.028,.031,gold,8)
        screw(end+Y*(s*.016),Y*s,.013)

def knee():
    # On the lighter skiffs a twin swept bracket carries the shoe to the
    # inside of the sheer plank, clear of the central walking space.
    block(p(.035,0,-.154),.298,.363,.042,'oak',.009)
    for s in (-1,1):
        q=p(.005,s*.125,-.165)
        block(q,.247,.044,.044,gold,.006)
        b.tube([q+p(x,0,z) for x,z in ((-.079,0),(-.03,-.051),(.046,-.123),(.102,-.144))],
               [.018,.014,.022,.026],bronze,turns)
        disc(q+p(.109,0,-.143),X,.048,.035,aqua)
        screw(q+p(.086,0,-.143),-X,.017)

jobs={}
for j,n in enumerate(('Pilot','Sounding','Comet')):
    jobs[n+'Wheel']=lambda j=j:wheel(j)
    jobs[n+'Post']=lambda j=j:post(j)
for i,name in enumerate(('Tide','Crown')):
    for wide in (False,True):
        jobs[name+('Long' if wide else '')+'Sweep']=lambda i=i,wide=wide:sweep(i,wide)
jobs.update(Thole=lock,Panel=panel,BowSwitch=lambda:socket(0,False),Rocker=rocker,
            DrumBearing=bearing,RailKnee=knee,Fairlead=fairlead)
obs=[]
for lod in range(3):
    b.lod=lod
    turns=(14,9,6)[lod]
    for k,fn in jobs.items():
        b.parts=defaultdict(b.Batch)
        b.group(k)
        random.seed(107)
        fn()
        ob=b.parts[k].finish(k+'_LOD'+str(lod),b.craft if not lod else b.low,b.body)
        finish([ob],lod)
        assert min(f.area for f in ob.data.polygons)>1e-10,k
        obs.append(ob)
        print(ob.name,len(ob.data.loop_triangles),ob.dimensions[:],flush=True)
for ob in obs:ob.select_set(True)
bpy.context.view_layer.objects.active=obs[0]
bpy.ops.export_scene.fbx(filepath=str(out/'HelmRig.fbx'),use_selection=True,apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL',use_space_transform=True,bake_space_transform=True,
    axis_forward='-Z',axis_up='Y',object_types={'MESH'},mesh_smooth_type='OFF',
    use_triangles=True,bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
b.low.hide_viewport=b.low.hide_render=True
for i,ob in enumerate(obs):
    ob.select_set(False)
    if i<6:ob.location=p(1.21*(i//2),.209 if i%2==0 else 0,.91 if i%2==0 else 0)
    elif i<10:ob.location=p(.75,1.6+.38*(i-6),.41)
    else:ob.location=p((i-10)*.67,3.54,.67)
bpy.ops.wm.save_as_mainfile(filepath=str(here/'HelmRig.blend'),compress=True)
