"""Original transient, shoal voice and weather cues; hand-drawn field icons."""
from pathlib import Path
from PIL import Image, ImageDraw
import numpy as np, wave
root=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources'
rng=np.random.default_rng(47)
fs=32000
for name,duration in [('SurfThunder',4.2),('VeilSong',4.1),('VeilCry',1.9),('FalseVoice',1.5),('ReelSteel',.68),('Edge',.32),('Patch',.6)]:
 t=np.arange(int(fs*duration))/fs
 def osc(hz):return np.sin(np.cumsum(hz+t*0)*(np.pi*2/fs))
 def wind(w):
    n=rng.normal(size=len(t))
    return np.convolve(n,np.ones(w)/np.sqrt(w),'same')
 if name=='SurfThunder':
    s=(wind(110)*(.62+.36*osc(2.1))*np.exp(-.64*t)+wind(7)*np.exp(-18*t)+.4*wind(60)*np.exp(-6*abs(t-.43))+.25*osc(35+50*np.exp(-3*t))*np.exp(-.75*t))
 elif name=='VeilSong':
    f=342+6*osc(5.2)+26*osc(.35)+48*np.tanh((t-1.84)*5)
    s=(osc(f)+.58*osc(f*1.496)+.3*osc(f*2.008)+.14*osc(f*.492)+.053*wind(21))*(.55+.4*osc(.62))
 elif name in ('VeilCry','FalseVoice'):
    f=105+396*np.exp(-1.8*t)+204*np.sin(5*t)**2+24*osc(33)
    if name=='FalseVoice':f*=.56+.14*np.sign(osc(9))
    s=np.tanh((osc(f)+.71*osc(f*1.43)+.36*osc(f*2.37)+.22*wind(15)+.5*osc(f*.25))*1.4)*np.exp(-1.2*t)
 elif name=='Patch':
    s=wind(11)*.3*np.exp(-7*t)+.45*osc(495+165*(t>.2))*np.sin(np.pi*t/duration)**2
 else:
    s=(wind(9)*.7+.42*osc(330+760*t/duration)+.21*osc(724+900*t))*np.sin(np.pi*t/duration)**3
 dry=s.copy()
 for m in range(1,7):
    lag=int(fs*.093*m)
    if lag<len(s):s[lag:]+=dry[:-lag]*.53**m
 s*=np.clip(t/(.53 if name=='VeilSong' else .013),0,1)*np.clip((duration-t)/min(.55,duration*.26),0,1)
 with wave.open(str(root/'DiveSounds'/(name+'.wav')),'wb') as file:
    file.setparams((1,2,fs,len(t),'NONE',''))
    file.writeframes(np.int16(29200*s/np.max(abs(s))).tobytes())
for i in range(8):
 im=Image.new('RGBA',(256,256))
 d=ImageDraw.Draw(im)
 dark='#102034'; brass='#ffbd56'; foam='#dcfffb'; jade='#42cdbc'
 if i<4:
    c=['#ab4344','#1874ae','#139b7c','#8e60c1'][i]
    d.rounded_rectangle((81,26,175,102),14,dark,brass,11)
    d.rounded_rectangle((19,56,237,220),34,dark,dark,9)
    d.rounded_rectangle((25,61,231,208),29,c,foam,6)
    d.line((32,124,224,124),dark,10)
    for x in (49,188):d.rounded_rectangle((x,107,x+18,141),5,brass,dark,4)
    d.ellipse((81,79,175,173),dark)
    d.rectangle((115,91,141,161),foam);d.rectangle((93,113,163,139),foam)
    for j in range(i+1):
        x=120-(i*11)+j*22
        d.rectangle((x,183,x+15,193),brass)
 elif i in (4,5):
    # Separate silhouettes at hotbar size. Measurements in blade space.
    from math import sqrt
    def p(u,v):return (128+(u+v)/sqrt(2),128+(v-u)/sqrt(2))
    def facet(c,*points):d.polygon([p(*q) for q in points],c)
    def band(a,b,w,c):facet(c,(a,-w),(b,-w),(b,w),(a,w))
    sea='#115671'; gold='#cf752e'; shine='#fff2b1'
    if i==4:
        facet(dark,(-34,-31),(62,-34),(153,-20),(97,22),(60,34),(-34,34))
        facet(foam,(-31,-24),(61,-27),(139,-16),(92,15),(58,27),(-31,27))
        facet('#64a6c4',(-31,2),(65,0),(139,-16),(92,15),(58,27),(-31,27))
        facet(sea,(-27,-8),(89,-9),(38,6),(-27,10))
        facet(jade,(-25,-4),(56,-6),(-25,5))
        for a in range(6,49,13):facet(dark,(a,30),(a+3,20),(a+10,30))
        base=-32
    else:
        base=36
        for s in [-1,1]:
            facet(dark,(23,56*s),(62,43*s),(103,16*s),(85,0),(60,18*s))
            facet(foam,(40,45*s),(61,36*s),(92,13*s),(71,18*s))
        facet(dark,(22,-21),(77,-29),(158,0),(77,29),(22,21))
        facet(foam,(24,-15),(76,-21),(146,0),(76,21),(24,15))
        facet('#559bba',(24,0),(146,0),(76,21),(24,15))
        facet(sea,(27,-7),(98,0),(27,7))
        facet(jade,(32,-3),(80,0),(32,4))
    w=20 if i==4 else 13
    band(-141,base,w+5,dark)
    band(-135,base,w,sea)
    band(-135,base,w-7,jade)
    for k in range(-117,base-9,14):
        facet(dark,(k,-w),(k+8,-w),(k+1,w),(k-7,w))
    for lo,hi in [(-143,-119),(base-25,base-7)]:
        band(lo-4,hi+4,w+6,dark);band(lo,hi,w+1,gold);band(lo,hi-6,w+1,brass);band(lo+1,lo+5,w+1,shine)
    r=48 if i==4 else 27
    band(base-10,base+12,r+6,dark);band(base-5,base+6,r,brass);band(base+2,base+6,r,shine)
    d.ellipse((*p(base,-12)[:1],p(base,-12)[1],*p(base,12)),dark)
    d.ellipse((*p(base,-7),*p(base,7)),jade)
 else:
    if i==7:
        d.arc((18,21,234,237),20,317,jade,15)
        d.polygon([(223,23),(172,35),(220,80)],jade)
    if i==6:
        for k in range(3):d.line((15,142-k*30,64+k*17,93-k*47),jade,11)
    d.line((34,222,160,96),dark,37);d.line((34,222,160,96),brass,22)
    for x in range(47,103,13):d.line((x-10,245-x,x+10,267-x),jade,9)
    d.polygon([(87,136),(134,171),(200,108),(231,24),(146,67)],dark)
    d.polygon([(94,135),(133,161),(191,104),(226,31),(149,74)],foam)
    d.polygon([(117,148),(133,161),(191,104),(226,31)],'#68a9b8')
    d.line((114,143,204,53),dark,5);d.line((73,111,150,188),brass,16)
 im.resize((96,96),Image.Resampling.LANCZOS).save(root/'Abyss'/f'Kit{i}.png')
