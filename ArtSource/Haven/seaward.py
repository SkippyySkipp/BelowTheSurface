"""Exterior screen over the back of the aquarium. Origin at the sill, +Y to sea."""
from residences import P, plank, arch, rose, cloth, tube, X, Y, Z, kit, LR, post, lantern, fern
from math import pi, sin, cos

def loggia():
    # Shiplap, projecting sill, gold-edged navy fascia and flared eaves.
    for j in range(14):
        plank(0,.074,.127+j*.282,12.91,.141,.279,1 if j%4==2 else 0,True)
    for z,h,d,c in [(0,.26,.38,3),(.21,.174,.45,0),(.347,.043,.47,7),
                    (3.47,.156,.47,0),(3.589,.038,.46,7),(3.79,.369,.39,2),
                    (3.985,.049,.44,7),(4.06,.119,.73,0)]:
        plank(0,.185,z,13.07,d,h,c,True)
    # Carved rosette on a navy roundel. Reverse both axes to preserve winding.
    for j in range(10):
        plank((j-4.5)*.286,.18,1.943,.282,.126,3.013,2,True)
    for s in LR:
        for x in [1.38,3.893,6.38]:
            p=P(s*x,.272,.279)
            post(p,.148,3.26,0,True,10)
            for z,r,t,c in [(0,.206,.39,3),(.38,.196,.057,7),(.445,.17,.126,1),
                            (2.269,.162,.046,7),(2.839,.169,.058,7),(2.89,.193,.27,0)]:
                post(p+Z*z,r,t,c,True,10)
            # Curved steel bracket above the projecting lantern.
            tube([p+Z*2.656,p+Y*.191+Z*2.94,p+Y*.403+Z*2.98,p+Y*.455+Z*2.873],.032,11,7)
            lantern(p+Y*.455+Z*2.547,1.042)
        for x in (2.64,5.14):
            q=P(s*x,.19,2.388)
            # Small panes below a fanlight, with raised frames and a brass key.
            cloth(22,lambda:plank(q.x,.178,1.619,2.139,.046,1.564,2))
            for k in range(11):
                dx=(k-5)*.189
                height=.743*(1-(dx/1.07)**2)**.5
                cloth(22,lambda:plank(q.x+dx,.178,q.z+height*.5,.186,.043,height,2))
            arch(q,-X,1.086,.817,.139,0,True)
            for k in range(1,6):
                a=k*pi/6
                tube([q+Y*.046,q+Y*.046+X*1.034*cos(a)+Z*.756*sin(a)],.023,1,6)
            for dx in (-1.068,-.384,.384,1.068):
                plank(q.x+dx,.244,1.65,.086,.093,1.623,0,True)
            for z,w,c in [(.832,.134,1),(1.611,.065,0),(2.38,.087,1)]:
                plank(q.x,.255,z,2.213,.16,w,c,True)
            plank(q.x,.387,.682,2.134,.46,.355,0,True)
            plank(q.x,.626,.744,2.164,.047,.064,7,True)
            for k in range(5):
                fern(P(q.x+(k-2)*.405,.486,.827),.363+.092*cos(k*2))



def compass():
    tube([P(0,-.203,0),P(0,-.136,0)],.983,0,40,True)
    parts=[(m,len(m.v)) for m in (kit.body,kit.detail)]
    rose()
    for m,idx in parts:
        for v in m.v[idx:]:
            q=(v-P(0,-7.372,4.03))*1.226
            v.xyz=P(-q.x,-q.y,q.z)

def outcrop():
    # A cluster rather than a long retaining wall. The side islets need a broad
    # level crown under the optional flower garden and the lighthouse.
    from residences import rock, R
    from finery import branches
    tube([P(0,0,z) for z in (-4.86,-1.21,-.33,-.068,.008)],
         [2.84,2.76,2.56,2.29,2.16],5,13,True,.044)
    for j in range(9):
        a=j*pi*2/9
        p=P(cos(a),sin(a),0)
        r=R(1.74,2.32)
        z=R(-.56,-.08)
        rock(p*r-P(0,0,3.84),R(.53,1.08),3.84+z,4 if j%3 else 5,True)
        if j%3!=0:
            rock(p*(r+.739)-P(0,0,3.47),R(.49,.83),2.74+z,5,True)
        if j%2==0:
            fern(p*1.89+P(0,0,-.08),R(.67,1.08))
    for dx in (-.98,.83):
        fern(P(dx,1.42,-.11),.866)
    branches(P(.49,1.61,0),.638)
