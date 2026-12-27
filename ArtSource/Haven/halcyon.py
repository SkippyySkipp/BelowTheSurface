"""Halcyon Point. Twin-engine mail liner, ribbed wing, exposed cabin, runway,
fluted tower, collapse canopy and mail bags. Metres with +Y along the runway."""
from soundings import *

def block(p,w,d,h,c):
    spar([p-X*w/2,p+X*w/2],d,h,c,True)

def arc(y,r,a,b,count=23):
    return [Y*y+spoke(a+(b-a)*i/count)*r for i in range(count+1)]

def skin(y,z,r,a,b,c):
    start=arc(y,r,a,b)+arc(y,r-.084,a,b)[::-1]
    finish=arc(z,r,a,b)+arc(z,r-.084,a,b)[::-1]
    sweep([start,finish],c,True)

def body():
    # Curved lower skin and crown split by the original window belt.
    # A broken section before the flight deck serves as an emergency exit.
    for y,z in ((-7.433,-.038),(.031,4.146),(6.379,7.328)):
        skin(y,z,1.918,1.579,4.704,10)
        skin(y,z,1.925,-1.036,1.036,2)
        for s in (-1,1):
            for a,r,c in ((1.023,1.914,7),(1.579,1.919,7),(1.657,1.913,6)):
                tube([spoke(s*a)*r+Y*d for d in (y,z)],.069,c,14,True)
            count=round((z-y)/1.035)
            for i in range(count+1):
                q=y+(z-y)*i/count
                tube(arc(q,1.899,s*1.008,s*1.574,11),.132,10,14,True)
                for j in (-1,1):
                    p=spoke(s*1.473)*1.91+Y*(q+j*.071)
                    orb(p,.031,7,8)
    for j,y in enumerate((-7.45,-6.41,-4.268,-2.21,0,2.133,4.103,6.349,7.337)):
        rail(Y*y,1.835,.057,9,42)
        if j%2==1:lantern(P(0,y,1.593),.613)
    for y in (-6.94,-5.298,-3.291,-.513,1.553,3.523):
        for side in (-1,1):
            a=side*.871
            tube([Y*(y+u)+spoke(a)*1.926 for u in (-.44,.54)],.022,7,11)
            for j in range(6):
                p=spoke(side*(1.72+.095*j))*1.919+Y*y
                orb(p,.019,9,9)
    for s in (-1,1):
        tube([P(s*x,y,z) for x,y,z in ((.171,9.22,-.901),(.624,8.804,-.797),(1.093,8.061,-.636),(1.401,7.219,-.521))],.061,6,14)
        rail(P(0,9.151,-.651),.493,.032,7,30)
        orb(P(.45*s,9.087,-.573),(.104,.112,.098),15,16)
    # Ragged cables at the tail, rib ends and a cracked windshield.
    for s in (-1,1):
        for j in range(4):
            a=s*(.45+.156*j)
            tube([spoke(a)*(1.857-.112*t*t)+P(0,-7.411-t*(.71+.36*sin(j*7)),-.264*t**2)
                for t in (0,.25,.51,.8,1)],.027,9,9)
    for j in range(28):
        y=-7.212+j*.54
        block(P(0,y,-.923),3.157,.535,.121,1 if j%2 else 0)
        for s in (-1,1):
            p=P(s*1.181,y,-.842)
            tube([p-Y*.267,p+Y*.267],.026,9,9)
    # Bow cocking and chart table. A full-width gap runs behind the cockpit.
    disc(P(0,0,-.658),[(7.29,1.227),(7.64,1.204),(8.214,1.046),(8.79,.836),(9.102,.578),(9.275,.179)],2,37,True)
    rail(P(0,8.753,-.658),.851,.046,6,37)
    for i in range(5):
        a=(i-2)*.506
        tube([spoke(a)*1.886+Y*7.325,P(sin(a)*1.344,8.025,.718),P(sin(a)*.86,8.499,-.151)],.057,7,13,True)
    for x in (-.566,0,.566):
        m=P(x,7.092,.163)
        disc(m,[(-.081,.211),(-.061,.271),(.335,.284)],11,27,True)
        rail(m-Y*.091,.247,.028,7,28)
        for i in range(13):
            u=spoke(i*.341-2)
            tube([m+u*r-Y*.097 for r in (.142,.186)],.007,10,8)
        tube([m-Y*.125,m+spoke(x*2.41)*.198-Y*.125],.014,6,9)
        post(m-Z*.994,.105,.82,9,True,14)

