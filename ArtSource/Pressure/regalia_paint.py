"""Light masks for the atlas. Work in sRGB bytes. Unity applies the HDR multiplier."""
import json
import numpy as np
from scipy.ndimage import distance_transform_edt

def sat(x):return x.clip(0,1)

def illuminate(out,tier,ids,rgb,emission,ao,p,m,edge):
    colors=np.array([[255,10,12],[185,9,255],[155,6,255],[134,15,255],
                     [0,186,255],[15,226,221],[9,163,255]],dtype='f')
    hue=colors[tier-2]
    lamp=hue if tier<8 else np.array([255,127,12])
    heart=np.array([255,91,31]) if tier==2 else lamp*.52+np.array([113,110,93])
    emission[:]=0
    glass=ids==9
    d=sat((distance_transform_edt(glass)-3)/34)
    rgb[glass]=lamp*.75+70*d[glass,None]
    emission[glass]=lamp*.59+(heart-lamp*.59)*d[glass,None]**1.6
    jewel=ids==12
    # Warm the light facets, with dark saturated faces framing the edges.
    intensity=sat((edge-.28)*1.6+.1*m)
    rgb[jewel]=hue*.66+intensity[jewel,None]*78
    emission[jewel]=hue*(.42+intensity[jewel,None]*.52)
    rgb[ids==14]=hue*.6+102
    emission[ids==14]=hue*.59+115
    rgb[ids==15]=hue*.46
    emission[ids==15]=hue*.52
    # Tiny gilded fissures on the dark armour, with restraint on the gloves.
    vein=sat(1.0-abs(p+.16*m)*16)*sat((m*.55+p*.43+.43-1.04)*3)
    vein*=((ids==0)|(ids==1))*ao
    rgb+=(np.array([255,169,49])-rgb)*vein[...,None]*.92
    # Blown glass chambers and star sparks, painted flat on unrolled barrel UVs.
    for tag,x,y,w,h,rot in json.loads((out/'layout.json').read_text()):
        yy,xx=np.mgrid[-4:h+4,-4:w+4]
        u=(xx+.5)/w
        v=(yy+.5)/h
        if rot:u,v=1-v,u
        zone=np.s_[len(rgb)-y-h-4:len(rgb)-y+4,x-4:x+w+4]
        u=u[::-1];v=v[::-1]
        if tag=='tank':
            wave=u*2*np.pi
            shiver=np.sin(9*wave+v*7)+.52*np.sin(13*wave-v*12)
            flame=sat(1-v*1.43+.135*shiver)
            # Intersect diagonal strokes to form a rising diamond lattice.
            steps=(abs(np.sin(wave*6+.19*shiver))+v*2.9)
            glint=sat(1-abs(steps-1.07)*9)*.37
            sparks=sat(1-abs(np.sin(wave*8+v*6+.08*shiver))*8)*sat((np.cos(v*31-8*wave)-.68)*4)
            glint+=sparks*sat(1-v)*.81
            hot=sat((flame-.64)*3)
            strength=sat(flame**2+.5*glint+hot*.52)
            rgb[zone]=[9,13,24]+hue*(.1+.49*strength[...,None])+sat(np.cos(8*wave)-.89)[...,None]*240
            emission[zone]=hue*(.037+.91*strength[...,None])+hot[...,None]*65+glint[...,None]*63
        else:
            # Curled breaking waves stitched across the broad front UV of each pennant.
            t=u*2.05
            crest=np.zeros_like(v)
            for i in range(3):
                base=.65+i*.102
                start=.6 if i!=1 else .29
                for a in np.linspace(-2.7,3.9,95):
                    r=.22*(1-(a+2.7)/7.25)
                    px=start+r*np.cos(a)
                    py=base+.54*r*np.sin(a)
                    crest=np.maximum(crest,sat(1.35-np.hypot((t-px)*.59,v-py)/(.016+.043*r)))
                crest=np.maximum(crest,sat(1-abs(v-base-.035*np.sin(t*8+i*.85))/.027))
            crest*=sat((t-.045)*18)*sat((.96-t)*18)
            rgb[zone]+=hue*crest[...,None]*.39+crest[...,None]*39
            emission[zone]=hue*crest[...,None]*(.32 if tier<=4 else .18)
