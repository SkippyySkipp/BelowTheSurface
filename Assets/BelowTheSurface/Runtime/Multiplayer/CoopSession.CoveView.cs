using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class CoveView
        {
            internal readonly Vector3 anchor;
            readonly Transform root;
            readonly bool server;
            Transform hull,door,skate;
            BoxCollider irisStop;
            readonly Transform[] wrasse=new Transform[9];
            readonly Transform[] strakes=new Transform[3],mirrors=new Transform[3],taps=new Transform[3];
            readonly Transform[] fins=new Transform[4];
            readonly LineRenderer[] rays=new LineRenderer[4];
            Material beam;
            Light glow;
            MeshRenderer[] detail;
            int last=-1;
            bool solid,full=true;
            internal CoveView(DivePlot site,Transform owner,bool headless)
            {
                anchor=site.bed;
                server=headless;
                root=NewPart("Field permit",owner,Vector3.zero);
                root.SetPositionAndRotation(anchor,Quaternion.identity);
                var desk=NewPart("Field office",root,Vector3.back*11.44f);
                Block(desk,Vector3.up*.952f,new Vector3(.794f,1.98f,.511f));
                if(!server)FoundryPart("PloverPost",desk,Vector3.zero);
            }
            void MakeHull()
            {
                hull=NewPart("Plover",root,Vector3.zero);
                var side=new[]{"Bilge","Belt","Rail"};
                for(int k=0;k<3;k++)
                {
                    float y=(k-1)*2.52f-1.26f;
                    float half=k==0?2.59f:k==1?3.2f:3.522f;
                    // Two ladders of clear space through the full-width deck openings.
                    if(k==0)Block(hull,Vector3.up*(y-.077f),new Vector3(2*half,.158f,12));
                    else for(int j=-1;j<=1;j+=2)
                    {
                        Block(hull,new Vector3(0,y-.132f,3.989f*j),new Vector3(2*half,.268f,4.18f));
                        Block(hull,new Vector3(j*(half+1.832f)*.5f,y-.089f,0),new Vector3(half-1.832f,.181f,3.913f));
                    }
                    // Only the middle belt opens. Each cut leaves both adjacent uprights intact.
                    var group=strakes[k]=NewPart(DivePlot.Bays[k],hull,Vector3.forward*((k-1)*3.981f));
                    for(int j=-1;j<=1;j+=2)
                    {
                        var port=NewPart("Chine",group,Vector3.zero);
                        var outer=NewPart("Riveted shell",hull,group.localPosition);
                        var rotation=Quaternion.Euler(0,j<0?180:0,0);
                        port.localRotation=outer.localRotation=rotation;
                        Block(port,new Vector3(3.57f,-.013f,0),new Vector3(.367f,2.572f,3.909f));
                        Block(outer,new Vector3(3.587f,2.503f,0),new Vector3(.406f,2.523f,3.929f));
                        var bilge=NewPart("Tumblehome",outer,new Vector3(3.134f,-2.526f,0));
                        bilge.localRotation=Quaternion.Euler(0,0,-14.77f);
                        Block(bilge,Vector3.zero,new Vector3(.289f,2.679f,3.929f));
                        if(!server)for(int deck=0;deck<3;deck++)FoundryPart("Plover"+side[deck],deck==1?port:outer,Vector3.zero);
                    }
                    var stand=NewPart("Light stand",hull,DivePlot.Lights[k]);
                    Block(stand,Vector3.down*.397f,new Vector3(.699f,1.712f,.574f));
                    mirrors[k]=NewPart("Gimbal",stand,Vector3.zero);
                    if(!server)
                    {
                        FoundryPart("PloverStand",stand,Vector3.zero);
                        FoundryPart("PloverLens",mirrors[k],Vector3.zero);
                        taps[k]=NewPart("Scuttle",hull,new Vector3(-2.118f,y+1.26f,-6.055f));
                        FoundryPart("PloverValve",taps[k],Vector3.zero);
                    }
                }
                for(int j=-1;j<=1;j+=2)foreach(float z in new[]{-5.95f,-2,2,5.95f})
                    Block(hull,new Vector3(j*3.496f,0,z),new Vector3(.336f,7.46f,.279f));
                foreach(float z in new[]{-5.95f,-2,2,5.95f})
                    Block(hull,new Vector3(0,3.806f,z),new Vector3(6.831f,.318f,.252f));
                door=NewPart("Sun door",hull,DivePlot.Panel);
                Block(door,Vector3.zero,new Vector3(1.602f,1.573f,.203f));
                irisStop=door.GetComponent<BoxCollider>();
                Block(hull,DivePlot.Panel+Vector3.forward*1.144f,new Vector3(1.742f,1.978f,.16f));
                for(int i=-1;i<=1;i+=2)
                {
                    // A side-resting hull must admit a 1.8 m upright diver
                    // through the same opening as an upright one.
                    Block(hull,DivePlot.Panel+new Vector3(1.073f*i,0,.534f),new Vector3(.15f,2.26f,1.32f));
                    for(int j=0;j<3;j++)
                        Block(hull,new Vector3((i<0?-2.118f:2.118f),(j-1)*2.52f,-5.76f),new Vector3(.456f,2.413f,.452f));
                    Block(hull,new Vector3(i*2.415f,1.127f,6.701f),new Vector3(.276f,5.04f,1.212f));
                }
                if(server)return;
                FoundryPart("CutwaterIris",hull,DivePlot.Panel+Vector3.forward*.205f);
                FoundryPart("CutwaterProw",hull,Vector3.zero);
                FoundryPart("CutwaterStern",hull,Vector3.zero);
                FoundryPart("PloverSun",door,Vector3.zero);
                foreach(string piece in new[]{"Ribs","Keel","Main","Upper"})
                    FoundryPart("Plover"+piece,hull,Vector3.zero);
                detail=System.Array.FindAll(hull.GetComponentsInChildren<MeshRenderer>(),x=>x.name.EndsWith("Trim",System.StringComparison.Ordinal));
                beam=new Material(Resources.Load<Shader>("Haven/PloverLight"));
                for(int j=0;j<4;j++)
                {
                    var ray=rays[j]=NewPart("Refraction",hull,Vector3.zero).gameObject.AddComponent<LineRenderer>();
                    ray.useWorldSpace=false;
                    ray.positionCount=2;
                    ray.startWidth=j==0?.917f:.39f;
                    ray.endWidth=.297f;
                    ray.sharedMaterial=beam;
                }
                glow=NewPart("Projection",hull,DivePlot.Panel+Vector3.back*.56f).gameObject.AddComponent<Light>();
                glow.range=3;
            }
            void Reserve(float phase,float range)
            {
                if(!skate)
                {
                    skate=NewPart("Speckled thornback",root,Vector3.zero);
                    FoundryPart("SkateBody",skate,Vector3.zero);
                    for(int side=0;side<2;side++)
                    {
                        var wing=fins[side*2]=NewPart("Wing",skate,Vector3.zero);
                        wing.localScale=new Vector3(side==0?1:-1,1,1);
                        FoundryPart("SkateRoot",wing,Vector3.zero);
                        var tip=fins[side*2+1]=NewPart("Tip",wing,Vector3.right*.736f);
                        FoundryPart("SkateTip",tip,Vector3.zero);
                    }
                }
                skate.gameObject.SetActive(range<82*82);
                if(!skate.gameObject.activeSelf)return;
                // Glide, settle, then rise from the bed. Tips lag the shoulder downstroke.
                float beat=.205f*phase;
                float low=Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Sin(beat)-.61f)*3.69f));
                float a=.17f*phase+.322f*Mathf.Sin(.41f*phase);
                var p=new Vector3(Mathf.Sin(a)*5,1.814f+.318f*Mathf.Sin(2*a),Mathf.Cos(a)*4.143f);
                p.y=Mathf.Lerp(p.y,Seafloor.Height(anchor+p)-anchor.y+.36f,low);
                skate.localPosition=p;
                skate.localRotation=Quaternion.LookRotation(new Vector3(5*Mathf.Cos(a),.44f*Mathf.Cos(2*a),-4.143f*Mathf.Sin(a)))*
                    Quaternion.Euler(6*low,0,7*Mathf.Sin(a));
                for(int j=0;j<2;j++)
                {
                    float flap=phase*3.164f+.06f*j;
                    fins[2*j].localRotation=Quaternion.Euler(0,0,(j==0?1:-1)*(1-low)*19*Mathf.Sin(flap));
                    fins[2*j+1].localRotation=Quaternion.Euler(0,0,(1-low)*27*Mathf.Sin(flap-1.37f));
                }
            }
            void SetRays(DivePlot site)
            {
                int path=site.Path;
                for(int j=0;j<4;j++)
                {
                    var ray=rays[j];
                    ray.enabled=j<=path+1;
                    if(j>0)
                    {
                        var source=DivePlot.Lights[j-1];
                        var next=j==3?DivePlot.Panel:DivePlot.Lights[j];
                        var outgoing=j<=path?(next-source).normalized:
                            Quaternion.Euler(0,90f*(site.Mark(j-1)-site.Required(j-1)),0)*(next-source).normalized;
                        Vector3 incoming=j==1?Vector3.down:(source-DivePlot.Lights[j-2]).normalized;
                        var normal=(incoming-outgoing).normalized;
                        if(normal.sqrMagnitude>.01f)mirrors[j-1].localRotation=Quaternion.LookRotation(normal);
                        ray.SetPosition(0,source);
                        ray.SetPosition(1,j<=path?next:source+outgoing*1.15f);
                    }
                    else
                    {
                        ray.SetPosition(0,DivePlot.Lights[0]+Vector3.up*7.29f);
                        ray.SetPosition(1,DivePlot.Lights[0]);
                    }
                }
                Color tint=site.tint switch{1=>new Color(.151f,.874f,1),2=>new Color(.696f,.291f,1),_=>new Color(1,.678f,.18f)};
                glow.color=tint;
                beam.SetColor("_Tint",tint);
            }
            // One shoal per cut, running across the belt. The centre lane
            // stays aft of the mirror. Shorten the stroke on a steep roll so
            // the bottom of the arc never reaches the seabed.
            void WindowFish(DivePlot site,bool visible,float time)
            {
                float reach=Mathf.Abs(site.roll)>45?3.886f:4.927f;
                for(int i=0;i<wrasse.Length;i++)
                {
                    int bay=i/3,lane=i%3;
                    bool show=visible && (site.holes&(1<<bay))!=0;
                    var fish=wrasse[i];
                    if(!show)
                    {
                        if(fish && fish.gameObject.activeSelf)fish.gameObject.SetActive(false);
                        continue;
                    }
                    if(!fish)
                    {
                        fish=wrasse[i]=FoundryPart("ChorusShoal",hull,Vector3.zero);
                        fish.localScale=Vector3.one*(.626f+.097f*lane);
                    }
                    if(!fish.gameObject.activeSelf)fish.gameObject.SetActive(true);
                    float a=time*.429f+bay*2.17f-lane*.311f+site.seed%19;
                    float side=.21f*(lane-1);
                    float s=Mathf.Sin(a),c=Mathf.Cos(a);
                    fish.localPosition=new Vector3(reach*s,.081f*Mathf.Sin(3*a)+side,
                        (bay-1)*3.981f-.313f+.501f*c-side);
                    var tangent=new Vector3(reach*c,.243f*Mathf.Cos(3*a),-.501f*s);
                    fish.localRotation=Quaternion.LookRotation(tangent)*Quaternion.Euler(0,4.7f*Mathf.Sin(a*14+i),0);
                }
            }
            internal void Show(DivePlot site,float range,float time)
            {
                if(!server && site.kind==2)Reserve(time+site.seed%41,range);
                else if(skate && skate.gameObject.activeSelf && (!site.Station || !site.Landed || range>=64*64))skate.gameObject.SetActive(false);
                if(!site.Station)
                {
                    if(hull && hull.gameObject.activeSelf)hull.gameObject.SetActive(false);
                    return;
                }
                if(!hull)MakeHull();
                if(!hull.gameObject.activeSelf)hull.gameObject.SetActive(true);
                if(last!=site.revision)
                {
                    bool snap=last<0 || !solid || server;
                    last=site.revision;
                    for(int i=0;i<3;i++)
                    {
                        strakes[i].gameObject.SetActive((site.holes&(1<<i))==0);
                        if(!server)taps[i].localRotation=Quaternion.Euler(0,0,(site.flood&(1<<i))==0?0:143);
                    }
                    solid=site.Landed;
                    foreach(var obstacle in hull.GetComponentsInChildren<Collider>(true))obstacle.enabled=solid;
                    // This is a retracting screen, never a moving collider
                    // that can pin a swimmer against the port wall. The fixed
                    // mural and jambs behind it remain solid on both peers.
                    irisStop.enabled=solid && !site.opened;
                    if(snap || !site.opened)door.localPosition=DivePlot.Panel+(site.opened?Vector3.left*1.52f:Vector3.zero);
                    if(!server)SetRays(site);
                    if(solid)hull.SetPositionAndRotation(site.Pivot,site.Angle);
                }
                if(!solid)
                {
                    var clock=System.DateTimeOffset.UtcNow;
                    float timeLeft=(float)(clock.ToUnixTimeMilliseconds()*.001-site.dropped);
                    float t=site.Due(clock.ToUnixTimeSeconds())?1:site.Moving?Mathf.SmoothStep(0,1,timeLeft/DivePlot.Seconds):0;
                    var sea=OceanRenderer.Active.Settings.waterLevel;
                    var high=site.Pivot;high.y=sea-4.817f+.086f*Mathf.Sin(time*1.24f);
                    hull.position=Vector3.Lerp(high,site.Pivot,t);
                    float pitch=(site.first-1)*Mathf.Sin(t*Mathf.PI)*11;
                    hull.rotation=Quaternion.Euler(pitch,0,Mathf.Lerp(site.trim*5,site.roll,t));
                }
                if(server)return;
                WindowFish(site,solid && range<37*37,time);
                bool highDetail=range<(full?72*72:58*58);
                if(highDetail!=full)
                {
                    full=highDetail;
                    foreach(var piece in detail)piece.enabled=full;
                }
                var target=site.opened?Vector3.left*1.52f:Vector3.zero;
                door.localPosition=Vector3.MoveTowards(door.localPosition,DivePlot.Panel+target,Time.deltaTime*1.27f);
                glow.intensity=full && solid && site.Lit?1.81f+Mathf.Sin(time)*.23f:0;
                int active=site.Path;
                float hour=Mathf.Repeat(MidnightShoal.Day(OceanRenderer.Active),1)*24;
                for(int j=0;j<4;j++)rays[j].enabled=full && solid && j<=active+1;
                rays[0].startWidth=hour is >=6 and <18?.944f:.328f;
            }
            internal void Remove()
            {
                CloseSlip();
                ReleaseChapel();
                ReleaseGiants();
                RemoveWatchPart(root);
                if(fineSand)Destroy(fineSand);
                if(millInk)Destroy(millInk);
                if(reefInk)Destroy(reefInk);
                if(aeration)Destroy(aeration);
                if(beam)Destroy(beam);
                if(bottleGlass)Destroy(bottleGlass);
            }
        }
    }
}
