"""Keepers of the Black Reefs. Revolving bullseye and the listening colony."""
from soundings import *
from cirrus import oval

def direction(a):
    return P(cos(a),sin(a))

def shelf():
    for j in range(43):
        a=j*2.396
        r=.323*math.sqrt(j)
        p=direction(a)*r
        z=.748-.561*(r/2.12)**1.83+.132*sin(j*4.72)
        s=random.uniform(.347,.586)
        rows=[]
        for i,t in enumerate((0,.391,.585,.72,.91,.971,1)):
            core=p+direction(a)*(.414*(1-t)) + Z*((1-t)*-1.65+t*z)
            rows.append([core+direction(k*tau/13+.006*i)*s*(1.186-.371*t-(.129 if i==6 else 0))*
                         (1+.134*sin(k*4+j)+.056*cos(i*4+k*j))+Z*.041*sin(j+2*k+i) for k in range(13)])
        sweep(rows,4 if j%5 else 11,j<16,True)
    for j in range(50):
        a=tau*j/50
        p=direction(a)*(2.127+.163*sin(a*8))
        orb(p+Z*.023,(.183,.139,.179),4,10)
        if j%4==0:
            for k in range(5):
                v=direction(a)+direction(k*2.35)*.125
                q=p+v*.071
                tube([q,q+v*.11+Z*.072,q+v*.134+Z*.124],[.077,.052,.029],10,9)

def beacon():
    # Whitewashed tapered stone barrel, inset bullseyes, copper gallery above.
    oval(P(0,0),[(0,.854),(.072,.913),(.164,.912),(.246,.774),(.278,.763),(.332,.679),
                   (1.91,.481),(2.08,.464),(2.14,.571),(2.26,.657),(2.32,.688),(2.397,.687)],10,1,56)
    for z in (.339,1.073,1.78):
        r=.723-z*.124
        oval(P(0,0),[(z,r),(z+.052,r+.008),(z+.207,r-.014),(z+.245,r-.03)],6,1,48)
    for z,r in ((.236,.811),(.338,.694),(2.106,.567),(2.247,.663),(2.389,.699),(2.718,.711)):
        ring(Z*z,r,.027,7,48)
    for i in range(16):
        u=direction(tau*i/16)
        p=u*.712
        post(p+Z*2.383,.019,.351,9,True,11)
        orb(p+Z*2.729,.031,7,11)
        tube([u*.451+Z*1.929,u*.533+Z*2.176,u*.716+Z*2.392],.039,9,10)
        if i%2==0:
            tube([u*.483+Z*2.377,u*.496+Z*3.346],.027,9,11,True)
            for z in (2.493,3.246):ring(u*.491+Z*z,.038,.009,7,16)
    for j in range(3):
        z=.682+j*.545
        p=P(0,z*.124-.718,z)
        disc(p,[(-.033,.113),(.073,.141)],2,24)
        disc(p,[(-.047,.091),(-.033,.091)],15,20)
        rail(p-Y*.036,.116,.019,7,24)
        for s in (-1,1):tube([p+X*.139*s+Y*.076,p+X*.14*s,p+X*.071*s-Z*.11],.014,9,9)
    oval(Z*3.288,[(0,.536),(.034,.629),(.098,.634),(.133,.584),(.241,.436),(.38,.197),(.478,.072)],2,1,48)
    ring(Z*3.384,.638,.024,7,47)
    for j in range(12):
        u=direction(j*tau/12)
        tube([u*.616+Z*3.397,u*.413+Z*3.549,u*.042+Z*3.763],.014,7,8)
    post(Z*3.713,.031,.394,9,True,19)
    orb(Z*3.824,.085,7,16)
    orb(Z*4.116,.043,15,12)
    # Curved landing steps with a low rope handrail.
    path=[]
    for j in range(13):
        a=-.716-.086*j
        p=direction(a)*1.034+Z*(.262-.041*j)
        tangent=direction(a+.5*pi)
        spar([p+direction(a)*w for w in (-.214,.211)],.108,.059,1,True)
        q=p+direction(a)*.184
        if j%3==0:post(q,.018,.241,9,True,9)
        path.append(q+Z*(.241-.034*sin(j*pi/3)))
    tube(path,.013,12,8)

def fresnel():
    # Concentric prismatic annuli mounted between a cast yoke and two trunnions.
    p=Z*.048
    turning(p,[(-.198,.297),(-.18,.326),(-.14,.339),(.072,.339),(.116,.305),(.106,.279),
               (-.098,.277),(-.142,.293)],9,44,True)
    for z,r,c in ((-.192,.321,7),(-.107,.342,7),(.06,.336,11)):
        rail(p+Y*z,r,.013,c,43)
    for j in range(9):
        r=.074+j*.024
        turning(p,[(-.219,r),(-.229,r+.019),(-.193,r+.025),(-.158,r+.02),(-.161,r)],15 if j%3 else 10,44)
    orb(p-Y*.227,(.082,.024,.082),15,21)
    for j in range(24):
        u=spoke(tau*j/24)
        lug(p+u*.312-Y*.2,.012,7)
    for s in (-1,1):
        tube([p+X*s*.281,p+X*s*.364,p+P(s*.357,0,-.211),P(s*.161,0,-.333)],.027,7,13,True)
        orb(p+X*s*.363,.049,9,13)
    post(Z*-.414,.146,.127,9,True,28)
    ring(Z*-.311,.151,.021,7,27)

def colony():
    # A living signal. The central optic is a lens made of layered translucent
    # shields, with light organs and separate combs spiralling around it.
    disc(P(0,0),[(-.296,.16),(-.214,.331),(-.144,.411),(.022,.453),(.221,.347),(.39,.114)],2,40,True)
    for i in range(12):
        u=spoke(i*tau/12)
        v=spoke(i*tau/12+pi*.5)
        path=[]
        for k in range(19):
            t=k/18
            path.append(u*(.264+.836*t)+v*(.367*t*t+.067*sin(i+4*t))+Y*(.11-.396*sin(t*3.87)))
        tube(path,[.092-.073*j/18 for j in range(19)],6,13)
        for j in range(3,17,2):
            p=path[j]
            tube([p,p+v*.043-Y*.043,p+v*.076-Y*.121],[.026,.019,.004],10,8)
        orb(path[-1],(.039,.082,.036),15,11)
        tube([path[j]-Y*(.092-.073*j/18) for j in range(19)],.009,15,9)
    orb(P(0,-.299),(.214,.133,.214),15,24)
    for j in range(6):
        rail(P(0,-.311+j*.021),.197+.029*j,.017,9 if j%2 else 10,37)

def build_shrike():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Shoal',shelf,P(0,0)),('Tower',beacon,P(4,0)),('Fresnel',fresnel,P(6,0)),('Colony',colony,P(8,0))]:
        random.seed('shrike-'+name)
        lanterns.clear()
        export('MarineShrike'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Shrike.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
