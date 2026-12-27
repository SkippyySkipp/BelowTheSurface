"""Pelican. Survey launch with a spherical bow window, three suspended seats,
folding trim planes, azimuth rudder and seven-bladed shrouded screw.
The centre of the front seal is also the pole of the glass hemisphere."""
from soundings import *

def bolts(y,r,n=28,scale=.033):
    for j in range(n):
        p=Y*y+spoke(j*tau/n)*r
        lug(p,scale,7 if j%4 else 10)

def hull():
    # Revolved armour section with an interior lip and a continuous lining.
    turning(P(0,0),[(-2.36,1.109),(-2.156,1.381),(-1.75,1.563),
        (-1.31,1.608),(.156,1.608),(.328,1.587),(.414,1.552),(.416,1.476),(.24,1.451),
        (-1.38,1.45),(-1.646,1.411),(-2.031,1.25),(-2.238,1.028)],2,64,True)
    disc(P(0,0),[(-4.038,.216),(-3.96,.3),(-3.52,.48),(-3.04,.748),(-2.659,1.015),
        (-2.24,1.274),(-2.045,1.371),(-1.864,1.385)],6,64,True)
    disc(-Y*1.838,[(-.109,1.372),(-.03,1.419),(.038,1.408)],11,56,True)
    for y,r in ((-3.796,.394),(-3.42,.548),(-2.756,.978),(-2.27,1.266),(-1.89,1.546),(-1.43,1.609),(-.419,1.611),(.326,1.589)):
        rail(Y*y,r,.062,9 if y<0 else 7,64)
        bolts(y-.034,r+.043,26 if r>1.2 else 14,.025)
    # Bronzed bowsprit floor, strakes hugging the ballast and external tie rods.
    for s in (-1,1):
        path=[P(s*x,y,z) for x,y,z in ((.36,-3.326,-.264),(.796,-2.655,-.613),(.977,-2,-.951),(1.076,-1.35,-1.14),
            (1.124,-.26,-1.184),(1.1,.954,-1.017),(.966,1.56,-.879),(.691,2.193,-.571))]
        tube(path,[.071,.119,.145,.163,.174,.169,.118,.041],9,18,True)
        path=[P(s*x,y,z) for x,y,z in ((.644,-2.969,-.76),(.931,-2.344,-1.603),(.948,-2.169,-1.719),
            (.947,-1.603,-1.773),(.945,1.04,-1.773),(.885,1.501,-1.682),(.842,1.738,-1.296),(.721,1.804,-.956))]
        tube(path,.081,7,16,True)
        for i in (-1.76,-.7,.649):
            tube([P(.949*s,i,-1.774),P(.95*s,i,-.965)],.074,11,14,True)
        p=P(s*1.564,-.99,-.145)
        disc(p,[(-1.523,.143),(-1.198,.248),(-.745,.341),(.341,.344),(1.402,.281),(1.722,.189)],6,32,True)
        for y,r in ((-.922,.324),(-.167,.364),(.585,.352),(1.36,.296)):
            rail(p+Y*y,r,.035,7,28)
        for i in range(3):
            q=p+P(.296*s,i*.26-.689,0)
            tube([q-X*s*.043,q+X*s*.064],.063,15,14)
        lamp=P(1.199*s,1.437,-.339)
        disc(lamp,[(-.394,.211),(-.216,.237),(.03,.191)],11,26,True)
        disc(lamp,[(.013,.172),(.056,.177)],15,24)
        rail(lamp+Y*.041,.198,.029,7,24)
        for n in (-1,1):
            tube([P(x*s,y,z*n) for x,y,z in ((1.511,-.03,.424),(1.417,.79,.431),(1.224,1.43,.414),(.795,1.977,.314))],.036,7,13)
    # Large open arch forward of the console and wrapping spars for the bubble.
    turning(P(0,0),[(.217,1.438),(.209,1.604),(.264,1.664),(.425,1.663),(.48,1.587),(.468,1.441)],9,64,True)
    bolts(.491,1.549,40)
    for s in (-1,1):
        for j in (1,2):
            a=s*(.91+j*.034)
            tube([spoke(a)*1.551*cos(i*pi/62)+Y*(.398+1.551*sin(i*pi/62)) for i in range(21)],.023,9,10)
    # Collar matching the two dihedral arcs. Protect outer lamps with a single
    # return strap. Bleed lines run underneath the completely clear centre window.
    rail(Y*1.701,.84,.038,7,66)
    for i in range(24):
        lug(spoke(i*tau/24)*.842+Y*1.741,.021,7)
    for s in (-1,1):
        for sign in (-1,1):
            tube([P(s*x,y,z*sign) for x,y,z in ((.794,1.978,.314),(.754,1.842,.331),(.746,1.698,.382))],.046,9,11)
        tube([P(s*x,y,z) for x,y,z in ((1.212,.63,-.306),(1.19,1.089,-.334),(1.197,1.28,-.326))],.072,9,13,True)
        for y in (.754,.951,1.039):rail(P(1.198*s,y,-.325),.089,.016,7,19)
    for z in (-.012,.012):
        for s in (-1,1):
            tube([P(s*x,y,h+z) for x,y,h in ((.741,1.011,-1.091),(.801,1.377,-1.133),(.698,1.68,-.936),(.414,1.7,-.725))],.036,7,11)
    # Trim ballast across the bottom of the observation dome.
    for i in range(8):
        y=-1.536+i*.409
        radius=1.083 if y<.63 else math.sqrt(max(.061,1.154-(y-.54)**2))
        spar([P(-radius,y,-1.013),P(radius,y,-1.013)],.402,.123,0 if i%2 else 1,True)
        for s in (-1,1):
            post(P(radius*s*.849,y,-.956),.028,.016,7,False,9)
    for a in (-1.712,-1.46):
        rail(P(0,a,0),1.361,.048,9,44)
    for z in (.926,1.051):
        for s in (-1,1):
            tube([P(s*.907,y,z) for y in (-1.349,.354)],.028,7,12)
    # Conning tower, lock hinge and signal lamp.
    q=P(0,-1.338,1.411)
    for z,r,h,c in ((0,.802,.116,11),(.114,.703,.277,6),(.346,.732,.083,7),(.429,.697,.229,2)):
        post(q+Z*z,r,h,c,True,35)
    ring(q+Z*.658,.666,.048,9)
    for j in range(15):
        post(q+direction(j,15)*.663+Z*.649,.029,.074,7,False,7)
    for s in (-1,1):
        tube([P(x*s,y,z) for x,y,z in ((.856,-1.874,1.056),(.955,-1.864,1.553),(.927,-1.828,1.814),(.914,-1.594,1.918),(.91,-1.05,1.918),(.86,-.81,1.811),(.834,-.668,1.286))],.036,7,12)
        lantern(P(s*.905,-1.371,2.081),.436)
    post(P(0,-2.303,.751),.131,1.216,9,True,19)
    tube([P(0,y,z) for y,z in ((-2.303,1.946),(-2.301,2.436),(-2.259,2.504),(-2.15,2.568),(-1.969,2.568))],.081,7,18,True)
    # Duct and guard over the screw.
    turning(P(0,-4.016,0),[(-.329,.771),(-.352,.843),(-.186,.907),(.121,.904),(.256,.876),(.251,.812)],2,48,True)
    for y in (-4.327,-3.831):rail(Y*y,.858,.036,7,44)
    for i in range(4):
        d=spoke(i*pi*.5)
        tube([d*.231-Y*3.697,d*.829-Y*3.872],.064,9,13,True)

