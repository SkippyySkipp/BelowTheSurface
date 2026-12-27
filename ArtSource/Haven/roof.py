"""Saltglass Lodge. Carved gables, braced portico and a continuous double roof."""
from veranda import *

def nave(x):
    return 3.40+2.68*(1-min(1,abs(x)/3.79))**1.55

def wing(y):
    return 5.61-abs(y-2.98)*(.266 if y<2.98 else .282)

def rose():
    # Eight separate, faceted brass points on a turned, pinned wheel.
    centre=V((0,-7.372,4.03))
    for r,d,w,c in [(.801,.022,.073,0),(.75,.085,.033,7),(.64,.079,.027,7)]:
        hoop(centre-Y*d,X*r,Z*r,w,c,48)
    tube([centre+Y*.19,centre+Y*.024],.72,3,40)
    for j in range(32):
        d=X*sin(j*pi/16)+Z*cos(j*pi/16)
        p=centre+d*.703-Y*.103
        if j%4:
            tube([p-d*.048,p+d*.014],.01,7,5)
        else:
            orb(p,.028,7,7)
    p=centre-Y*.146
    for k in range(8):
        a=X*sin(pi*k/4)+Z*cos(pi*k/4)
        cross=Y.cross(a)
        length=.656 if k%2 else (.903 if k%4 else .962)
        w=.124 if k%2 else .173
        base=p+a*(.188 if k%2 else .095)+(Y*.064 if k%2 else V())
        # A folded diamond with a heavy raised spine, tapering to a fine tip.
        sweep([[q-cross*w*r,q-Y*.129*r,q+cross*w*r,q+Y*.047*r]
            for q,r in ((base-a*.071,.62),(base,1),(p+a*length,.028))],7,False)
    tube([p-Y*t for t in (.034,.157,.192)],[.165,.131,.089],7,14)
    orb(p-Y*.189,.071,9,10)

def portico():
    # Broad arc from continuous laminations, in front of the inner lintel.
    for y in (-6.62,-5.34):
        for s in (-1,1):
            p=V((2.21*s,y,.18))
            beam(p,p+Z*3.798,.431,.442,0)
            for z,w,h,c in [(0,.554,.217,3),(.21,.513,.073,11),(.28,.482,.074,0),
                    (3.09,.497,.092,0),(3.214,.547,.175,3),(3.42,.556,.218,0)]:
                box(p+Z*(z+h/2),(w,w,h),c,False)
            binding(p+Z*.833,.297,4,.039)
            binding(p+Z*.281,.293,2,.036)
            path=[V((s*(.33+1.845*cos(i*pi/26)),y,2.07+1.471*sin(i*pi/26))) for i in range(14)]
            spar(path,.285,.247,0,up=Y)
            spar([q-Y*.146-Z*.043-X*s*.081 for q in path],.064,.048,1,up=Y)
            spar([q-Y*.18-Z*.071-X*s*.095 for q in path],.022,.018,7,up=Y)
            hook=[V((s*(1.637+.23*cos(t)*r),y-.16,3.358+.199*sin(t)*r))
                  for t,r in [(j*.318,1.23-.049*j) for j in range(22)]]
            tube(hook,.037,9,6)
            if y< -6:
                bracket(p-Y*.184+Z*1.935,1.18,0)
                beam(p+Z*3.611+Y*1.62,p+Z*3.611-Y*.786,.311,.328,0,False)
                box(p+Z*3.607-Y*.8,(.248,.039,.235),1,False)
                orb(p+Z*3.61-Y*.824,.052,11,7)
                for j in range(11):
                    box((s*2.21,-5.922,.382+j*.298),(.208,1.22,.297),3,False)
                # Outboard knee and veranda lintel.
                spar([p+V((s*(1-cos(t))*1.14,0,2.023+sin(t)*1.018)) for t in
                    [i*pi/20 for i in range(11)]],.209,.182,0,up=Y)
                beam(p+Z*3.1,p+Z*3.1+X*s*1.618,.277,.225,0,False)
            # Timber infill in the two spandrels.
            for j in range(16):
                x=.35+(j+.5)*.112
                z=2.075+1.47*math.sqrt(max(0,1-((x-.33)/1.845)**2))
                beam((s*x,y+.092,z),(s*x,y+.092,3.772),.114,.14,3,False)
        box((0,y,3.676),(4.87,.311,.263),0,False)
        box((0,y-.169,3.698),(4.86,.037,.048),1,False)
        box((0,y,3.436),(.863,.244,.23),0,False)
    # Deep-set vertical gable boards behind a king post and curved braces.
    for y in (-6.505,7.315):
        for i in range(-13,14):
            x=.244*i
            h=max(.089,(nave(x) if y<0 else max(wing(y),nave(x)))-3.47)
            beam((x,y,3.46),(x,y,3.46+h),.238,.166,3 if i%4 else 0,False)
        box((0,y,3.619),(6.97,.183,.313),3,False)
        beam((0,y-.178,3.53),(0,y-.178,6.1),.224,.248,0,False)
        for s in (-1,1):
            path=[V((s*1.98*cos(t),y-.195,3.615+1.413*sin(t))) for t in [k*pi/28 for k in range(15)]]
            spar(path,.164,.12,0,up=Y)
    rose()