def rows():
    for i in range(8):
        y=-6.687+i*1.321
        if i==3:continue
        for s in (-1,1):
            p=P(1.196*s,y,-.864)
            tube([p+Z*.032,p+Z*.397],.073,9,12,True)
            spar([p+P(.36*s*t,0,.411) for t in (-1,1)],.537,.169,2,True)
            for k in (-1,0,1):
                q=p+X*k*.199
                tube([q+P(0,y,z) for y,z in ((-.167,.414),(-.248,.557),(-.319,.942),(-.342,1.166),(-.314,1.261))],
                    [(.079,.091),(.088,.103),(.097,.107),(.08,.106),(.049,.085)],8,13,True)
            for j in (-1,1):
                q=p+X*.347*j
                tube([q+P(0,y,z) for y,z in ((-.212,.34),(-.197,.666),(-.149,.718),(.221,.718))],.031,7,10)
            tube([p+P(x,0,.532+.016*cos(x*9)) for x in (-.291,-.094,0,.282)],.021,0,9)
            orb(p+Z*.563,(.053,.031,.023),7,10)

def wing():
    # Cambered sections along the sweep. No rectangular plates at the tips.
    def shape(u,t):
        x=7.76*u
        chord=3.973-2.802*u
        y=-2.293*u-.586*u*u+.5*chord*cos(t)
        h=chord*(.076*sin(t)*(1+.531*cos(t))+.036*(1-cos(t)**2))
        return P(x,y,h+.509*u*u)
    sweep([[shape(u/13,i*tau/32) for i in range(32)] for u in range(14)],10,True)
    for j in (.116,.493,.896,.975):
        tube([shape(j,tau*i/34) for i in range(35)],.027,9,9)
    for t in (.024,2.34,3.08,4.03):
        tube([shape(u/13,t) for u in range(14)],.027,7,11)
    for i in range(13):
        p=shape(.891,.336+i*.181)
        orb(p,.028,7,8)
    tube([shape(.998,i*tau/32) for i in range(33)],.079,6,12,True)
    orb(P(7.824,-2.878,.514),(.086,.218,.096),15,19)

def radial():
    # Hollow cowl, cylinder heads and three bent swept blades.
    turning(P(0,0),[(-1.432,.42),(-1.253,.576),(-.186,.809),(.776,.809),(.936,.771),
        (1.031,.698),(1.026,.595),(.821,.564),(.588,.552),(-.242,.549)],6,44,True)
    for z,r in ((-.788,.717),(.116,.811),(.911,.764)):rail(Y*z,r,.047,7,43)
    for i in range(9):
        p=spoke(i*tau/9)
        tube([Y*.813+p*r for r in (.066,.439,.541)],.116,11,13,True)
        for j in range(3):
            q=Y*.813+p*(.456-.062*j)
            tube([q,q+p*.033],.135,9,12)
    disc(Y*1.115,[(-.683,.23),(.011,.276),(.198,.198),(.27,.089)],7,28,True)
    for j in range(3):
        a=j*tau/3+.267
        tube([spoke(a+.213*t)*(.132+1.183*t)+Y*(1.099+.208*t*t) for t in (0,.15,.43,.79,.947,1)],
             [.089,.103,.135,.102,.074,.022],2,16,True)
    spar([P(0,-.4,.63),P(0,.308,.73)],.339,.38,11,True)