def hatch():
    q=-X*.65
    for z,r,h,c in ((-.018,.603,.094,9),(.052,.564,.061,6),(.111,.443,.024,2),(.131,.111,.085,7)):
        post(q+Z*z,r,h,c,True,32)
    ring(q+Z*.217,.257,.029,7)
    for i in range(6):
        d=direction(i,6)
        tube([q+Z*.196,q+d*.256+Z*.221],.022,9,12)
        post(q+d*.469+Z*.116,.041,.039,11,False,6)
    for y in (-.222,.222):
        tube([P(-.29,y,.094),P(.04,y,.036)],.064,7,13,True)
    tube([Y*.331,-Y*.331],.076,11,18,True)

def screw():
    disc(P(0,0),[(-.23,.017),(-.211,.103),(-.077,.172),(.326,.201)],7,24,True)
    for i in range(7):
        a=i*tau/7
        d=spoke(a)
        u=spoke(a+pi/2)
        path=[]
        for j in range(10):
            t=j/9
            path.append(d*(.127+.613*t)+u*(.121*t+.056*sin(t*pi))+Y*(.084*t))
        tube(path,[(.052-.031*t,.035+.123*sin(pi*t*.88)) for t in (i/9 for i in range(10))],7,15,True)
    rail(-Y*.078,.164,.019,9,31)