def wall():
    for s in (-1,1):
        # Inset lighted windows, mullions and panes. Side glazing looks out to sea.
        for j in range(13):
            z=.298+.239*j
            for l,r in ([(2.24,6.46)] if j<4 or j>10 else [(2.24,2.84),(3.98,4.64),(5.77,6.46)]):
                beam((s*l,-5.364,z),(s*r,-5.364,z),.22,.237,3 if j%3 else 0,False)
        for x in (3.402,5.208):
            for dx in (-.602,0,.602):
                post((s*x+dx,-5.38,1.156),.052,1.71,0,False,6)
            for z in (1.18,1.974,2.81):
                box((s*x,-5.41,z),(1.38,.34 if z==1.18 else .145,.103),0,False)
            lantern(V((x*s,-5.03,1.82)),.94)
            tube([(x*s,-5.03,2.15),(x*s,-5.03,2.813)],.018,11,5)
        for x in (4.27,6.32):
            p=V((s*x,-5.54,.18))
            beam(p,p+Z*3.135,.242,.273,0)
            binding(p+Z*.59,.171,3)
            bracket(p+Z*1.544-Y*.08,1.06)
        for y in (-5.32,-2.17,.98,4.18,7.32):
            p=V((s*6.33,y,.181))
            h=wing(y)-.14
            beam(p,p+Z*h,.269,.299,0)
            for z in (.097,h-.28):box(p+Z*z,(.376,.376,.171),3,False)
            beam(p+Z*(h-.94),p+Z*(h-.13)-X*s*.94,.184,.19,0,False)
        for j in range(4):
            beam((6.34*s,-5.33,.313+j*.231),(6.34*s,7.4,.313+j*.231),.231,.23,0,False)
        for z in (1.164,2.841):
            beam((s*6.33,-5.53,z),(s*6.33,7.54,z),.369,.154,0,False)
        for j in range(16):
            y=-5.01+j*.796
            post((s*6.33,y,1.18),.041,1.72,3,False,6)
            h=wing(y)-2.84
            box((s*6.34,y,2.85+h/2),(.235,.793,h),0,False)
        for j in range(17):
            box((s*5.79,7.31,.305+j*.24),(1.39,.211,.239),0,False)
        box((s*3.25,7.31,4.166),(6.52,.219,.398),3,False)

def shingle(a,b,along,width,rise):
    # Overlapping courses with clipped corners and slightly splayed lower lips.
    d=along*width*.5
    start=a+Z*.016
    bottom=b+Z*rise
    rings=[]
    for f,w in [(0,.932),(.93,1),(1,.888)]:
        q=start.lerp(bottom,f)
        rings.append([q-d*w,q+d*w,q+d*w+Z*.047,q-d*w+Z*.047])
    sweep(rings,13,False)

def junction(y):
    # Valley line shared by the planked soffit and the copper flashing.
    return 3.75*(1-max(0,(wing(y)-3.4)/2.68)**(1/1.55))

