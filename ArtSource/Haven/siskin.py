"""Carriage company. Costume and hand props register to the Stillwater glove
pads, shoulder hoses and pressure helmet. Scale in metres."""
from soundings import *
from veranda import spar
from cirrus import oval

def guide():
    # Free edge of a pilot chart held below the fingertips, with scored creases,
    # red bathymetry, a dotted course, pin holes and a rose.
    def leaf(t,u,dk=0):
        return P(.269*t,-.504-.075*u-.022*cos(t*3*pi)-.033*cos(t*pi)-dk,1.006-.311*u+.032*sin(t*3.1+u))
    for i in range(48):
        t=i/24-1
        rings=[]
        for j in range(10):
            u=j/9
            rings.append([leaf(t,u,.0),leaf(t+1/24,u,.0),leaf(t+1/24,u,-.006),leaf(t,u,-.006)])
        sweep(rings,10,True)
    for u in (.065,.934):
        tube([leaf(j/24-1,u,.002) for j in range(49)],.004,7,8)
    for s in (-1,1):
        tube([leaf(.946*s,j/14,.002) for j in range(15)],.004,7,8)
    for i in range(3):
        tube([leaf((j/42-.5)*1.72,.29+.054*i+.068*sin(j*.38)+.042*cos(j*.7),.004) for j in range(43)],.0031,2,7)
    for k in range(14):
        t=.112*k-.72
        orb(leaf(t,.686+.106*sin(t*pi),.003),.007,1,7)
    q=leaf(.513,.562,.012)
    disc(q,[(-.014,.049),(-.011,.06),(.011,.061)],7,25)
    disc(q,[(-.018,.047),(-.014,.049)],2,24)
    for i in range(8):
        a=tau*i/8
        tube([q-Y*.021,q-Y*.021+spoke(a)*(.042 if i%2==0 else .026)],[.009,.001],7,9)
    # Stitched peak of a salt-stained navigator's cap.
    oval(Z*1.93,[(0,.308),(.083,.297),(.128,.219),(.163,.09)],6,.96,32)
    ring(Z*1.946,.307,.012,7,37)
    path=[P(.34*sin(i*pi/38),-.392*cos(i*pi/38),1.91+.042*(1-cos(i*pi/38))) for i in range(-17,18)]
    spar(path,.103,.016,2,True)
    tube([q-Y*.04 for q in path],.005,7,9)

def cook():
    # A steaming cloche balanced on a beaded serving plate.
    p=P(0,-.486,1.115)
    oval(p,[(-.021,.199),(-.014,.228),(-.002,.292),(.017,.299),(.027,.288)],10,.837,53)
    for z,r in ((.016,.298),(.04,.237),(.197,.063)):
        tube([p+P(r*cos(i*tau/43),.839*r*sin(i*tau/43),z) for i in range(44)],.009,7,8)
    oval(p,[(.032+.17*sin(i*pi/30),.238*cos(i*pi/30)) for i in range(15)],7,.833,39,False)
    oval(p,[(.194,.047),(.21,.052),(.229,.024),(.244,.043),(.261,.037)],1,1,19)
    # Pleated toque with eighteen gathered folds and a leaning crown.
    rows=[]
    for z,r in ((1.922,.276),(1.972,.27),(2.032,.26),(2.072,.293),(2.114,.307),
                (2.153,.301),(2.194,.248),(2.224,.142),(2.232,.033)):
        row=[]
        for j in range(108):
            a=j*tau/108
            w=r*(1+.048*cos(18*a+.72*z)+.026*sin(5*a))
            row.append(P(w*cos(a)+(z-2)*.164,w*.949*sin(a),z+.01*sin(a*2+z)))
        rows.append(row)
    sweep(rows,10,True)
    oval(Z*1.933,[(0,.289),(.007,.294),(.071,.282),(.077,.277)],10,.975,36)
    ring(Z*1.953,.29,.009,7,43)

def diver():
    # Sea camera held between the knuckles. Profiled seals, flash reflector,
    # offset viewfinder, focusing marks and a flexible signal cord.
    p=P(0,-.472,1.047)
    spar([p-X*.173,p+X*.173],.166,.209,9,True)
    for s in (-1,1):
        post(p+P(.144*s,0,-.109),.056,.226,2,True,13)
        for z in (-.091,.091):
            ring(p+P(.144*s,0,z),.057,.006,7,19)
        tube([p+P(.163*s,-.074,z) for z in (-.088,.083)],.009,7,9)
    p-=Y*.077
    disc(p,[(-.142,.101),(-.128,.113),(-.051,.098),(-.038,.117),(.012,.118)],11,44)
    disc(p,[(-.147,.076),(-.137,.088)],14,36)
    orb(p-Y*.142,(.074,.021,.074),14,25)
    for z in (.146,.115,.067,.059,.03):
        rail(p-Y*z,.099 if z>.05 else .118,.007,7,36)
    for j in range(32):
        a=j*tau/32
        tube([p+spoke(a)*.111-Y*y for y in (.083,.118)],.004,7,6)
    q=p+P(.145,.013,.241)
    tube([q-Z*.122,q-Z*.042],.018,7,10)
    disc(q,[(-.063,.079),(-.026,.068),(.028,.031)],7,22)
    disc(q,[(-.066,.071),(-.062,.078)],10,24)
    orb(q-Y*.071,.033,15,14)
    tube([P(.144+.201*sin(t),-.392,-.452*sin(t)+1.06) for t in [pi*j/19 for j in range(10)]]+
         [P(.358,-.249,.667),P(.327,-.132,.921),P(.321,-.121,1.108)],.008,1,9)
    for s in (-1,1):
        q=P(.126*s,.32,.824)
        oval(q,[(.005,.098),(.026,.116),(.604,.116),(.673,.098),(.711,.044)],7,1,23)
        for z in (.053,.285,.547):ring(q+Z*z,.117,.016,2,27)
    # A short adjustable lamp on the forehead band.
    q=P(0,-.298,1.986)
    disc(q,[(-.081,.068),(-.067,.08),(.128,.067)],9,32)
    disc(q,[(-.087,.063),(-.084,.071)],15,32)
    rail(q-Y*.083,.071,.011,7,26)


def build_siskin():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Guide',guide,P(-2,0)),('Cook',cook,P(0,0)),('Diver',diver,P(2,0))]:
        random.seed('siskin-'+name)
        lanterns.clear()
        export('MarineSiskin'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Siskin.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
