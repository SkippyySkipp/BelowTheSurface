"""Bake the skin atlas. U runs nose to tail, V wraps from the belly over the back.
Finish packs scar coverage, roughness, and cavity occlusion in linear RGB."""
from pathlib import Path
import numpy as np, cv2, uuid
out=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Resources/Cetaceans'
out.mkdir(exist_ok=True)
N=2048
v,u=np.mgrid[0:N,0:N].astype('f')/N
def sat(x): return np.clip(x,0,1)
def smooth(x):
    a=sat(x)
    return a*a*(3-2*a)
def mix(a,b,t):return a+(b-a)*t[...,None]
def rgb(*a):return np.array(a,'f')
def save(name,signal,srgb=False):
    p=out/(name+'.png')
    cv2.imwrite(str(p),np.flipud(np.uint8(sat(signal/255)*255))[:,:,::-1])
    meta=Path(str(p)+'.meta')
    if not meta.exists():
        t=(out.parent/'GuardianLoot'/('FossilTooth'+('Color' if srgb else 'Normal')+'.png.meta')).read_text()
        meta.write_text(t.replace(t.splitlines()[1],'guid: '+uuid.uuid4().hex).replace('maxTextureSize: 1024','maxTextureSize: 2048'))
def bake(whale,name):
    rng=np.random.default_rng(3192+whale)
    def noise(h,w):
        return cv2.resize(rng.normal(size=(h,w)).astype('f'),(N,N),interpolation=cv2.INTER_CUBIC)
    def band(x,w):return np.exp(-(x/w)**2)
    def step(x,feather=.015):return smooth(.5+x/feather)
    def lay(col,coverage):
        nonlocal paint
        paint=mix(paint,rgb(*col),sat(coverage))
    x=(u-.01)/.98
    a=np.abs(v-.36)/.34
    wash=noise(19,12)*.56+noise(52,24)*.27+noise(240,63)*.17
    strokes=noise(417,51)
    grain=noise(900,830)
    # Compose flowing colour planes around the melon, saddle and tail stock.
    # A low-frequency stroke breaks the edges, keeping their shape at distance.
    wave=wash*.006+strokes*.002
    arc=a+wave
    if whale:
        paint=mix(rgb(26,45,86),rgb(52,122,146),smooth((a+.1)*1.84))
        ridge=.27+.073*np.sin(8*x-.6)+.05*np.sin(18*x)
        lay((25,62,104),step(ridge-arc,.15)*.94)
        lay((64,146,166),band(a,.155)*.48)
        lay((15,42,83),band(arc-ridge-.008,.036)*.5)
        lay((107,193,189),band(arc-ridge-.05,.037)*.66*step(x-.20,.15))
        chin=.57+.09*np.sin(8*x-1.25)+.021*np.sin(18*x+.3)+.13*step(x-.69,.2)
        lay((18,45,78),step(arc-.457,.085))
        lay((62,132,148),step(arc-chin+.054,.08))
        lay((174,215,209),step(arc-chin+.016,.05))
        lay((245,232,198),step(arc-chin,.024)*smooth((a-.48)*2.7))
        low=step(a-.515,.08)*step(.595-x,.09)*step(x-.018,.03)
        fold=(1-a)*(37+4*np.sin(5*x))+.016*wash
        grooves=low*(.5-.5*np.cos(2*np.pi*fold))**.38
        lay((28,68,91),low*(1-grooves)**2*.8)
        lay((255,245,204),low*band(np.sin(np.pi*(fold-.22)),.34)*.24)
        relief=(grooves-low)*2.4
        # Crest at the shoulders, echoing the taper of the long white flippers.
        for j in range(3):
            curve=.45-.092*band(x-.475-j*.045,.118)+j*.041
            lay((96,195,194),band(arc-curve,.02-j*.004)*band(x-.474-j*.07,.11)*.82)
    else:
        paint=mix(rgb(31,62,105),rgb(79,170,190),smooth((a-.045)*2.56))
        lay((73,151,186),band(a,.14)*.73)
        cape=.38+.078*np.sin(8*x-1.45)-.14*band(x-.205,.092)+.034*np.sin(17*x)
        lay((22,54,97),step(arc-cape+.088,.12)*.91)
        lay((66,155,180),step(arc-cape+.008,.033))
        lay((116,212,206),band(arc-cape-.018,.021)*.83)
        belly=.556+.108*np.sin(9*x-1.81)-.071*band(x-.32,.089)
        lay((166,217,212),step(arc-belly+.024,.105))
        lay((254,235,198),step(arc-belly,.04))
        # Warm facial patch and a dark stripe connecting the eye to the flipper.
        lay((255,198,135),band(a-.574,.067)*band(x-.152,.09)*.64)
        mask=.452+(x-.165)*.84
        lay((19,56,89),band(arc-mask,.042)*band(x-.201,.092))
        lay((31,72,99),step(.098-x,.03)*step(.5-arc,.02))
        lay((108,193,199),step(.098-x,.035)*step(.30-arc,.12))
        lay((255,242,209),band(arc-.466+.043*np.sin(x*14),.021)*band(x-.596,.117)*.9)
        relief=np.zeros_like(a)
    eye=.258 if whale else .153
    orbit=band(x-eye,.038)*band(a-.45,.081)
    lip=band(a-.50,.011)*step(eye-x,.06)
    lay((16,34,58),orbit*.91+lip*.85)
    # Tapered speckle clusters along the sweep of the back. Larger than pores.
    freckle=np.zeros_like(u)
    for side in (-1,1):
        for j in range(12 if whale else 7):
            at=rng.uniform(.088 if whale else .25,.89)
            level=rng.uniform(.08,.35) if whale else rng.uniform(.18,.31)
            for k in range(21 if whale else 9):
                xx=rng.normal(at,.026)
                yy=level+.045*np.sin(xx*18)+rng.normal(0,.037)
                r=rng.uniform(.0011,.006 if whale else .0043)
                cv2.ellipse(freckle,(int((.01+.98*xx)*N),int((.36+side*yy*.34)*N)),
                    (int(r*N*1.21),int(r*N*.96)),int(16*side*np.cos(xx*18)),0,360,float(rng.uniform(.26,1)),-1)
    freckle=cv2.GaussianBlur(freckle,(7,7),1.2)
    lay((161,229,216),freckle*sat(.81+.34*wash+.05*strokes)*(.81 if whale else .53))
    # The shadow sweeps from the brow into the root of each flipper.
    socket=band(x-eye,.026)*band(a-.456,.063)
    lay((18,46,70),socket*.58)
    shoulder=band(x-(.349 if whale else .281),.055)*band(a-.61,.071)
    lay((32,74,102),shoulder*.43)
    relief+=freckle*.46
    paint+=(wash*9+strokes*2.5+grain*1.05)[:,:,None]
    # Each foil gets its own top and underside island with chordwise gradients.
    for role in range(3):
        y0=.716+role*.064
        region=(v>=y0)&(v<y0+.064)
        chord=sat((v[region]-y0-.006)/.052)
        h=u[region]
        span=sat(((h% .5)-.018)/.464)
        underside=(h>.5).astype('f') if role else 0
        w=wash[region]
        light=band(chord-.27,.28)*.48+.22*span+.13*w
        base=mix(rgb(21,45,85),rgb(60,147,172),sat(light))
        edge=.074+.19*span+.047*np.sin(span*6)+w*.014
        if whale and role==1:
            edge=.49+.19*span+.08*np.sin(span*11)+w*.028
        white=step(edge-chord,.054)*(.88 if whale and role else .4)
        if role:white=sat(white+underside*step(.94-chord,.11)*(.88 if whale else .52))
        if role==0:white*=span*.58
        base=mix(base,rgb(222,237,210) if whale else rgb(140,225,219),white)
        if role==1:
            # Blend the shoulder into a pale blade with a dark, broken trailing margin.
            root=step(.17+.087*chord+w*.023-span,.14)
            base=mix(base,rgb(37,74,103) if whale else rgb(71,148,168),root*.94)
            if whale:
                mud=step(noise(96,146)[region]+.62*w-1.33,.73)
                base=mix(base,rgb(39,98,122),mud*.66*step(span-.26,.08))
                base=mix(base,rgb(90,158,165),band(chord-.21-.038*np.sin(span*13),.056)*.35*step(span-.2,.16))
                base=mix(base,rgb(39,76,107),step(chord+.045*w-.93,.08)*.85)
        stripes=band(chord-edge-.055,.032)*smooth(span*3)
        base=mix(base,rgb(76,186,183),stripes*.75)
        paint[region]=base+(w*6+grain[region]+strokes[region]*2)[:,None]
        relief[region]=.36*stripes
    cuts=np.zeros_like(u)
    for i in range(12 if whale else 6):
        cx=rng.uniform(.31,.79);cy=rng.choice([.19,.53])+rng.uniform(-.038,.052)
        dx=rng.uniform(.018,.046);dy=rng.choice([-1,1])*rng.uniform(.022,.044)
        for j in range(rng.integers(2,4)):
            points=np.array([(cx+t*dx,cy+j*.004+t*dy+.006*np.sin(t*np.pi)) for t in np.linspace(.04*j,1-.1*j,20)])
            cv2.polylines(cuts,[np.int32(points*N)],False,float(rng.uniform(.47,.97)),2)
    scars=cv2.GaussianBlur(cuts,(5,5),.9)
    if whale:lay((203,228,210),scars*.61)
    height=relief+grain*.016+strokes*.034+wash*.24-scars*.39
    dx=cv2.Sobel(height,-1,1,0)/8;dy=cv2.Sobel(height,-1,0,1)/8
    normal=np.stack([-dx,-dy,np.ones_like(dx)],-1)
    normal/=np.linalg.norm(normal,axis=2)[:,:,None]
    cavity=sat((cv2.GaussianBlur(height,(25,25),5)-height)*.28)
    rough=sat((.39 if whale else .32)+wash*.044+grain*.018+scars*.12)
    finish=np.stack([scars,rough,sat(1-cavity-.32*orbit-.37*lip)],-1)
    palette=[((87,37,54),.43),((18,33,57),.42),((6,18,34),.09),((255,250,220),.19),
             ((106,79,69),.61),((239,193,123),.52),((241,146,49),.23),((190,90,90),.36),
             ((48,115,136),.44),((90,184,182),.38),((155,77,32),.26),((232,223,190),.42)]
    for i,(col,r) in enumerate(palette):
        sl=np.s_[int(.91*N):,i*N//12:(i+1)*N//12]
        paint[sl]=rgb(*col)+(wash[sl]*4)[:,:,None]
        normal[sl]=rgb(0,0,1);finish[sl]=rgb(0,r,1)
    save(name+'Skin',paint,True)
    save(name+'Normal',(normal+1)*127.5)
    save(name+'Finish',finish*255)
bake(True,'Humpback')
bake(False,'Bottlenose')
