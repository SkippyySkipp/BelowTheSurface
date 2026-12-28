"""The lodge lamp. Dimensions are in metres, relative to the burner.
Adapters choose the material slots and UV layout of their own parent mesh.
"""
from math import tau,cos,sin

def saltglass(p,size,X,Y,Z,turn,rod,hoop,dark,brass,window):
    def form(rows,material):
        turn(p,[(h*size,w*size) for h,w in rows],material)
    form([(-.31,.05),(-.245,.093),(-.21,.177),(-.166,.174)],dark)
    form([(-.197,.186),(-.169,.186)],brass)
    form([(-.169,.143),(.146,.175)],window)
    form([(.134,.194),(.164,.197),(.239,.086),(.275,.074)],dark)
    form([(.145,.206),(.164,.202)],brass)
    form([(.237,.094),(.26,.094)],brass)
    for j in range(6):
        d=X*cos(j*tau/6)+Y*sin(j*tau/6)
        rod(p+size*(d*.15-Z*.17),p+size*(d*.182+Z*.15),.012*size,dark,5)
    hoop(p+Z*.309*size,X*.055*size,Z*.06*size,.014*size,dark,10)