def roofing():
    # The planks meet in a valley. The uninterrupted decking below the slate
    # closes the former roof openings above the reef and the corner tanks.
    for s in (-1,1):
        def point(x,y):
            return V((s*x,y,max(nave(x),wing(y))))
        ys=[-7.31]+[-5.98+j*.448 for j in range(21)]+[2.98+.5*j for j in range(1,11)]
        for k in range(9):
            rings=[]
            for y in ys:
                x=junction(y)
                a=point(x*k/9,y)
                b=point(x*(k+1)/9,y)
                rings.append([a,b,b-Z*.158,a-Z*.158])
            sweep(rings,3,True)
        for k in range(10):
            x=.376*k
            for j in range(29):
                y=-7.265+.54*j-.27*(k%2)
                y0=max(y,-7.265);y1=min(y+.534,7.91)
                t=min(x+.376*R(1.12,1.187),junction((y0+y1)*.5)+.07)
                if y1-y0<.04 or t<x+.044:continue
                mid=(y0+y1)*.5
                shingle(point(x,mid),point(t,mid),Y,y1-y0,R(.063,.097))
        for y in (-7.28,-6.44,-5.36,-2.151,.978,4.11,7.37,7.82):
            outer=y< -7 or y>7.66
            arc=[point(junction(y)*j/20,y)-Z*.128 for j in range(21)]
            spar(arc,.352 if outer else .24,.31 if outer else .23,0,up=Y)
            if outer:
                spar([p-Y*.163-Z*.108 for p in arc],.067,.064,1,up=Y)
                spar([p-Y*.151+Z*.111 for p in arc],.056,.064,3,up=Y)
                for j in (3,10,18):orb(arc[j]-Y*.182,.035,11,6)
        for j,(a,b) in enumerate(zip(ys[1:],ys[2:])):
            rings=[]
            for y in (a,b):
                inner=V((s*(junction(y)-.036),y,wing(y)))
                outer=V((s*7.21,y,wing(y)))
                rings.append([inner,outer,outer-Z*.16,inner-Z*.16])
            sweep(rings,0,True)
            if a<2.98:a,b=b,a
            section=[V((0,y,wing(y))) for y in (a,b)]
            for k in range(14):
                x=7.21-.546*k-.273*(j%2)
                inside=max(junction(a),junction(b))-.107
                if x<inside+.05:break
                width=min(.536,x-inside)
                mid=X*s*(x-width*.5)
                shingle(section[0]+mid,section[0].lerp(section[1],R(1.12,1.18))+mid,X,width,R(.069,.102))
        for y in (-5.98,7.98):
            for x in (4.24,5.31,6.32,7.18):
                beam((x*s,2.98,wing(2.98)-.18),(x*s,y,wing(y)-.18),.213,.235,0,False)
            beam((2.53*s,y,wing(y)-.094),(7.28*s,y,wing(y)-.094),.259,.212,0,False)
        valley=[point(junction(y),y) for y in ys[1:]]
        tube([p+Z*.061 for p in valley],.176,9,8)
        tube([p-Z*.181 for p in valley],.179,0,8)
        for x in (4.91,6.92):
            path=[V((s*(x+.21*cos(t)),2.98,5.94+.237*sin(t))) for t in [j*.238-3.14 for j in range(19)]]
            tube([V((s*(x-.24),2.98,5.57))]+path,[.145]+[.128-.004*j for j in range(19)],0,8)
        beam((.31*s,2.98,5.713),(7.38*s,2.98,5.713),.273,.163,0,False)
        beam((3.744*s,-7.39,3.327),(3.744*s,-4.78,3.327),.214,.238,0,False)
        # Outer cap boards sit flush with the ends of the scalloped courses.
        for y in (-5.995,7.998):
            beam((s*7.23,2.98,5.65),(s*7.23,y,wing(y)),.153,.197,0,False)
        # Lash the two stepped ends of the main barge board.
        for x in (2.747,3.673):
            q=V((x*s,-7.27,nave(x)-.063))
            tube([q-Y*.208-Z*.176,q-Y*.208+Z*.168],.022,11,6)
    beam((0,-7.57,6.128),(0,8.063,6.128),.334,.245,0,False)
    for s in (-1,1):
        beam((-.324*s,-7.38,5.873),(.214*s,-7.38,6.396),.248,.152,0,False)
