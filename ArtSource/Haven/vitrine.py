"""Saltglass harbour museum. Rolled walnut and brass, face to -Y."""
from soundings import *

def profile(w,d,r,z):
    loop=[]
    for i,(x,y) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
        for k in range(7):
            a=pi*.5*(i+k/6)
            loop.append(P(x*(w-r)+r*cos(a),y*(d-r)+r*sin(a),z))
    return loop

def mould(p,w,d,r,h,c,solid=False):
    rim=min(.021,h*.19)
    lines=[(0,-rim),(rim*.34,-rim*.27),(rim,0),(h-rim,0),(h-rim*.36,-rim*.21),(h,-rim)]
    sweep([[p+v for v in profile(w+t,d+t,r+t,z)] for z,t in lines],c,solid,True)

def vitrine():
    # A rolled moulding on the apron masks the tenons on the turned legs.
    for i,(z,c,w,h) in enumerate(((.779,1,1.127,.071),(.833,7,1.147,.049),(.867,0,1.161,.099),
            (.956,9,1.184,.029),(.98,0,1.199,.047),(1.015,7,1.197,.018),(1.03,11,1.166,.029))):
        mould(Z*z,w,.341+w-1.127,.129,h,c,i in (0,2,4))
    for s in (-1,1):
        for j in (-1,1):
            p=P(s*.967,j*.218)
            tube([p+Z*z for z in (0,.028,.047,.075,.131,.194,.268,.63,.676,.733,.793,.809)],
                 [.114,.123,.115,.084,.076,.109,.078,.061,.091,.112,.097,.086],1,26,True)
            for z,r,h in ((.044,.122,.029),(.14,.088,.037),(.23,.103,.024),(.61,.068,.033),(.702,.113,.026)):
                post(p+Z*z,r,h,7,False,24)
            for k in range(9):
                d=X*sin(tau*k/9)+Y*cos(tau*k/9)
                tube([p+Z*z+d*r for z,r in ((.269,.079),(.29,.079),(.571,.064),(.595,.064))],.0056,9,7)
        beam(P(.97*s,-.231,.229),P(.97*s,.231,.229),.082,.138,0)
        tube([P(.967*s,0,.249),P(.91*s,0,.524),P(.657*s,0,.773)],[.035,.027,.032],7,15)
    beam(P(-.965,0,.244),P(.965,0,.244),.109,.122,1)
    for side in (-1,1):
        for front in (-1,1):
            p=P(side*1.089,front*.29,1.039)
            post(p,.017,.723,9,True,12)
            for z in (.004,.052,.615,.673):
                post(p+Z*z,.029,.037,7,False,20)
            orb(p+Z*.726,(.047,.047,.066),7,18)
        tube([P(side*1.089,-.291,1.736),P(side*1.089,.291,1.736)],.021,7,12)
        for front in (-1,1):
            tube([P(side*1.092,front*.289,1.549),P(side*1.054,front*.289,1.645),
                  P(side*.937,front*.289,1.731)],[.016,.021,.013],7,10)
    for front in (-1,1):
        tube([P(-1.093,front*.29,1.736),P(1.093,front*.29,1.736)],.019,7,14)
    for centre in (-.817,0,.817):
        span=.177 if centre else .291
        plate=P(centre,-.412,.914)
        for y,c,k in ((0,7,1),(-.007,11,.9)):
            beam(plate-X*span*k+Y*y,plate+X*span*k+Y*y,.014,.109*k,c,False)
        for s in (-1,1):lug(plate+X*s*(span-.013)-Y*.012,.007,7)
        if not centre:continue
        for s in (-1,1):
            path=[P(s*(span+.043+k*.044),-.409,.914+.028*sin(k*.617)) for k in range(7)]
            tube(path,.0052,7,9)
            orb(path[-1],.014,7,11)
    for x in (-.819,.819):
        p=X*x+Z*1.057
        for h,r,d,c in ((0,.178,.013,7),(.012,.163,.052,0),(.061,.173,.014,7),(.072,.159,.018,11)):
            post(p+Z*h,r,d,c,False,36)
    # A cradle for a survey replica, an engraved post for a trophy.
    for s in (-1,1):
        p=P(s*.819,0,1.143)
        post(p,.03,.132,7,False,17)
        post(p+Z*.073,.037,.021,9,False,22)
        post(p+Z*.116,.091,.016,7,False,32)

def spindle():
    post(P(0,0),.011,.136,7,True,16)
    for z,r,h in ((-.013,.037,.021),(.009,.018,.018),(.088,.018,.011)):
        post(Z*z,r,h,9,False,21)

def dome():
    # The rolled rim and vertical mullions stay solid. Material swapped to glazing in Unity.
    sweep([profile(w,d,r,z) for w,d,r,z in ((1.081,.283,.052,1.049),(1.081,.283,.052,1.708),
          (1.079,.281,.052,1.721),(1.067,.269,.043,1.731))],10,True,True)
    for front in (-1,1):tube([P(-1.062,.27*front,1.729),P(1.062,.27*front,1.729)],.003,10,7)
