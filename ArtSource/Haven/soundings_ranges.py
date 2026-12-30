"""Striated, overlapping mountain ranges. Modelled at the central chart scale.
Each ridge retains its own elevation channel for snow, thaw and evening haze.
"""
from soundings_tools import *

spines=[
    [(0,.08),(.21,.37),(.31,.52),(.47,.99),(.59,.86),(.66,.55),(.77,.62),(.93,.28),(1,0)],
    [(0,.02),(.11,.31),(.22,.52),(.38,.88),(.56,.53),(.67,.92),(.73,.94),(.87,.32),(1,0)],
    [(0,0),(.12,.28),(.26,.34),(.32,.53),(.46,.48),(.53,.71),(.77,.94),(.87,.53),(.96,.24),(1,0)],
    [(0,.01),(.21,.76),(.38,.92),(.57,.57),(.64,.38),(.79,.47),(.89,.22),(1,0)],
    [(0,0),(.14,.37),(.21,.53),(.39,.41),(.47,.78),(.62,.87),(.68,.66),(.78,.56),(.86,.29),(1,0)],
    [(0,0),(.12,.24),(.25,.51),(.33,.49),(.41,.94),(.56,.77),(.69,.53),(.75,.61),(.9,.22),(1,0)]]

def ridge(index,kind,centre,size,columns,rows):
    v=[];f=[];c=[];detail=[]
    knots=spines[index%6]
    phase=index*.842+kind*3.56
    def rand(x,z):
        return fields.noise(V(x,z,phase+1),noise_basis='PERLIN_ORIGINAL')
    for j in range(columns+1):
        u=j/columns
        a,b=next((left,right) for left,right in zip(knots,knots[1:]) if left[0]<=u<=right[0])
        t=(u-a[0])/(b[0]-a[0])
        y=a[1]+(b[1]-a[1])*(.73*t+.27*t*t*(3-2*t))
        y+=rand(u*17,3)*.062+rand(u*42,7)*.031+rand(u*134,11)*.021
        for k in range(rows+1):
            r=k*2/rows-1
            spine=.12*sin(8*u+phase)+.07*cos(28*u-phase)
            along=u+.038*r*sin(7*u+phase)+.016*rand(u*9,r*2.2)
            spur=sin(37*along+phase)*.3+rand(along*27,1.2*r)
            chip=rand(along*81,3*r)*.068+rand(along*164,6*r)*.04
            pinch=abs(r)**(.85+.13*spur)
            slope=max(0,1-pinch)
            wind=1 if kind>=-1 else .47
            elevation=(y*slope+.18*spur*wind*sin(pi*pinch)+chip*slope*wind)
            elevation*=min(1,u*18,(1-u)*18)
            elevation-=.064*abs(r)**6+.017
            X=r+spine*slope+.082*spur*sin(pi*pinch)
            v.append(Vector(centre)+V(X*size[0],elevation*size[1],(2*along-1)*size[2]))
            c.append(tint('58636d' if kind>=-1 else '35503a',max(.3,.9+.25*elevation+.15*spur)))
            detail.append(elevation)
            if j and k:
                q=len(v)-1
                f.append((q-rows-2,q-1,q,q-rows-1))
    ob=mesh(('Knee','Fell','Glacier','Meadow','Crown')[kind],v,f,c,1,detail=detail)
    ob['horizon']=kind

def build(i):
    group=i-23
    # Scale in real metres. Unity fits these to each seeded passage segment.
    ridge(group+2,-1,(326,0,167),(274,182,506),92,20)
    ridge(group,0,(0,0,0),(213,161,400),161,38)
    ridge(group+4,-4,(-162,0,98),(156,74,313),72,15)
    ridge(group+1,-2,(-235,0,-152),(103,53,318),88,17)