def foil():
    tube([P(x,y,z) for x,y,z in ((0,0,0),(.134,-.01,0),(.436,-.142,0),(.964,-.425,0),(1.153,-.56,0),(1.28,-.669,.027),(1.334,-.715,.049))],
        [(.183,.089),(.481,.096),(.452,.094),(.303,.067),(.209,.048),(.126,.033),(.027,.012)],6,24,True)
    tube([P(x,y,.013) for x,y in ((.066,.348),(.244,.396),(.471,.273),(.958,-.117),(1.26,-.537),(1.333,-.711))],.024,7,11)
    tube([-X*.214,X*.302],.109,11,15,True)
    for x in (.058,.277):
        hoop(X*x,Y*.109,Z*.109,.023,7,18)

def seat():
    post(Z*.011,.091,.379,9,True,15)
    post(Z*.022,.219,.064,11,True,24)
    for j in range(5):
        x=(j-2)*.109
        tube([P(x,y,z) for y,z in ((.25,.36),(.197,.42),(-.207,.434),(-.262,.489),(-.294,.644),(-.372,1.03),(-.407,1.114))],
            [.046,.067,.061,.062,.067,.058,.036],8,14,True)
    for s in (-1,1):
        tube([P(.298*s,y,z) for y,z in ((.213,.662),(-.134,.653),(-.241,.588),(-.307,.422),(-.323,.328))],.041,7,13)
        tube([P(.293*s,-.15,.328),P(.292*s,-.093,.694)],.048,9,12)
        for y in (-.13,.051):orb(P(.3*s,y,.685),.036,6,12)

