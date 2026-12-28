"""Saltglass channel props. Metres, +Z up. Origin on the waterline or at the sole."""
from veranda import *
from mathutils import Matrix

def P(x,y,z):return V((x,y,z))

def key():
    # Unequal basalt steps with a dry, level crown for the lantern tower.
    for k,(h,r,c) in enumerate([(-.26,4.46,4),(.53,3.69,5),(.91,3.13,4),(1.074,2.73,10)]):
        rings=[]
        for z,f in [(h-(4.2 if not k else 1),1.15),(h-.14,1),(h,.94)]:
            rings.append([P(r*f*cos(t)*(1+.072*sin(5*t)),r*f*.833*sin(t)*(1+.075*cos(3*t)),z)
                for t in [j*tau/23 for j in range(23)]])
        sweep(rings,c,True,True)
    for i in range(21):
        d=direction(i,21)
        p=d*R(3.13,4.17);p.y*=.871
        h=.54+.476*sin(3.64*i)+.61*(p.y>0)
        rock(p-Z*3.82,R(.78,1.39),3.82+h,5 if i%3 else 4)
        if i%3!=2:rock(p+d*R(.96,1.51)-Z*3.23,R(.58,.92),R(3.14,3.89),4,False)
        if i%2:fern(p-d*.49+Z*max(.71,h-.076),R(.58,.958))
    for i in range(12):
        p=direction(5*i,12)*2.32
        p.y*=.865
        if p.y< -1.17:continue
        fern(p+Z*.958,R(.47,.76))

    # Seat the lower ends in the sloped reef, not on a flat hanging disc.
    # The top stays level for the existing tower socket and garden layout.
    for part in (kit.body,kit.detail):
        for p in part.v:
            if p.z>=-.37:continue
            u=min(1,(-p.z-.37)/3.46)
            a=math.atan2(p.y,p.x)
            radius=1-(.755+.079*sin(a*4.0)+.057*sin(a*7.0))*u
            p.x*=radius
            p.y*=radius
            p.z-=u*(.32+.316*cos(a*3.0)+.237*sin(a*9.0))

def palm():
    palm_tree(P(0,0,-.119),5.74,1.49)
    for k in range(4):fern(direction(k,4)*.449,.71)

def light():
    # Copper belts, pale tower and a blue cap mirror the lodge gables.
    def courses(profile,shade,solid=True):
        tube([Z*z for z,r in profile],[r for z,r in profile],shade,20,solid)
    def band(z,r,h,c):
        courses([(z,.964*r),(z+h*.17,r),(z+h*.85,r),(z+h,.969*r)],c,False)
    courses([(-.44,1.64),(.24,1.68),(.61,1.49),(.74,1.33),(6.15,.898),(6.36,1.37)],10)
    for z,r,h,c in [(0,1.72,.41,4),(.36,1.67,.125,9),(.49,1.59,.115,7),
                     (1.98,1.261,.63,9),(4.18,1.092,.57,9),(5.84,1.058,.21,3),
                     (6.18,1.46,.18,0),(6.34,1.65,.25,2),(6.572,1.69,.065,7),
                     (6.63,1.073,.193,0),(6.81,.944,.091,7),(8.09,1.057,.15,9),(8.22,1.305,.108,7)]:
        band(z,r,h,c)
    courses([(6.851,.865),(7.94,.865),(8.104,.862)],15,False)
    for k in range(12):
        d=direction(k,12)
        post(d*.889+Z*6.813,.058,1.34,11,False,6)
        post(d*1.55+Z*6.58,.039,.739,9,False,6)
        orb(d*1.55+Z*7.34,.062,7,6)
        beam(d*.928+Z*5.651,d*1.438+Z*6.279,.115,.144,3,False)
    for z in [6.914,7.27]:hoop(Z*z,X*1.556,Y*1.556,.035,7,36)
    courses([(8.311,1.35),(8.48,1.096),(8.95,.64),(9.36,.185)],2)
    for i in range(10):
        d=direction(i,10)
        tube([d*1.336+Z*8.35,d*.67+Z*8.953,d*.125+Z*9.38],.029,9,5)
    post(Z*9.33,.055,.93,7,False)
    orb(Z*9.465,.17,7,8)
    tube([Z*10.29,P(.199,0,10.15),P(.99,.127,9.976)],[.043,.184,.023],14,7)
    # Recessed brass portholes and a little windward door.
    for i in range(4):
        d=direction(i,4); tangent=Z.cross(d)
        for z,r in [(3.36,1.13),(5.25,.985)]:
            p=d*r+Z*z
            tube([p-d*.067,p+d*.036],.227,11,12)
            hoop(p+d*.053,Z*.215,tangent*.215,.043,7,16)
    box((0,-1.307,1.087),(.719,.236,1.365),3)
    for j in range(5):box((-.266+.133*j,-1.436,1.08),(.129,.048,1.28),0,False)
    for z in [.648,1.456]:box((0,-1.483,z),(.682,.047,.077),9,False)
    for s in [-1,1]:post((s*.384,-1.378,.31),.071,1.47,7,False,8)
    box((0,-1.394,1.814),(1.021,.558,.108),2)
    for j in range(3):box((0,-1.596-.172*j,.343-.128*j),(.987,.242,.175),0)
    bracket(P(.577,-1.179,1.367),.819)

