// Hardware, wreck and shelf animals share this relief. Object-space sampling stays fixed to the
// moving brass and avoids a discontinuity where the turned UV strip closes.
float4 _Petrel;
TEXTURE2D(_PetrelRose);
TEXTURE2D(_PetrelRoseWear);
TEXTURE2D(_PetrelRelief); SAMPLER(sampler_PetrelRelief);
TEXTURE2D(_PetrelSurface); SAMPLER(sampler_PetrelSurface);

TEXTURE2D(_PetrelTwill);
TEXTURE2D(_PetrelYarn);
// The swatches are sampled in metres in the object's moving basis.
// They share wrap and filter modes, so no extra sampler slots are needed.
half3 DetailWeave(float3 ws,inout half3 n, float pitch, half depth, TEXTURE2D_PARAM(relief,reliefSampler), TEXTURE2D_PARAM(surfaceTex,finishSampler))
{
    float3 delta=ws-TransformObjectToWorld(float3(0,0,0));
    float3 x=TransformObjectToWorldDir(float3(1,0,0));
    float3 y=TransformObjectToWorldDir(float3(0,1,0));
    float3 z=TransformObjectToWorldDir(float3(0,0,1));
    float3 p=float3(dot(delta,x),dot(delta,y),dot(delta,z))/pitch;
    half3 w=abs(half3(dot(n,x),dot(n,y),dot(n,z)));
    w*=w;w*=w;w/=max(.0001,dot(w,half3(1,1,1)));
    half2 a=UnpackNormalScale(SAMPLE_TEXTURE2D(relief,reliefSampler,p.zy),depth).xy;
    half2 b=UnpackNormalScale(SAMPLE_TEXTURE2D(relief,reliefSampler,p.xz),depth).xy;
    half2 c=UnpackNormalScale(SAMPLE_TEXTURE2D(relief,reliefSampler,p.xy),depth).xy;
    half3 offset=(a.x*z+a.y*y)*w.x+(b.x*x+b.y*z)*w.y+(c.x*x+c.y*y)*w.z;
    n=normalize(n+offset-dot(n,offset)*n);
    return w.x*SAMPLE_TEXTURE2D(surfaceTex,finishSampler,p.zy).rgb+
        w.y*SAMPLE_TEXTURE2D(surfaceTex,finishSampler,p.xz).rgb+
        w.z*SAMPLE_TEXTURE2D(surfaceTex,finishSampler,p.xy).rgb;
}
half3 CastWear(float3 ws,inout half3 n)
{
    return DetailWeave(ws,n,.22,1.45,TEXTURE2D_ARGS(_PetrelRelief,sampler_PetrelRelief),TEXTURE2D_ARGS(_PetrelSurface,sampler_PetrelSurface));
}
float PetrelSalt(float2 p)
{
    float2 f=frac(p);
    f=f*f*(3-2*f);
    float2 xy=floor(p);
    float4 h=dot(xy,float2(1,53))+float4(0,1,53,54);
    h=frac(h*.1031);
    h=frac(h*(h+33.33)*(h+3.23));
    return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
}
void PetrelFinish(float3 ws,half3 base,half3 lit,inout half3 n,half3 view,half ao,half bounce,int id,half3 keyDir,out half3 localGlow,out half3 albedo)
{
    // Initialize both outputs before any material-specific early exit. Some
    // D3D variants flatten the branches when computing screen derivatives.
    albedo=lit;
    localGlow=0;
    float3 q=ws-_Petrel.xyz;
#if defined(BTS_VISTAS)
    if(_Petrel.w==60)
    {
        // Cross-bedded silt, with a cool wash behind the set. The low relief
        // follows the same curves as the physical sand ripples.
        float2 p=TransformWorldToObject(ws).xz;
        float swale=PetrelSalt(p*.74);
        float bank=PetrelSalt(p*2.57+swale);
        float angle=7.41*p.y-1.36*p.x+1.04*cos(2.1*p.x+p.y);
        float striation=angle*3.16+2.1*bank;
        float detail=saturate(1-fwidth(striation)*.416);
        half3 groove=TransformObjectToWorldDir(float3(-.22,0,1));
        half3 grain=DetailWeave(ws,n,.82,.35,TEXTURE2D_ARGS(_PetrelRelief,sampler_PetrelRelief),TEXTURE2D_ARGS(_PetrelSurface,sampler_PetrelSurface));
        n=normalize(n-.078*detail*groove*cos(striation));
        half3 silt=lerp(half3(.038,.113,.135),half3(.291,.265,.179),smoothstep(.11,.84,.74*swale+.26*bank));
        half3 crest=lerp(silt,half3(.339,.292,.196),.18+.101*detail*sin(striation)+.068*sin(angle));
        // Broad beds of small shell fragments narrow into the troughs.
        // Filter out finer sand as its screen footprint approaches a pixel.
        float footprint=max(fwidth(p.x),fwidth(p.y));
        half grit=(PetrelSalt(p*29+bank)-.5)*saturate(1-footprint*28);
        half shards=smoothstep(.67,.94,PetrelSalt(p*13.21+swale))*saturate(1-footprint*12);
        crest=crest*(1+.37*grit)+half3(.089,.079,.057)*shards*(.6-.4*sin(angle));
        if(_Petrel.x>.5)
        {
            // The same local coordinates drive the relief and the pigments.
            // Keep full-size grooves close to the camera and lose them gently
            // before they would resolve to one bright pixel at the horizon.
            float venue=_Petrel.y;
            float chapter=_Petrel.z;
            float openSea=step(1.5,_Petrel.x);
            float wash=PetrelSalt(.34*p+chapter+openSea*3.7);
            half lightThrough=sin(p.x*2.9+p.y+sin(4*p.y+.39*_Time.y)+.43*_Time.y);
            half caustic=saturate(1-abs(lightThrough+.69*sin(p.y*4.7+2*bank-.24*_Time.y))*6);
            if(venue==4)
            {
                // Folds run into a central groove. A shallow amber capillary
                // follows every third ridge and catches a passing pulse.
                float fold=p.x*5.26+2.82*sin(p.y*1.89+swale)+2.6*bank;
                float beat=sin(2.9*p.y+2*swale-1.85*_Time.y);
                half ridges=.5+.5*cos(fold);
                half vessel=pow(saturate(.5-.5*cos(fold*.333)),11);
                half3 wall=lerp(half3(.052,.016,.04),half3(.41,.148,.073),.54*ridges+.46*wash);
                crest=lerp(wall,half3(.156,.038,.124),.21+.36*chapter*.5);
                crest+=half3(.247,.081,.026)*vessel*(.33+.67*saturate(beat));
                n=normalize(n+TransformObjectToWorldDir(float3(1,0,.38*cos(p.y*1.89)))*.185*sin(fold));
            }
            else if(venue==3 || venue==6 || venue==9)
            {
                // Flooded streets, mosaic footpaths and slate ballast.
                float2 pitch=venue==6?float2(3.75,3.75):venue==9?float2(1.72,3.05):float2(.86,1.63);
                float2 grid=p*pitch+.028*bank+.035*swale;
                if(venue!=6)grid.x+=.5*frac(floor(grid.y)*.5)*2;
                float2 uvStone=frac(grid)-.5;
                float2 cut=abs(uvStone);
                float edgeStone=pow(pow(cut.x,5)+pow(cut.y,5),.2);
                float block=PetrelSalt(floor(grid)*.712);
                half fillet=smoothstep(.375,.517,edgeStone);
                half fadeTile=saturate(1-footprint*pitch.y*3);
                half mortar=1-smoothstep(.426,.51,edgeStone);
                half3 dressed=venue==3?lerp(half3(.061,.128,.138),half3(.29,.192,.107),block):
                    venue==6?lerp(half3(.013,.123,.147),half3(.102,.418,.384),block):
                    lerp(half3(.031,.045,.069),half3(.154,.121,.15),block);
                float erosion=smoothstep(.13,.47,.66*wash+.34*bank);
                half coverage=fadeTile*(.32+.68*erosion);
                if(venue==6)
                {
                    float rimBand=abs(length(p)-6.23);
                    half trim=1-smoothstep(.05,.105,abs(rimBand-.24));
                    dressed=lerp(dressed,half3(.664,.417,.147),trim);
                }
                crest=lerp(crest,dressed*(.58+.42*mortar)*(.86+.25*swale),coverage);
                float2 slope=(cut.x>cut.y?float2(uvStone.x,0):float2(0,uvStone.y));
                n=normalize(n+TransformObjectToWorldDir(float3(slope.x,.0001,slope.y))*.34*fillet*(1-fillet)*coverage);
            }
            else if(venue==0 || venue==1 || venue==8)
            {
                half3 darkBed=venue==0?half3(.082,.129,.159):venue==1?half3(.02,.158,.133):half3(.123,.083,.151);
                crest=lerp(crest,darkBed,(.22+.21*openSea)*(.4+wash));
            }
            if(venue!=4 && venue!=9)
                crest+=half3(.025,.047,.046)*caustic*saturate(1-16*footprint)*(.4+.6*wash);
        }
        // Districts extend past the smaller film set. Keep the beach under
        // the outer reef visible until its last row of broken stone.
        float offshore=_Petrel.x>.5?smoothstep(7.2,17.6,length(p)):smoothstep(3.35,10.8,length(p));
        albedo=lerp(crest,half3(.012,.049,.073),offshore)*(.38+.62*ao)*(.48+.652*grain.r+.126*bank);
        return;
    }
    if(_Petrel.w==59)
    {
        float3 shoalPos=TransformWorldToObject(ws);
        float2 plane=shoalPos.xz+shoalPos.y*float2(.46,-.28);
        half dune=PetrelSalt(plane*8.313);
        half wave=PetrelSalt(plane*28.94);
        half3 grain=DetailWeave(ws,n,.56,.59,TEXTURE2D_ARGS(_PetrelRelief,sampler_PetrelRelief),TEXTURE2D_ARGS(_PetrelSurface,sampler_PetrelSurface));
        half3 pigment;
        if(id==10)
        {
            half dry=smoothstep(.041,.183,shoalPos.y+.024*dune);
            pigment=lerp(half3(.102,.084,.052),half3(.498,.331,.164),dry);
            pigment=lerp(pigment,half3(.056,.127,.092),smoothstep(.143,.227,shoalPos.y)*smoothstep(.52,.84,dune+.124*wave));
        }
        else
        {
            float seam=shoalPos.y*19+.63*shoalPos.x+.81*dune;
            pigment=lerp(half3(.027,.048,.062),half3(.127,.118,.088),.41+.26*sin(seam)+.22*dune);
            pigment=lerp(pigment,half3(.075,.151,.074),smoothstep(.49,.96,n.y)*smoothstep(.31,.78,dune));
        }
        albedo=pigment*(.62+.38*ao)*(.56+.26*dune+.22*wave+.24*grain.r);
        return;
    }
    if(_Petrel.w==58)
    {
        // Restrained grain on the glaze, stronger relief on the shell and
        // charred skin. Colours are linear. Work in the moving plate's frame.
        half3 relief=DetailWeave(ws,n,.091,id==2?.21:.58,TEXTURE2D_ARGS(_PetrelRelief,sampler_PetrelRelief),TEXTURE2D_ARGS(_PetrelSurface,sampler_PetrelSurface));
        float3 m=TransformWorldToObject(ws);
        half scatter=PetrelSalt(m.xz*63.2+m.y*14.13);
        half3 dye=id==0?half3(.85,.064,.019):id==1?half3(.926,.242,.091):
            id==2?half3(.014,.139,.132):id==3?half3(.072,.027,.016):
            id==5?half3(.03,.412,.348):id==6?half3(.124,.351,.033):
            id==7?half3(1,.59,.126):id==8?half3(.976,.603,.033):
            id==9?half3(.432,.134,.036):id==10?half3(.984,.856,.62):
            id==12?half3(.632,.274,.084):half3(.82,.558,.256);
        albedo=dye*(.72+.28*ao)*(.81+.18*relief.r+.16*scatter);
        return;
    }
    if(_Petrel.w==54 && id==15) { albedo=half3(.29,.44,.55)*(.7+.3*ao); return; }
    if(_Petrel.w>=51 && _Petrel.w<=53 && (id==2 || id==6))
    {
        half3 woven=DetailWeave(ws,n,.127,1.16,TEXTURE2D_ARGS(_PetrelTwill,sampler_PetrelRelief),TEXTURE2D_ARGS(_PetrelYarn,sampler_PetrelSurface));
        half3 fabric=_Petrel.w==51?half3(.022,.104,.167):_Petrel.w==52?half3(.412,.067,.039):half3(.686,.595,.418);
        half thread=lerp(.849,1.151,woven.b);
        half nap=pow(1-saturate(dot(view,n)),lerp(6,2,woven.g));
        half3 sheen=lerp(half3(.104,.117,.136),fabric,.32);
        half grain=saturate(dot(n,keyDir));
        albedo=fabric*thread*(.39+.27*ao+.22*grain)*woven.r+.164*lit+nap*sheen;
        return;
    }
    if(_Petrel.w==49 || _Petrel.w==50)
    {
        half3 wear=CastWear(ws,n);
        float3 p=TransformWorldToObject(ws);
        half grime=PetrelSalt(p.xy*31)+PetrelSalt(p.xz*57)*.32;
        if(_Petrel.w==49)
        {
            half3 salt=lerp(half3(.044,.066,.063),half3(.432,.431,.322),grime);
            albedo=salt*(.3+.62*wear.r)+lit*.056;
            return;
        }
        if(id==15 || id==10) { albedo=half3(1.62,.046,.011)*(.46+.56*wear.r); return; }
        albedo=lit;
        return;
    }
    if(_Petrel.w==48)
    {
        float3 local=ws-TransformObjectToWorld(float3(0,0,0));
        half3 finish=CastWear(ws,n);
        float2 bed=float2(local.x+local.z*.71,local.y+.147*local.z);
        half grit=PetrelSalt(bed*63);
        half ripple=PetrelSalt(bed*float2(4.62,45)+grit*.38);
        half band=smoothstep(.676,.925,ripple);
        half salt=smoothstep(.398,.754,PetrelSalt(bed*7.7)+grit*.31)*saturate(.63-local.y);
        half wet=saturate(.61-local.y+.226*sin(_Time.y*1.189+local.x));
        half3 rock=lerp(half3(.019,.029,.051),half3(.127,.119,.096),.271*grit+.42*band);
        rock=lerp(rock,half3(.397,.371,.238),id==10?.9:.54*salt);
        half slope=saturate(dot(n,keyDir));
        half gleam=pow(saturate(dot(n,SafeNormalize(view+keyDir))),51)*wet;
        albedo=rock*(.44+1.273*slope)*(.381+.729*finish.r)+half3(.094,.212,.227)*gleam;
        return;
    }
    if(_Petrel.w>=45 && _Petrel.w<=47)
    {
        float3 p=TransformWorldToObject(ws);
        half3 relief=CastWear(ws,n);
        float2 uv=float2(atan2(p.y,p.x),p.z);
        half tissue=PetrelSalt(uv*float2(39,9));
        half fiber=PetrelSalt(uv*float2(147,17));
        half flow=.5+.5*sin(uv.y*12-_Time.y*2.3+uv.x*2+tissue*.56);
        half3 deep=_Petrel.w==45?half3(.068,.123,.159):_Petrel.w==46?half3(.238,.039,.107):half3(.053,.074,.196);
        half3 pale=_Petrel.w==45?half3(.264,.519,.467):_Petrel.w==46?half3(.801,.338,.297):half3(.523,.223,.484);
        half3 wall=lerp(deep,pale,.52*tissue+.24*flow+.216*fiber);
        if(id==15) { albedo=half3(.173,.877,.954)*(.637+.67*flow); return; }
        if(id==10 || id==9)wall=lerp(pale,half3(.853,.603,.456),.31+.27*flow);
        half edge=pow(1-saturate(dot(view,n)),2);
        half sheen=pow(saturate(dot(n,SafeNormalize(view+keyDir))),56);
        albedo=wall*(.41+.72*ao)*(.446+.661*relief.r)+.227*edge*pale+.24*sheen;
        return;
    }
    if(_Petrel.w==44)
    {
        half3 rough=CastWear(ws,n);
        float2 slab=ws.xz+ws.y*float2(.561,.931);
        half silty=PetrelSalt(slab*3.316);
        half scatter=PetrelSalt(slab*18.41);
        half scale=saturate((silty+.21*scatter+.21*n.y-.646)*2.673);
        half band=pow(saturate(.5+.5*cos(slab.x*15+sin(slab.y*8+_Time.y*.67)*1.86+_Time.y*1.16)),10);
        half seen=exp(-.192*max(distance(_WorldSpaceCameraPos,ws)-.761,0));
        half3 hull=lit*half3(.106,.632,.782)*(.79+.32*rough.g);
        hull=lerp(hull,half3(.037,.219,.163)*(.429+.732*rough.g),scale*.873);
        hull+=half3(.042,.284,.291)*band*(.32+.68*max(0,n.y))*ao;
        albedo=lerp(half3(.011,.119,.181),hull,saturate(seen));
        return;
    }
    if(_Petrel.w==43)
    {
        half3 wear=CastWear(ws,n);
        float3 p=TransformWorldToObject(ws);
        half sun=saturate(dot(n,keyDir));
        half needle=PetrelSalt(float2(p.x+p.z*.43,p.y)*float2(126,39));
        if(id==1) { albedo=half3(.164,.079,.042)*(.467+.877*sun)*(.71+.413*wear.r); return; }
        half3 pine=lerp(half3(.009,.047,.041),half3(.114,.306,.161),.48*needle+.52*sun);
        albedo=pine*(id==8?.758:1.04)*(.62+.694*wear.g+.11*needle);
        return;
    }
    if(_Petrel.w==41)
    {
        float3 p=ws-TransformObjectToWorld(float3(0,0,0));
        half3 wear=CastWear(ws,n);
        float2 section=float2(p.x*.87+p.z*.63,p.y+.063*p.z);
        half fold=PetrelSalt(section*2.63);
        section.y+=fold*.107+sin(p.x*3.84+p.z*1.687)*.037;
        half grain=PetrelSalt(section*95);
        half layer=PetrelSalt(section*float2(3,34));
        half edge=smoothstep(.644,.859,layer);
        // Wet volcanic stone, a storm wrack line and salt-tolerant lichens.
        // Keep the strata broad enough to read from a moving airship.
        half scatter=PetrelSalt(p.xz*.934+p.y*float2(.48,.16));
        half ledge=saturate(n.y*1.23+.42*fold+.75*scatter+.149*p.y-.83);
        half moss=ledge*smoothstep(-2.94,-.32,p.y+scatter*.89);
        half3 stone=lerp(half3(.027,.046,.064),half3(.183,.152,.133),.61*fold+.27*grain);
        stone+=half3(.074,.071,.062)*edge*saturate(1.4*scatter);
        half3 turf=lerp(half3(.018,.085,.067),half3(.147,.236,.073),saturate(scatter+grain*.29-.15));
        stone=lerp(stone,turf,moss);
        stone=lerp(stone,half3(.287,.246,.164),id==10?.63:.0);
        half sun=saturate(dot(n,keyDir));
        float distanceToWater=p.y+(length(p.xz)>4?3.45:0)+.113*fold;
        half wet=1-smoothstep(.016,.85,distanceToWater);
        half salt=1-smoothstep(.01,.18,abs(distanceToWater-.24));
        stone=lerp(stone,half3(.033,.102,.102),wet*.57);
        stone+=half3(.133,.152,.138)*salt*grain;
        albedo=stone*(.44+1.04*sun)*(.62+.39*wear.r+.19*layer)*lerp(.62,1,saturate(ao+.21))*(1-.26*wet);
        return;
    }
    if(_Petrel.w==42)
    {
        float3 p=ws-TransformObjectToWorld(float3(0,0,0));
        float2 spiral=float2(atan2(p.x,p.z)*5,p.y*1.6);
        spiral.x+=sin(spiral.y)*2.1+spiral.y*2;
        half vapour=PetrelSalt(spiral*float2(1.78,.94)+_Time.y*float2(2,-1));
        half surge=.5+.5*cos(p.y*14-_Time.y*9.3+p.x*17+p.z*9);
        if(id==4) { albedo=lerp(half3(.023,.142,.206),half3(.501,.712,.773),vapour*.68+surge*.281); return; }
        half mist=pow(1-saturate(dot(n,view)),2);
        albedo=lerp(half3(.017,.24,.351),half3(.763,.981,1.017),saturate(.26*surge+.43*mist+(id==10?.41:.025)));
        return;
    }
    if(_Petrel.w==40 || _Petrel.w==55)
    {
        float3 p=TransformWorldToObject(ws);
        float phase=atan2(p.z,p.x)*5+_Time.y*2.64;
        half pulse=.5+.5*cos(phase);
        half edge=pow(1-saturate(dot(view,n)),2);
        if(_Petrel.w==55) { albedo=lerp(half3(.92,.327,.052),half3(1.81,1.27,.415),.34+.43*pulse+.23*edge); return; }
        albedo=lerp(half3(.04,.51,.72),half3(.74,1.61,1.83),.21+.55*pulse+.24*edge);
        return;
    }
    if(_Petrel.w==39)
    {
        float3 p=TransformWorldToObject(ws);
        float2 polar=float2(atan2(p.x,p.y)*1.51,p.z);
        half3 finish=CastWear(ws,n);
        float stria=PetrelSalt(polar*float2(67,8));
        float ridge=PetrelSalt(polar*23);
        float flow=.5+.5*sin(p.z*5.7-_Time.y*2.3+ridge*.4);
        half rim=pow(1-saturate(dot(view,n)),2);
        half3 wall=lerp(half3(.093,.015,.046),half3(.441,.083,.078),ridge*.4+flow*.42);
        if(id==10 || id==9)wall=lerp(half3(.134,.057,.092),half3(.639,.249,.198),stria);
        if(id==15)wall=half3(.052,.677,.565)*(.49+flow);
        float gleam=pow(saturate(dot(n,SafeNormalize(view+keyDir))),41);
        albedo=wall*(.33+.49*ao+.29*stria)*finish.r+rim*half3(.103,.054,.072)+.241*gleam;
        return;
    }
#elif defined(BTS_NATURAL)
    if(_Petrel.w==38 && (id==2 || id==6))
    {
        half3 wear=CastWear(ws,n);
        float3 p=TransformWorldToObject(ws);
        float2 yarn=(p.xz+p.y*.359)*147;
        half fiber=PetrelSalt(yarn*1.73);
        half woven=cos(6.28*yarn.x)*cos(6.28*yarn.y)*saturate(1-length(fwidth(yarn)));
        half stain=PetrelSalt(yarn*.15);
        half3 fabric=id==2?half3(.025,.201,.284):half3(.798,.182,.034);
        half rim=pow(1-saturate(dot(n,view)),3);
        albedo=fabric*(.36+.26*ao+.12*stain+.19*fiber+.16*wear.r+.07*woven+.21*n.y)
            +half3(.065,.118,.153)*rim+.157*lit;
        return;
    }
    if(_Petrel.w==56)
    {
        // Crushed shell, sunlit sand and the scalloped wet edge. Sample the
        // baked relief on all three axes, including the sides of the bank.
        float3 localBank=TransformWorldToObject(ws);
        half3 finishBank=CastWear(ws,n);
        float2 coastUV=ws.xz+float2(.014,-.007)*ws.y;
        half patchiness=PetrelSalt(coastUV*1.313);
        half grit=PetrelSalt(coastUV*44);
        half damp=smoothstep(1.2,1.92,abs(localBank.z)+.19*patchiness-.09*grit);
        half striation=.5+.5*sin(localBank.z*27+4*patchiness+1.3*sin(localBank.x*3));
        half3 silt=lerp(half3(.411,.238,.127),half3(.935,.755,.493),.51*grit+.34*patchiness+.15*striation);
        if(id==10 || id==9)silt=lerp(half3(.177,.123,.09),half3(.426,.344,.237),patchiness);
        half duneLight=saturate(dot(n,keyDir));
        half sparkle=pow(saturate(dot(n,SafeNormalize(view+keyDir))),38);
        half3 wetSand=silt*half3(.26,.392,.452)+half3(.168,.201,.19)*sparkle;
        albedo=lerp(silt,wetSand,damp)*(.39+.46*duneLight+.17*ao)*(.73+.47*finishBank.r);
        return;
    }
    if(_Petrel.w==36 || _Petrel.w==37)
    {
        float3 obj=TransformWorldToObject(ws);
        half3 wear=CastWear(ws,n);
        float2 st=ws.xz;
        float clouds=PetrelSalt(st*1.41);
        float sand=PetrelSalt(st*89);
        float t=_Time.y*.37;
        float2 ripple=st*3.28+clouds*.81;
        float net=cos(ripple.x+t+1.14*sin(ripple.y-t))+.86*cos(1.279*ripple.y-t+.73*cos(ripple.x+t));
        float beam=pow(saturate(1-abs(net)*.53),6);
        half3 body=lerp(half3(.007,.027,.058),half3(.027,.172,.171),saturate(.59*clouds+.29*sand+.27*wear.r));
        float rim=1-saturate(dot(n,view));
        if(_Petrel.w==37)
        {
            float tint=saturate(obj.y*.51+.19*sand+.15*clouds);
            body=lerp(half3(.012,.064,.043),id==8?half3(.28,.42,.058):half3(.473,.201,.024),tint);
            if(id==7)body=half3(.51,.38,.094);
            body+=half3(.054,.117,.064)*rim*rim;
        }
        else
        {
            body+=half3(.076,.132,.118)*smoothstep(.042,.231,obj.y);
        }
        albedo=body*(.57+.43*ao+.14*n.y+.33*beam)+half3(.012,.068,.054)*beam;
        return;
    }
    if(_Petrel.w==34 || _Petrel.w==35)
    {
        float3 local=TransformWorldToObject(ws);
        float2 site=ws.xz-_Petrel.xz;
        bool mantle=_Petrel.w==34;
        float seed=site.x>0?fmod(_Petrel.y,4):floor(_Petrel.y*.25);
        if(mantle && _Petrel.y<0)
        {
            site=local.xz+local.y*float2(.411,.316);
            seed=-1-_Petrel.y;
        }
        float2 p=site+float2(.47,.18);
        float grain=PetrelSalt(p*86);
        float speck=PetrelSalt(p*282);
        float ripple=PetrelSalt(p*5);
        float2 cell=p*6+float2(.23,.31)*ripple;
        float2 shift=frac(cell)-.5;
        float spots=smoothstep(.174,.276,length(shift))*(1-smoothstep(.274,.34,length(shift)));
        float wash=sin(p.x*27+p.y*5+3*ripple);
        float bars=smoothstep(.23,.46,wash);
        float ring=cos(length(p*19)+1.7*ripple);
        half3 coal=half3(.041,.064,.072);
        half3 ochre=half3(.727,.372,.131);
        half3 shell=half3(.713,.572,.419);
        half3 teal=half3(.02,.384,.349);
        half3 skin=seed<1?lerp(half3(.097,.194,.219),shell,.54*grain+.54*ripple):
                   seed<2?lerp(ochre,coal,spots):seed<3?lerp(coal,teal,bars):lerp(shell,half3(.61,.088,.051),.5+.5*ring);
        half glow=pow(1-saturate(dot(view,n)),2);
        if(mantle)
        {
            float detail=PetrelSalt((local.xy+local.z*.736)*73);
            skin*=.66+.55*detail;
            skin+=half3(.067,.119,.092)*glow;
            if(id==10)skin=lerp(skin,shell,.353);
            if(id==2)skin=lerp(skin,teal,.284);
            if(id==7)skin=lerp(half3(.287,.158,.017),half3(.963,.621,.146),detail);
            if(id==11)skin=half3(.008,.007,.009);
        }
        else if(id!=6)skin=id==7?ochre:coal;
        half3 cast=CastWear(ws,n);
        float gloss=pow(saturate(dot(SafeNormalize(view+keyDir),n)),41);
        albedo=skin*(.304+.241*cast.r+.198*ao+.24*n.y+.149*speck)+.061*lit+
            half3(.12,.084,.066)*gloss+.053*glow;
        return;
    }
    if(_Petrel.w>=31 && _Petrel.w<=33)
    {
        float3 p=TransformWorldToObject(ws);
        float2 s=p.xy+p.z*float2(.86,.35);
        float m=PetrelSalt(s*54);
        float chip=PetrelSalt(s*186);
        float grain=PetrelSalt(s*362);
        half3 wear=CastWear(ws,n);
        half3 light=keyDir;
        half k=pow(saturate(dot(n,normalize(view+light))),33);
        half f=pow(1-saturate(dot(n,view)),2);
        half3 stone=lerp(half3(.038,.079,.103),half3(.194,.274,.272),.32*m+.61*wear.r);
        half3 pigment;
        if(_Petrel.w==32 || id==4)
        {
            pigment=id==10?half3(.483,.338,.205):id==9?half3(.177,.137,.102):stone;
            pigment*=.54+.49*chip+.33*grain;
        }
        else if(_Petrel.w==31)
        {
            float whorl=cos(133*length(p.xz)+4*m+32*p.y);
            pigment=id==10?half3(.781,.561,.352):id==6?half3(.62,.221,.133):half3(.316,.201,.142);
            pigment*=.81+.159*whorl+.15*grain;
            pigment+=f*half3(.074,.243,.283);
        }
        else
        {
            pigment=id==6?half3(.426,.047,.196):id==2?half3(.074,.219,.32):half3(.909,.411,.199);
            pigment=lerp(pigment,pigment.gbr,smoothstep(.69,.89,m)*.29);
            pigment+=half3(.12,.083,.06)*f;
        }
        half diffuse=saturate(dot(n,light)*.5+.5);
        half3 wet=pigment*(.21+.24*ao+.29*wear.r+.71*diffuse*diffuse+.071*chip)+.029*lit+.087*k;
        albedo=lerp(wet,wet*half3(.119,.273,.475)+f*half3(.008,.053,.093),_Petrel.y);
        return;
    }
    if(_Petrel.w>=27 && _Petrel.w<=30)
    {
        float3 p=TransformWorldToObject(ws);
        float2 cell=p.xy+p.z*float2(.738,-.51);
        half scale=PetrelSalt(cell*113);
        half freckles=smoothstep(.64,.907,PetrelSalt(cell*37));
        half3 wear=CastWear(ws,n);
        half3 coat=_Petrel.w==27?half3(.955,.085,.012):_Petrel.w==28?half3(.023,.7,.551):
                   _Petrel.w==29?half3(.562,.779,.941):half3(.833,.13,.521);
        half3 band=_Petrel.w==27?half3(.591,.032,.083):_Petrel.w==28?half3(.017,.14,.41):
                   _Petrel.w==29?half3(.028,.543,.527):half3(.248,.035,.334);
        half3 color=id==11?half3(.008,.009,.013):id==10?half3(1,.881,.692):
                    lerp(id==2?band:coat,half3(1,.748,.39),freckles*.48);
        half shine=pow(saturate(dot(n,SafeNormalize(view+keyDir))),lerp(15,79,wear.g));
        albedo=color*(.238+.16*ao+.143*scale+.117*wear.r+.49*saturate(dot(n,keyDir)))+.027*lit+
               half3(.192,.202,.177)*shine+.073*pow(1-saturate(dot(view,n)),2);
        return;
    }
#elif defined(BTS_CASTINGS)
    if(_Petrel.w==26)
    {
        float grid=smoothstep(.43,.498,abs(frac(ws.y*9)-.5));
        albedo=half3(.036,.359,.45)+half3(.16,.81,.76)*(grid+pow(1-saturate(dot(n,view)),2));
        return;
    }
    if(_Petrel.w==25)
    {
        half3 wear=CastWear(ws,n);
        float2 shell=ws.xy+ws.z*float2(.772,.613);
        half buds=PetrelSalt(shell*142);
        half dimple=smoothstep(.568,.847,buds);
        half3 hue=id==2?half3(.445,.043,.132):id==6?half3(.817,.152,.035):half3(1,.671,.438);
        half3 pale=id==2?half3(.952,.274,.306):half3(1,.535,.077);
        half3 coral=lerp(hue,pale,dimple*.64);
        albedo=coral*(.28+.33*ao+.25*wear.r+.15*buds+.18*n.y)+.084*lit+
            half3(.132,.05,.027)*pow(1-saturate(dot(n,view)),2);
        return;
    }
    if(_Petrel.w==22)
    {
        float3 body=TransformWorldToObject(ws);
        float2 st=body.xy+body.z*float2(.73,.269);
        float skin=PetrelSalt(st*36)+.374*PetrelSalt(st*91);
        float grain=PetrelSalt(st*271);
        float bellyEdge=q.y+.011*skin+.036;
        half3 denticle=CastWear(ws,n);
        n=normalize(n+half3(.085*(grain-.5),.062*(skin-.5),0));
        half3 back=lerp(half3(.012,.049,.087),half3(.071,.156,.175),.78*skin);
        half3 middle=lerp(half3(.181,.291,.364),half3(.269,.454,.474),grain);
        half3 colour=lerp(middle,back,smoothstep(.026,.162,bellyEdge));
        colour=lerp(half3(.754,.758,.638),colour,smoothstep(-.02,.012,bellyEdge));
        if(id==11)colour=half3(.004,.011,.023);
        if(id==10)colour=half3(.86,.861,.739);
        if(id==9)colour=half3(.687,.339,.071);
        float facing=saturate(dot(n,view));
        half spec=pow(saturate(dot(n,SafeNormalize(view+keyDir))),lerp(13,69,denticle.g));
        half light=.38+.29*ao+.233*n.y+.145*grain+.167*denticle.r;
        half shear=pow(1-facing,3);
        albedo=colour*light+spec*.097+half3(.024,.083,.131)*shear+.075*lit;
        return;
    }
    if(_Petrel.w==23 && (id==10 || id==13))
    {
        float3 p=TransformWorldToObject(ws);
        half3 grain=CastWear(ws,n);
        float d=PetrelSalt(p.xy*283+p.z*161);
        half3 ivory=lerp(half3(.419,.196,.091),half3(.966,.83,.57),.52*grain.r+.29*d);
        albedo=ivory*(.327+.473*ao+.23*n.y+.13*dot(n,view))+.13*lit;
        return;
    }
    if(_Petrel.w==24 && id==2)
    {
        half3 mirror=reflect(-view,n);
        half3 surface=lerp(half3(.004,.041,.067),half3(.079,.568,.644),saturate(.45+mirror.y));
        albedo=surface+.31*pow(1-saturate(dot(n,view)),3)+half3(.714,.988,.977)*pow(saturate(dot(mirror,keyDir)),24);
        return;
    }
    if(_Petrel.w==21)
    {
        float3 p=TransformWorldToObject(ws);
        half3 relief=CastWear(ws,n);
        float2 geo=p.xy+p.z*float2(.63,.55);
        float stratum=PetrelSalt(geo*1.75)+.48*PetrelSalt(geo*4.8);
        float bands=sin(17*p.y+3*stratum+.776*geo.x);
        float sand=PetrelSalt(geo*134);
        float stain=PetrelSalt(geo*5.9);
        half3 shale=lerp(half3(.016,.081,.151),half3(.122,.369,.44),saturate(stratum-.27+.16*bands));
        if(id==13)shale=lerp(shale,half3(.414,.362,.229),.44*stain);
        if(id==10)shale=half3(.606,.636,.54);
        if(id==8)shale=lerp(half3(.014,.122,.074),half3(.314,.575,.111),stain);
        if(id==4 || id==13)shale=lerp(shale,half3(.3,.355,.11),saturate(n.y-.21)*stain);
        float day=.38+.22*ao+.29*saturate(dot(n,keyDir))+.22*sand;
        albedo=shale*day*(.59+.43*relief.r)+.15*lit+half3(.04,.11,.14)*pow(1-saturate(dot(view,n)),3);
        return;
    }
    if(_Petrel.w==20 && (id==2 || id==11))
    {
        float3 pot=TransformWorldToObject(ws);
        float2 uv=pot.xy+pot.z*float2(.63,.84);
        half3 wear=CastWear(ws,n);
        float spots=PetrelSalt(uv*108);
        float tide=PetrelSalt(uv*23);
        float edge=pow(1-saturate(dot(n,view)),3);
        half3 enamel=lerp(half3(.011,.049,.074),half3(.023,.13,.157),.31*spots+.49*tide);
        if(id==11)enamel=half3(.127,.139,.131)*(.24+.63*smoothstep(.051,.301,pot.y));
        half3 reflected=reflect(-view,n);
        float sparkle=pow(saturate(dot(reflected,keyDir)),68);
        albedo=enamel*(.51+.46*ao+.21*n.y)+.076*lit+edge*half3(.053,.168,.18)+sparkle*.196;
        return;
    }
    if(_Petrel.w==18 || _Petrel.w==19)
    {
        float3 objectPos=TransformWorldToObject(ws);
        float2 dorsal=objectPos.xz+objectPos.y*float2(.43,-.74);
        half3 prev=n;
        half3 wear=CastWear(ws,n);
        float islands=PetrelSalt(17*dorsal)+.33*PetrelSalt(79*dorsal);
        float grain=PetrelSalt(232*dorsal);
        float2 cells=dorsal*137;
        float2 center=.23+.54*float2(PetrelSalt(floor(cells)*.29),PetrelSalt(floor(cells)*.83+9));
        float chromatophore=1-smoothstep(.06,.29,distance(frac(cells),center));
        float sharp=saturate(1-length(fwidth(dorsal))*174);
        float bleach=smoothstep(.7,.89,islands+.108*grain);
        float pattern=.17*sin(58*dorsal.x+7*islands+1.4*grain)+islands;
        half3 skin=lerp(half3(.125,.012,.022),half3(.646,.103,.026),saturate(pattern));
        skin=lerp(skin,half3(1,.481,.207),bleach*(.63+.31*grain));
        if(id==10)skin=lerp(half3(.64,.266,.181),half3(.97,.703,.518),grain);
        if(id==9)skin*=half3(.48,.67,.78);
        skin*=1-sharp*chromatophore*(.37+.48*grain);
        n=normalize(lerp(prev,n,.264)+sharp*half3((grain-.5)*.116,0,.063*(chromatophore-grain)));
        half3 sunRay=keyDir;
        half rim=pow(1-saturate(dot(n,view)),3);
        half wet=pow(saturate(dot(n,normalize(view+sunRay))),36);
        if(_Petrel.w==19)
        {
            half3 iris=lerp(half3(.34,.086,.01),half3(1,.677,.122),grain);
            if(id==11)iris=half3(.002,.007,.011);
            if(id==9)iris=half3(.051,.009,.012);
            albedo=iris*(.65+.32*n.y+.17*ao)+half3(.084,.29,.36)*rim+.54*wet;
            return;
        }
        half3 tone=skin*(.29+.25*ao+.62*saturate(dot(n,sunRay))+.164*n.y)*(.62+.41*wear.r);
        albedo=.056*lit+tone+half3(.044,.182,.219)*rim+wet*half3(.307,.278,.226);
        return;
    }
    if(_Petrel.w==16 || _Petrel.w==17)
    {
        half3 ridges=CastWear(ws,n);
        float3 shell=TransformWorldToObject(ws);
        float2 scute=shell.xz+shell.y*float2(.64,-.81);
        float mottling=PetrelSalt(scute*34)+.25*PetrelSalt(scute*79);
        float stipple=PetrelSalt(scute*286);
        float row=sin(88*shell.z+5.4*mottling+12*shell.x);
        float patches=smoothstep(.69,.96,mottling+.14*row);
        half3 cold=half3(.012,.046,.071),warm=half3(.27,.036,.014);
        if(id==8)warm=half3(.077,.27,.212);
        if(id==2 || id==11)warm=half3(.034,.076,.101);
        if(id==9)warm=half3(.267,.125,.041);
        if(id==10){cold=half3(.35,.117,.078);warm=half3(1.01,.72,.46);}
        if(id==7){cold=half3(.225,.081,.023);warm=half3(.67,.4,.089);}
        half3 tone=lerp(cold,warm,saturate(.94*mottling+.29*row));
        half3 spots=lerp(warm,half3(.925,.61,.299),.42);
        tone=lerp(tone,spots,patches*(id==11?.07:.64));
        half3 halfRay=SafeNormalize(view+keyDir);
        half glint=pow(saturate(dot(n,halfRay)),lerp(19,58,ridges.g));
        half side=pow(1-saturate(dot(view,n)),3);
        half3 reflection=half3(.024,.14,.153)*side;
        if(_Petrel.w==16 && id==6)
        {
            tone=lerp(half3(.113,.012,.043),half3(.74,.113,.039),saturate(.97*mottling+.18*row));
            tone+=patches*half3(.39,.241,.106);
            reflection=half3(.31,.042,.023)*side;
        }
        albedo=(.23+.61*ao+.27*n.y+.26*stipple)*tone*(.63+.48*ridges.r)+.154*lit+reflection+glint*.24;
        return;
    }
#else
    if(_Petrel.w==15)
    {
        half3 wear=CastWear(ws,n);
        float3 obj=TransformWorldToObject(ws);
        float2 skin=obj.zy+obj.x*float2(.91,.42);
        float folds=PetrelSalt(skin*7.426)+.27*PetrelSalt(skin*23.94);
        half bleach=pow(saturate(.5+.5*sin(71*skin.y+folds*14)),6);
        float pores=PetrelSalt(skin*168);
        half3 flesh=lerp(half3(.054,.014,.073),half3(.49,.069,.082),.72*folds+.31*bleach);
        if(id==8)flesh=half3(.24,.087,.16);
        if(id==10)flesh=half3(.61,.34,.168);
        if(id==9)flesh=half3(.53,.227,.14);
        half sharp=pow(saturate(dot(reflect(-view,n),keyDir)),21);
        half rim=pow(1-saturate(dot(n,view)),2.8);
        float shadow=smoothstep(.1,1.13,q.y)*(.72+.28*smoothstep(1.2,3.2,abs(q.z)));
        float crypt=PetrelSalt(skin*23+folds);
        half3 curl=flesh*(.28+.43*ao+.19*n.y+.23*pores)*(.63+.33*wear.b)+.076*lit;
        float pulse=pow(saturate(.47+.53*sin(.524*_Time.y-.56*q.z+1.26*folds)),5);
        float veins=pow(saturate(.5+.5*sin(24*obj.y+9*folds+1.3*crypt)),11);
        albedo=(curl+half3(.081,.021,.093)*(bleach*.42+rim)+sharp*.21)*(.2+.8*shadow)
            +half3(.71,.073,.024)*pulse*veins*(.31+.69*crypt)*smoothstep(.17,1.3,q.y);
        return;
    }
    if((_Petrel.w==14 || _Petrel.w==14.25) && (id==3 || id==2 || id==11))
    {
        half3 wear=CastWear(ws,n);
        float3 obj=TransformWorldToObject(ws);
        float2 fabric=obj.xy+obj.z*float2(.22,.681);
        half edge=pow(1-saturate(dot(view,n)),3);
        half3 gloss=reflect(-view,n);
        half shimmer=pow(saturate(dot(gloss,keyDir)),64);
        if(id==3) { albedo=half3(.003,.007,.011)+half3(.09,.27,.32)*edge+.35*shimmer+
            half3(.013,.045,.062)*pow(saturate(gloss.y+.18),7); return; }
        float thread=PetrelSalt(fabric*271);
        float salt=PetrelSalt(fabric*19);
        half3 oilskin=lerp(half3(.033,.082,.097),half3(.26,.35,.296),.56*salt+.33*thread);
        if(id==11)oilskin*=half3(.23,.22,.29);
        albedo=(.29+.29*ao+.19*n.y+.26*wear.b)*oilskin+.18*lit+.12*edge+.087*shimmer;
        return;
    }
    if(_Petrel.w>9.5 && _Petrel.w<12.5)
    {
        float3 obj=TransformWorldToObject(ws);
        float2 uv=obj.xy+obj.z*float2(.74,.63);
        half3 wear=CastWear(ws,n);
        float grain=PetrelSalt(uv*26);
        float growth=PetrelSalt(uv*4)+.23*grain;
        half light=.38+.29*ao+.33*saturate(dot(n,keyDir))+.14*n.y;
        half rim=pow(1-saturate(dot(n,view)),2);
        if(_Petrel.w==12)
        {
            float ledge=sin(32*obj.y+2.71*obj.x+growth*4);
            half3 shale=lerp(half3(.02,.049,.071),half3(.21,.268,.29),saturate(.52*growth+.14*ledge+.31*grain));
            if(id==13)shale*=half3(1.24,.96,.81);
            if(id==8)shale=lerp(half3(.026,.182,.107),half3(.31,.42,.122),grain);
            float rust=smoothstep(.84,1.12,growth)*(.31+.69*grain);
            albedo=(shale+half3(.29,.126,.063)*rust)*light*(.64+.52*wear.b)+.24*lit+.04*rim;
            return;
        }
        // Keep the foot cool in the silt. New polyps spread colour from the
        // tips down the branches with the same continuous scale as the mesh.
        bool fan=_Petrel.w==10;
        float stretch=length(TransformObjectToWorldDir(float3(1,0,0),false));
        float scale=_Petrel.x>0?saturate(stretch*_Petrel.x):1;
        float height=saturate((ws.y-_Petrel.y)*(fan?.61:1.15)/max(.14,scale)+.19*growth-.08);
        half pigment=smoothstep(.25,.97,scale+.32*(height-.45));
        half3 bark=lerp(half3(.078,.085,.091),half3(.38,.34,.247),saturate(height+.19*grain));
        half3 stem=lerp(bark,fan?half3(.54,.035,.047):half3(.037,.132,.36),pigment);
        half3 polyp=lerp(bark*1.14,fan?half3(1.46,.31,.094):half3(.015,.85,.615),pigment);
        float pore=smoothstep(.69,.81,PetrelSalt(uv*229))*saturate(1-length(fwidth(uv))*128);
        half3 living=lerp(stem,polyp,height);
        if(id==10 || id==2)living=lerp(polyp,fan?half3(1.43,.77,.31):half3(.45,1,.77),
            (.32+.41*grain)*(.26+.74*pigment));
        if(id==11)living=stem*.24;
        half shine=pow(saturate(dot(reflect(-view,n),keyDir)),26);
        albedo=living*(.69+.44*wear.b+.2*grain-.21*pore)*light+.12*shine+.089*lit+rim*polyp*.33;
        return;
    }
    if(_Petrel.w>7.5 && _Petrel.w<12.5)
    {
        // Rough sedimentary strata on the mine set and distinct return lanterns.
        float3 obj=TransformWorldToObject(ws);
        half3 guide=_Petrel.w>8.5?half3(.044,.78,1.35):half3(1.45,.47,.041);
        float3 knot=q*float3(.88,1.15,1.2);
        float pool=1/(1+dot(knot,knot));
        half3 mine=lit*half3(.37,.47,.56);
        if(id==4 || id==13)
        {
            float2 uv=obj.xz+obj.y*float2(.25,1.3);
            float erosion=PetrelSalt(uv*1.82)+.38*PetrelSalt(uv*7.43);
            float bed=sin(obj.y*34+obj.x*1.6+erosion*3.8);
            float flakes=PetrelSalt(uv*99);
            mine*=.67+.33*erosion+.15*bed+.23*flakes;
            mine+=half3(.19,.107,.043)*smoothstep(.89,1.37,erosion)*(.48+.52*bed);
        }
        if(id==7 || id==9 || id==11)
        {
            half3 wear=CastWear(ws,n);
            half3 r=reflect(-view,n);
            half pitting=PetrelSalt(obj.xy*197+obj.z*float2(173,157));
            mine*=.47+.29*pitting+.43*wear.b;
            mine+=half3(.041,.083,.077)*smoothstep(.32,.79,PetrelSalt(obj.xy*19+obj.z*float2(12,17)))*wear.r;
            mine+=wear.r*pow(saturate(dot(r,keyDir)),lerp(84,11,wear.g))*half3(.45,.51,.43);
            mine+=half3(.23,.081,.027)*wear.b*smoothstep(.39,.74,PetrelSalt(obj.xy*16));
        }
        localGlow=(.27+base)*guide*pool*(.33+.71*ao);
        albedo=mine;
        return;
    }
    if(_Petrel.w>3.5 && _Petrel.w<12.5)
    {
        float3 obj=TransformWorldToObject(ws);
        float2 patchUV=obj.xy+obj.z*float2(.81,.46);
        float tooth=PetrelSalt(patchUV*174);
        float grain=PetrelSalt(patchUV*59);
        if(_Petrel.w>6.5)
        {
            half3 fossil=lerp(half3(.33,.17,.06),half3(.94,.793,.51),.29+.63*grain);
            albedo=fossil*(.39+.55*ao+.23*n.y+.21*tooth)+.16*lit;
            return;
        }
        half edge=pow(1-saturate(dot(n,view)),2);
        half3 glass=_Petrel.w<4.5?half3(.015,.41,.218):_Petrel.w<5.5?half3(.17,.59,.75):half3(.88,.24,.032);
        half3 r=reflect(-view,n);
        half glint=pow(saturate(dot(r,keyDir)),12);
        half3 haze=glass*(.68+.37*grain+.19*tooth+.38*n.y)+edge*half3(.21,.39,.47);
        albedo=haze*(.62+.39*ao)+glint*half3(.33,.32,.251)+half3(.14,.131,.098)*pow(tooth,4);
        return;
    }
#endif
    if(_Petrel.w>2.5)q=TransformWorldToObject(ws)+float3(0,1,-2.3);
    float3 local=TransformWorldToObject(ws);
    half3 result=lit*half3(.56,.72,.77);
    // Project the eight chased shells along the moving door's own axes.
    // Geometry has separate upper compass points and a narrow rolled bezel.
    if(_Petrel.w==1.25 && id==2)
    {
        float3 origin=TransformObjectToWorld(float3(0,0,0));
        float3 x=TransformObjectToWorldDir(float3(1,0,0));
        float3 y=TransformObjectToWorldDir(float3(0,1,0));
        float2 st=float2(dot(ws-origin,x),dot(ws-origin,y))/.96+.5;
        half3 press=UnpackNormalScale(SAMPLE_TEXTURE2D(_PetrelRose,sampler_PetrelRelief,st),1.06);
        half3 layer=SAMPLE_TEXTURE2D(_PetrelRoseWear,sampler_PetrelSurface,st).rgb;
        half3 normal=normalize(n*press.z+press.x*x+press.y*y);
        n=normal;
        half3 light=keyDir;
        half3 eye=reflect(-view,normal);
        half sun=pow(saturate(dot(eye,light)),lerp(124,22,layer.g));
        half polish=layer.b;
        half3 metal=lerp(half3(.013,.065,.072),half3(.659,.286,.077),polish);
        half reflected=.45+.45*sin(eye.y*9+eye.x*2);
        half3 sheen=lerp(half3(.173,.361,.466),half3(.969,.543,.189),polish);
        half3 coat=metal*(.29+.69*saturate(dot(normal,light)))+sheen*(.033+sun+.18*reflected*reflected);
        result=(.11*result+coat)*layer.r*(.55+.45*ao);
    }
    // Brass is burnished on the rim and darkens to verdigris in recesses.
    if(id==7 || id==9 || id==11)
    {
        half3 finish=CastWear(ws,n);
        float2 p=local.xy+local.z*float2(.73,.51);
        float2 uv=p*12;
        float crust=.58*PetrelSalt(uv)+.26*PetrelSalt(uv*3.61)+.16*PetrelSalt(uv*13.3);
        float pits=PetrelSalt(uv*18);
        float grains=PetrelSalt(float2(length(p)*792,crust*2));
        float worn=saturate(1-length(fwidth(p))*72);
        half tarnish=smoothstep(.48,.79,crust+.2*(1-ao)+.059*pits);
        float2 micro=float2(PetrelSalt(uv*18+1),pits)-.5;
        n=normalize(n+half3(micro*(.12+tarnish*.29)*worn,0));
        half3 bronze=id==11?half3(.102,.144,.146):id==7?half3(.87,.458,.136):half3(.44,.19,.064);
        half3 cast=lerp(bronze,half3(.018,.138,.113),.74*tarnish);
        result=(.12*result+cast*(.75+.25*finish.b))*(.81+.2*crust+.19*worn*(grains-.5))*finish.r;
    }
    else if(id==4 || id==13 || id==5)
    {
        float2 p=float2(q.x*.73+q.z,q.y*1.84+q.x*.23);
        float grit=PetrelSalt(p*5)*.61+PetrelSalt(p*46)*.39;
        float bands=sin(p.y*8.3+3*grit+sin(p.x*2));
        result*=.54+.64*grit+.14*bands;
        result=lerp(result,half3(.008,.091,.078)*(.44+.71*ao),saturate(n.y*.87+grit-.67));
    }
    else if(id==10)
    {
        // Ivory inlays on the drums, old paper in the recess.
        result+=half3(.38,.289,.157)*ao;
    }
    if(_Petrel.w>2.5)
    {
        if(id==11)result=half3(.012,.036,.049)+result*.27;
        if(_Petrel.z>0 && (id==6 || id==8 || id==10))
        {
            float2 plate=local.xy+local.z*float2(.29,.75);
            float speckle=PetrelSalt(plate*201);
            half3 rim=id==10?half3(.94,.79,.55):_Petrel.z>1.5?half3(.042,.36,.54):half3(.81,.167,.051);
            if(id==8)rim*=half3(.68,.38,.34);
            float pores=PetrelSalt(plate*386)-.5;
            if(id==10)
            {
                float arch=sin(154*local.y+16*local.x+2*PetrelSalt(plate*18));
                rim*=half3(.79,.68,.54)+.099*arch+.22*pores;
            }
            n=normalize(n+.087*half3(pores,PetrelSalt(plate*298)-.5,speckle-.5));
            half3 shine=reflect(-view,n);
            half glint=pow(saturate(dot(shine,keyDir)),39);
            albedo=rim*(.38+.4*ao+.27*n.y+.18*speckle)+.19*lit+.25*glint;
            return;
        }
        if(_Petrel.z<0 && (id==6 || id==2))
        {
            float stripe=PetrelSalt(local.xy*float2(28,2)+local.z*18);
            half3 leaf=lerp(half3(.021,.118,.063),half3(.39,.608,.156),stripe*.63+(id==6?.04:.32));
            albedo=leaf*(.46+.42*ao+.31*n.y)+.17*lit;
            return;
        }
        if(id==6)
        {
            // Coarse orange twill on the bladder, faded at the shoulder.
            float2 st=local.xy+local.z*float2(.21,.71);
            float weave=sin((st.x+st.y)*1740)*sin((st.x-st.y)*1480);
            half thread=lerp(.68,1,PetrelSalt(st*241))+.11*weave*saturate(1-length(fwidth(st))*400);
            half3 cloth=_Petrel.x==2?half3(.753,.021,.017):half3(.84,.18,.024);
            result=cloth*(.51+.43*ao+.22*n.y)*thread+.12*lit;
        }
        albedo=result;
        return;
    }
    if(_Petrel.w>1.5)
    {
        float r=length(q.xz);
        float crest=pow(saturate(q.y/1.79),3);
        float tide=.93+.07*sin(_Time.y*1.49+q.z);
        float ripple=sin(29*q.y+6*PetrelSalt(q.xz*8)+_Time.y*.68);
        float mineral=saturate(.28+.26*ripple+.4*ao);
        float hot=(.058+.69*crest)*saturate(1.45-r*.64);
        result=lerp(result,result*half3(1.61,.81,.55)+half3(.082,.024,.003),mineral);
        localGlow+=half3(1.23,.192,.008)*hot*mineral*tide*(id==9?1.78:.74);
        albedo=result;
        return;
    }
    float3 lantern=float3(abs(q.x)-1.19,q.y-1.48,q.z-.13);
    float3 entrance=q-float3(-.97,1.89,-5.2);
    float3 clue=q-float3(0,3.96,-.62);
    float light=1/(1+5*dot(lantern,lantern))+1.27/(1+3*dot(entrance,entrance))+.88/(1+6*dot(clue,clue));
    localGlow+=half3(.53,.206,.043)*light*(.27+.73*ao)*(.19+base);
    float phase=dot(q,float3(6.1,3.1,5.3))+sin(q.y*13+_Time.y*.57)+sin(q.x*4.3+q.z*7.1);
    float caustic=pow(saturate(.5+.5*sin(phase+_Time.y*.71)),7);
    result+=half3(.033,.122,.138)*caustic*saturate(n.y+.24)*ao;
    albedo=result;
}