def quadrant(m, k):
    """The face lies in X,Z. The calibrated spindle is 116 mm ahead of m."""
    main = k == 0
    r = .155 if main else .09
    disc(m, [(-.089,r),(-.069,r+.017),(.106,r+.015)],11,52,True)
    # Rolled bezel with a dark nitrile groove and inner brass rehaut.
    turning(m,[(-.079,r+.014),(-.089,r+.016),(-.102,r+.013),
        (-.104,r+.007),(-.100,r+.004),(-.094,r+.005),(-.089,r+.009)],7,52)
    rail(m-Y*.097,r-.001,.005,2,52)
    rail(m-Y*.093,r-.008,.0034,9,48)
    face = m-Y*.093
    ticks = 24 if main else 12
    for j in range(ticks+1):
        d=spoke((j/ticks-.5)*4.712389)
        major = (j % (6 if main else 3)) == 0
        start, end = (.704 if major else .797), (.914 if main else .871)
        danger=(k in (-2,2) and j<=2) or (k==0 and j>21) or (k==-1 and j<3)
        color=6 if danger else (15 if major else 10)
        tube([face+d*r*t for t in (start,end)],.0034 if major else .0021,color,9)
    for j in range(4):
        fastener=m+spoke(pi*(.25+j*.5))*(r+.009)-Y*.105
        lug(fastener,.0056,9)
        tube([fastener-Y*.005+spoke(.67+j)*d for d in (-.004,.004)],.00085,11,6)
    def line(points, color=15, width=.00175):
        tube([face+X*x+Z*z for x,z in points],width,color,8)
    if main:
        # Index numbers stay upright on the arc. Each division is two metres.
        digits={
            '0':[(0,0),(1,0),(1,2),(0,2),(0,0)],
            '1':[(.18,1.56),(.62,2),(.62,0)],
            '2':[(0,2),(1,2),(1,1),(0,1),(0,0),(1,0)],
            '3':[(0,2),(1,2),(1,1),(.29,1),(.95,.934),(1,0),(0,0)],
            '4':[(0,2),(0,.855),(1,.855),(1,2),(.99,0)],
            '6':[(1,2),(0,2),(0,0),(1,0),(1,1),(0,1)],
            '8':[(0,1),(0,2),(1,2),(1,0),(0,0),(0,1),(1,1)]}
        for j, number in enumerate(('0','12','24','36','48')):
            centre=spoke((j-2)*1.17809725)*.084
            for i, digit in enumerate(number):
                dx=(i-(len(number)-1)*.5)*.0198
                line([(centre.x+dx+.0125*(x-.5),centre.z+.0115*(z-1)) for x,z in digits[digit]],
                    15 if j!=4 else 6,.00196)
        line([(-.012,-.091),(-.012,-.067),(0,-.083),(.012,-.067),(.012,-.091)],10,.00235)
        for dz in (-.104,-.116):
            line([(.041*(t/12-.5),dz+.0028*sin(pi*t/3)) for t in range(13)],9,.00134)
    elif k==-2:
        line([(-.019,-.046),(-.019,-.023),(.016,-.023),(.016,-.046),(-.019,-.046)])
        line([(.017,-.03),(.021,-.03),(.021,-.04),(.017,-.04)],10)
        for x in (-.011,-.002,.007):line([(x,-.04),(x,-.029)],10)
    elif k==-1:
        for z in (-.027,-.041):
            line([(.042*(t/12-.5),z+.0046*sin(pi*t/3)) for t in range(13)])
    elif k==1:
        line([(0,-.057),(0,-.021)])
        for z,f in ((-.021,-1),(-.057,1)):
            line([(-.01,z+.009*f),(0,z),(.01,z+.009*f)])
    else:
        line([(0,-.058),(-.017,-.044),(-.02,-.024),(0,-.019),(.02,-.024),(.017,-.044),(0,-.058)])
        line([(-.009,-.036),(-.003,-.042),(.01,-.029)],10)
    lug(m-Y*.107,.014,9)

def lever():
    # Aft-swept bronze arm. Rotates about the bearing, not the grip.
    tube([P(0,y,z) for y,z in ((0,0),(-.142,.108),(-.276,.366),(-.289,.465))],
        [.037,.032,.029,.036],7,18,True)
    tube([X*d for d in (-.061,-.046,.046,.061)],[.047,.061,.061,.047],9,24,True)
    for j in range(6):
        p=P(0,-.278-j*.002,.296+j*.022)
        post(p,.046,.019,11,False,22)
        post(p+Z*.019,.041,.003,2,False,20)
    for z in (.274,.431):
        post(P(0,-.287,z),.047,.016,7,False,23)
    cap=P(0,-.289,.468)
    # Machined end button, domed cap and a flush slotted brass insert.
    tube([cap+Z*h for h in (-.024,-.018,-.009,.003,.012,.019,.024)],
         [.04,.045,.046,.046,.043,.035,.028],9,32)
    hoop(cap+Z*.004,X*.045,Y*.045,.0024,7,36)
    post(cap+Z*.023,.026,.003,6,False,32)
    post(cap+Z*.026,.012,.0022,7,False,22)
    tube([cap+Z*.028+X*d for d in (-.008,.008)],.0016,11,8)
    for j in range(24):
        d=direction(j,24)
        tube([cap+d*.0454+Z*t for t in (-.012,.002)],.0015,7,6)
    for side in (-1,1):
        tube([X*side*d for d in (.062,.067,.074)],[.037,.033,.029],7,21)