def tail():
    disc(P(0,0),[(-4.231,.176),(-3.858,.382),(-1.643,.914),(-.89,1.184),(0,1.439)],10,33,True)
    # Torn pressure bulkhead, exposed ribs and sheared trim cables.
    disc(Y*.018,[(-.01,1.433),(.058,1.371)],11,42,True)
    rail(Y*.094,1.322,.071,7,46)
    rail(Y*.134,.685,.074,9,44)
    for k in range(17):
        a=k*tau/17
        d=spoke(a)
        q=d*1.297
        lug(q+Y*.167,.055,9)
        tube([q*.56+Y*.124,q+Y*.111],.049,9,10)
        tube([q+Y*.092,q*1.09+Y*.261,q*1.136+Y*R(.376,.723)],.029,7,11)
    for a in (-.623,.991,1.196):
        tube([spoke(a)*.59+Y*(.173+t*.77)-Z*t*t*1.39 for t in (0,.3,.5,.7,.9,1)],.032,9,11)
    for y,r in ((-3.656,.438),(-1.817,.884),(-.21,1.401)):rail(Y*y,r,.057,7,36)
    parts=[]
    for z,y,w in ((.21,-2.338,1.813),(.9,-2.46,1.468),(2.468,-3.261,.857),(3.681,-3.847,.526),(3.836,-3.871,.442)):
        parts.append([P(.134*cos(j*tau/16),y+w*sin(j*tau/16),z) for j in range(16)])
    sweep(parts,2,True)
    for i in range(3):tube([P(0,-4.103,1.983+i*.38),P(0,-2.893-i*.227,1.983+i*.38)],.169,6,12)
    for s in (-1,1):
        tube([P(s*x,y,z) for x,y,z in ((.146,-2.416,.271),(1.082,-2.657,.382),(3.028,-3.302,.721),(3.379,-3.492,.759))],
             [(.987,.157),(.84,.126),(.376,.086),(.164,.043)],10,19,True)
    orb(P(0,-3.794,3.851),.079,15,15)

def baggage():
    for y in (-.178,0,.178):
        tube([P(x,y,z) for x,z in ((-.54,.126),(-.456,.284),(-.348,.299),(.231,.286),(.46,.24),(.547,.12))],
            [.063,.127,.14,.161,.131,.067],0 if y==0 else 1,24,True)
    block(Z*.126,1.087,.569,.249,0)
    for i in (-1,1):
        p=X*.31*i
        hoop(p+Z*.218,Y*.326,Z*.246,.032,9,27)
        lug(p+P(0,-.347,.237),.056,7)
        for j in (-1,1):
            for z in (.064,.229):orb(P(.494*i,.254*j,z),(.084,.061,.069),7,13)
    tube([P(x,0,z) for x,z in ((-.158,.379),(-.14,.523),(-.097,.551),(.115,.551),(.162,.503),(.171,.384))],.026,11,12)
    block(P(.038,-.314,.197),.259,.047,.158,10)
    for i in range(5):lug(P(.042*(i-1),-.357,.197),.011,7)

def beacon():
    for z,r,h,c in ((0,1.919,.403,4),(.412,1.677,5.962,2),(6.151,1.871,.314,7),(6.431,2.566,.289,4),
                    (6.69,2.163,.493,8),(9.403,2.768,.193,9),(9.581,2.433,.168,2)):
        post(Z*z,r,h,c,True,36)
    for i in range(12):
        d=direction(i,12)
        tube([d*r+Z*z for z,r in ((.381,1.722),(.722,1.726),(5.214,1.743),(5.916,2.063),(6.483,2.445))],.114,9,16,True)
        tube([d*2.141+Z*7.114,d*2.489+Z*9.462],.096,7,14,True)
        if i%3==0:lantern(d*2.263+Z*7.371,.861)
        if i%2==1:
            p=d*1.746+Z*7.125
            tube([p,p+Z*.372],.187,11,15,True)
            orb(p+Z*.404,.147,7,16)
    for z,r in ((.662,1.746),(3.633,1.742),(5.912,2.041),(7.099,2.226),(9.376,2.487)):
        ring(Z*z,r,.086,7,36)
    post(Z*9.745,.122,3.713,11,True,19)
    for z,r in ((10.567,1.921),(11.166,1.446),(11.764,1)):
        tube([P(x*r,0,z) for x in (-1,1)],.056,10,13,True)
        for s in (-1,1):orb(P(s*r,0,z),.083,7,12)
    lantern(Z*13.689,1.135)