def wreck():
    # A stern with a broken keel, exposed frames and a splintered port rail.
    # Each strake follows the same rising sheer. The forward frames end at
    # different heights so the sea can be seen through the missing planks.
    def rail(x,t,s):
        beamwidth=2.126-.021*(x-.72)**2
        z=-1.61+3.43*t+.047*x*x+.076*x
        return P(x,s*beamwidth*(.13+.86*sin(t*1.74)),z)
    beam((-5.3,0,-1.47),(4.25,0,-1.21),.32,.54,3,True,.14)
    for s in (-1,1):
        for j in range(11):
            x=-4.67+.899*j
            high=1 if j>=5 else R(.53,1.17)
            points=[rail(x,high*k/10,s)-Y*s*.128 for k in range(11)]
            for u,v in zip(points,points[1:]):beam(u,v,.217,.211,3,True,.018)
            if j>=5:
                p=rail(x,.98,s)
                post(p,.083,.456,0,False,7)
                orb(p+Z*.47,.099,7,6)
        for j in range(10):
            t=.052+j*.1
            start=-5.06+R(.01,1.94)+max(0,t-.55)*3.15
            if j in (6,8):start+=1.239 if s>0 else .28
            for k in range(10):
                x=4.33-(4.33-start)*k/10
                y=4.33-(4.33-start)*(k+1)/10
                p,q=rail(x,t,s),rail(y,t,s)
                up=(rail(x,t+.013,s)-p).normalized()
                beam(p,q,.136,(rail(x,t+.05,s)-rail(x,t-.05,s)).length*.996,
                     3 if j==2 else 1 if j in (6,9) else 0,True,.278 if k==9 else .018,up)
        for t,w,c in [(.542,.116,9),(.59,.056,7),(.862,.095,7),(1,.194,3),(1.128,.109,1)]:
            for k in range(9):
                x=4.33-k*.816
                offset=Y*s*(.076 if t<1 else 0)
                beam(rail(x,t,s)+offset,rail(x-.816,t,s)+offset,.181,w,c,False,.173 if k==8 else .009)
        for x in (.27,1.49,2.71,3.73):
            p=rail(x,.714,s)+Y*s*.106
            tube([p-Y*s*.073,p+Y*s*.105],.221,11,12)
            hoop(p+Y*s*.132,X*.222,Z*.221,.056,9,16)
        for j in range(3):
            x=1.81+j*.82
            beam(rail(x,.947,-1),rail(x,.947,1),.238,.21,3)
    # Aft transom boards and cap.
    for k in range(10):
        t=k*.1+.05
        beam(rail(4.326,t,-1),rail(4.326,t,1),.182,.346,0 if k%3 else 3)
    for j in range(10):
        y=(j-4.5)*.337
        beam((.18,y,1.6),(4.23,y,2.756),.328,.163,1,True,.105)
    for s in [-1,1]:
        p=P(4.16,1.733*s,3.13)
        post(p,.092,.74,3,False,7)
        lantern(p+Z*.994,.937)
    # A sprung mainmast and a yard slung by a pair of stays.
    heel=P(.56,0,-1.43)
    mast=P(.036,.102,7.83)
    tube([heel,heel.lerp(mast,.91),mast],[.264,.163,.148],0,11,True)
    for j in range(7):
        t=j/7
        a=mast+direction(j,7)*.072
        beam(a-Z*.193,a+Z*R(.079,.465),.081,.078,1,False,.071)
    for t in [.35,.403,.844,.872,.929]:
        p=heel.lerp(mast,t)
        tube([p,p+Z*.12],.212 if t>.5 else .275,9,10)
    joint=heel.lerp(mast,.86)
    arm=P(.847,.49,-.166).normalized()
    out=arm.cross(Z).normalized()
    tube([joint-arm*3.638,joint,joint+arm*3.33],[.087,.149,.096],0,10)
    for side in (-1,1):
        end=joint+arm*(3.017*side)
        hawser(mast-Z*.22,end,.155)
        hawser(end,rail(3.72 if side>0 else -3.71,.956,side),.431)
        for j in range(3):hawser(mast-Z*.69,rail(1.18+j*.711,.986,-side),.099)
    # Salt-eaten canvas. Narrow battens have independent tears and a rolled hem.
    def fabric(u,v):
        return joint+arm*u+out*(.12+.63*sin(pi*.799*v)+.066*sin(6.54*u))-Z*(.086+v*2.61)
    for j in range(23):
        u=-2.975+.251*j
        if j in (4,17):continue
        h=R(.422,.838) if j%7!=0 else .311
        if 8<j<15:h+=.158
        rings=[]
        for k in range(9):
            v=k*h/8
            a=fabric(u,v)
            b=fabric(u+.254,v*(1+.159*sin(j*2.48)))
            rings.append([a,b,b-out*.016,a-out*.016])
        sweep(rings,10 if j not in (1,21) else 14,False,True)
    # Set the entire ship down by the bow, listing toward starboard.
    lean=Matrix.Rotation(-.196,3,'Y') @ Matrix.Rotation(.271,3,'X')
    for part in (kit.body,kit.detail):
        part.v[:]=[lean @ p-Z*.681 for p in part.v]
    lanterns[:]=[(*(lean @ P(x,y,z)-Z*.681),w) for x,y,z,w in lanterns]