def instruments():
    for s in (-1,1):
        tube([P(x*s,y,z) for x,y,z in ((.473,-.113,-.921),(.509,-.151,-.66),(.568,-.208,-.38),(.547,-.066,-.228),(.506,0,-.143))],.061,9,24,True)
        p=P(.58*s,-.223,-.385)
        for side in (-1,1):
            tube([p+X*side*.078+P(0,y,z) for y,z in ((0,0),(.045,-.11),(.066,-.162))],
                [.046,.034,.024],11,15,True)
        # Rubber boots meet the curved support beneath each control shaft.
        tube([p+Z*z+Y*y for z,y in ((-.06,.028),(-.101,.032),(-.156,.034))],
             [.063,.076,.084],2,22)
    tube([P(x,0,z) for x,z in ((-.73,-.244),(-.57,-.119),(-.391,-.048),(0,0),(.391,-.048),(.57,-.119),(.73,-.244))],
        [.058,.128,.154,.207,.154,.128,.058],2,24,True)
    for k in range(-2,3):
        quadrant(P(k*.246,-.152+.022*abs(k),-.032*k*k),k)
    for s in (-1,1):
        for j in range(3):
            orb(P(s*(.415+j*.096),-.122,-.271),.028,6 if j==1 else 15,12)

def needle():
    # Open pointer leaves the numerals legible throughout the arc.
    tube([Z*t for t in (-.038,0,.043,.059)],[.005,.009,.005,.003],10,14,True)
    for s in (-1,1):
        tube([P(s*x,0,z) for x,z in ((0,.055),(.014,.064),(.021,.073),(.022,.092),(.016,.103),(0,.111))],
             .0023,10,8)
    tube([Z*t for t in (.109,.114,.131)],[.004,.006,.0014],15,10)
    disc(P(0,0),[(-.018,.013),(-.016,.016),(-.013,.017),(.011,.017)],7,30)
    disc(P(0,0),[(-.021,.007),(-.017,.009)],11,26)
    tube([P(x,-.021,0) for x in (-.005,.005)],.001,7,8)

def crystal():
    # Convex mineral pane with a rolled seat, pivoted on the dial casting.
    disc(P(0,0),[(-.153,.012),(-.151,.047),(-.145,.086),(-.136,.114),
        (-.126,.138),(-.118,.146),(-.106,.148)],11,64,True)
    rail(P(0,-.111),.146,.0023,7,52)

def blister():
    # Sealed glass crown, assembled from rings sharing vertices. The lip is
    # imported with the glazing and catches grazing-angle reflections.
    turning(P(0,0),[(1.529*sin(pi*i/64),1.529*cos(pi*i/64)) for i in range(32)]+
        [(1.529,.001)]+[(1.513*sin(pi*i/64),1.513*cos(pi*i/64)) for i in range(31,-1,-1)],2,80,True)
    rail(P(0,0),1.514,.024,7,64)

def build_pelican():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Shell',hull,P(0,0)),('Hatch',hatch,P(.65,-1.338,2.12)),('Screw',screw,P(0,-4.154)),('Plane',foil,P(1.486,-1.33)),('Chair',seat,P(0,.17,-.95)),('Helm',instruments,P(0,1.269)),('Glass',blister,P(0,.396)),('Needle',needle,P(0,1.001)),('Lever',lever,P(.58,1.046,-.385)),('Pane',crystal,P(0,1.117))]:
        random.seed('pelican-'+name)
        lanterns.clear()
        export('MarinePelican'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Pelican.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