def ticket():
    # Aerodrome canopy with missing leaves, a laid-over column and luggage scale.
    for i in range(12):
        block(P(0,i-5.5,.229),7.143,.994,.439,4 if i%3 else 1)
    for j in range(5):
        p=Y*(j-2)*2.893
        if j!=0:
            for s in (-1,1):
                q=p+X*2.937*s
                tube([q+Z*z for z in (.41,.54,.788,3.758,3.917,4.192)],[.338,.357,.181,.139,.284,.243],8,19,True)
                for z in (.684,3.892):ring(q+Z*z,.239,.031,7,19)
                tube([q+P(s*x,0,z) for x,z in ((0,3.311),(-.592,4.36),(-1.586,4.871))],.09,9,14)
            tube([p+P(x,0,4.061+1.324*cos(.409*x)) for x in (.231*(i-16) for i in range(33))],.116,7,15,True)
            lantern(p+Z*4.943,1.262)
        if j==2:continue
        for k in range(21):
            if j==0 or j==1 and k>9 or j==2 and k<7:continue
            x=(k-10)*.334
            q=p+P(x,0,4.146+1.324*cos(.409*x))
            spar([q+Y*y for y in (0,2.876)],.336,.126,2 if k%3 else 10,True)
    tube([P(-2.93,-5.851,.668),P(-1.12,-3.213,.571)],.223,8,19,True)
    block(P(.23,-1.881,.973),3.688,1.141,1.046,2)
    block(P(.23,-1.881,1.569),3.827,1.296,.151,0)
    for i in range(7):
        post(P(-1.368+i*.193,-1.891,1.644),.067,.219+.151*sin(i),9,False,14)

def concrete():
    tube([Z*z for z in (-4,-3.89,-.861,-.623,-.346,-.197,0)],[.536,.562,.593,.721,.926,.979,.979],4,23,True)
    for z,r in ((-3.549,.566),(-3.308,.566),(-1.04,.597),(-.416,.873),(-.212,1)):
        ring(Z*z,r,.037,9,24)
    for j in range(6):
        u=direction(j,6)
        tube([u*.574-Z*3.588,u*.589-Z*1.039],.036,11,8)

def runway():
    for s in (-1,1):
        for i in range(5):
            block(P(s*(i+.5)*1.536,0,-.29),1.527,5.991,.578,4 if i%2==0 else 11)
        for i in (-1,1):
            p=P(s*7.186,i*1.523)
            post(p,.198,.193,9,True,19)
            post(p+Z*.181,.139,.093,15,False,21)
            ring(p+Z*.191,.139,.015,7,19)
        block(P(s*6.836,0,.012),.091,5.994,.028,6)
    block(Z*.015,.302,3.629,.025,10)

def build_halcyon():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Cabin',body,P(0,0,2.56)),('Seating',rows,P(0,0,2.56)),('Wing',wing,P(1.45,1.18,2.04)),('Engine',radial,P(4.33,1.174,1.229)),('Tail',tail,P(2,-10,1.46)),('Case',baggage,P(-12.71,-5.88,1.645)),('Tower',beacon,P(-13.4,9)),('Terminal',ticket,P(-13,-4)),('Runway',runway,P(0,0)),('Pier',concrete,P(-6,0,-.442))]:
        random.seed('halcyon-'+name)
        lanterns.clear()
        export('MarineHalcyon'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset

            m=ob.data
            assert len(m.uv_layers)==3 and m.color_attributes.get('Cove') is not None
            assert all(math.isfinite(v) for vert in m.vertices for v in vert.co)
    file=Path(__file__).resolve().with_name('Halcyon.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
