using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class CoveView
        {
            Transform nave,transept,understudy,fulcrum,lectern;
            readonly Transform[] shutters=new Transform[3],apparitions=new Transform[3],sight=new Transform[3];
            readonly Light[] sconces=new Light[3];
            Material gauze,echoTrace,powder;
            ParticleSystem dust;long puff;
            LineRenderer borrowed;
            readonly LineRenderer[] probeLines=new LineRenderer[3];
            readonly float[] probeAt=new float[3];
            int probeRead;
            int caseID,caseCycle,caseDecision;
            bool mapping;
            Transform galleryDeck,cabinDeck;
            Transform lastTable,minuteHand,foundering,looseLoad,surveyPin,otherVessel;
            int crossing;
            Light registerLamp;
            internal void CrossedDecks(DivePlot site,float range,float clock)
            {
                WeightFloor(site,range);
                ShowSlip(site,range,clock);
                // Collision and render roots agree in headless and hosted play.
                // Both ends of each passage stay open, even while solving a case.
                var file=site.chapel;
                if(file==null || file.page!=1 || !site.Station || !site.Landed || range>70*70)
                {
                    if(galleryDeck)RemoveWatchPart(galleryDeck);
                    galleryDeck=cabinDeck=null;registerLamp=null;
                    return;
                }
                if(!galleryDeck)
                {
                    galleryDeck=NewPart("Overlapping hulls",root,LowChapel.Base(site)-site.bed);
                    Block(galleryDeck,new Vector3(-.18f,-.092f,-1.65f),new Vector3(8.51f,.142f,3.36f));
                    for(int i=0;i<3;i++)
                    {
                        var pos=file.Target(site.seed,i);
                        Block(galleryDeck,pos,new Vector3(1.82f,2.17f,.22f));
                        Block(galleryDeck,new Vector3(pos.x,2.711f,-.402f),new Vector3(1.79f,.152f,.834f));
                    }
                    for(int side=-1;side<=1;side+=2)
                        foreach(float z in new[]{-2.9f,-.55f})
                            Block(galleryDeck,new Vector3(-.18f+side*4.15f,1.47f,z),new Vector3(.265f,2.95f,.261f));
                    if(!server)Relic("SmewGallery",galleryDeck,Vector3.zero,1);
                }
                int lane=file.PassageSide(site.seed);
                if(cabinDeck && (!file.Passage || crossing!=lane))
                {
                    RemoveWatchPart(cabinDeck);
                    cabinDeck=null;registerLamp=null;
                }
                if(!file.Passage)return;
                if(!cabinDeck)
                {
                    crossing=lane;
                    cabinDeck=NewPart("Lost mail room",galleryDeck,file.Gangway(site.seed));
                    Block(cabinDeck,new Vector3(0,-.098f,2.775f),new Vector3(3.03f,.154f,5.14f));
                    Block(cabinDeck,new Vector3(0,3.153f,2.816f),new Vector3(2.21f,.167f,4.68f));
                    for(int j=-1;j<=1;j+=2)
                    {
                        Block(cabinDeck,new Vector3(1.315f*j,1.12f,2.849f),new Vector3(.191f,2.28f,4.757f));
                        Block(cabinDeck,new Vector3(1.183f*j,2.454f,2.845f),new Vector3(.291f,.551f,4.746f));
                    }
                    Block(cabinDeck,new Vector3(.927f,1.002f,3.44f),new Vector3(.684f,.38f,.67f));
                    if(server)return;
                    Relic("SmewCoach",cabinDeck,Vector3.zero,1);
                    Relic("SmewRegister",cabinDeck,new Vector3(.91f,1.168f,3.44f),1);
                    for(int side=-1;side<=1;side+=2)
                        Relic("GannetClaim",cabinDeck,new Vector3(side*.823f,1.136f,.261f),.611f);
                    Relic("GannetDaymark",cabinDeck,new Vector3(-.945f,1.191f,4.868f),.643f);
                    for(int i=0;i<2;i++)
                    {
                        var lamp=NewPart("Mail light",cabinDeck,new Vector3(i==0?0:.41f,1.947f,i==0?.613f:3.343f)).gameObject.AddComponent<Light>();
                        lamp.range=3.4f;lamp.intensity=i==0?1.85f:2.35f;
                        lamp.color=new Color(.334f,.927f,.882f);
                        if(i==1)registerLamp=lamp;
                    }
                }
                if(registerLamp)registerLamp.color=file.Copied(site.seed)?new Color(.44f,.915f,.844f):new Color(1,.694f,.32f);
            }
            void ReleaseChapel()
            {
                if(nave)RemoveWatchPart(nave);
                if(gauze)Destroy(gauze);
                if(powder)Destroy(powder);
                dust=null;puff=0;
                if(echoTrace)Destroy(echoTrace);
                nave=transept=understudy=fulcrum=lectern=null;
                lastTable=minuteHand=foundering=looseLoad=surveyPin=otherVessel=null;
                borrowed=null;
                probeRead=0;
                for(int i=0;i<3;i++)probeLines[i]=null;
                for(int i=0;i<3;i++)shutters[i]=apparitions[i]=sight[i]=null;
                caseID=0;
            }
            Transform Relic(string name,Transform parent,Vector3 at,float size)
            {
                var t=FoundryPart(name,parent,at);
                t.localScale=Vector3.one*size;
                return t;
            }
            void Mirage(Transform arch)
            {
                if(!gauze)gauze=new Material(Resources.Load<Shader>("Haven/Glazing"));
                var b=new MaterialPropertyBlock();
                b.SetFloat("_DryGlass",2);
                foreach(var r in arch.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots=r.sharedMaterials;
                    for(int k=0;k<slots.Length;k++)slots[k]=gauze;
                    r.sharedMaterials=slots;
                    r.SetPropertyBlock(b);
                }
            }
            void Emblem(Transform t,int k)
            {
                if(k==0)Relic("VesperArch",t,new Vector3(0,-.52f,0),.228f);
                if(k==1)Relic("OspreyStack",t,new Vector3(0,-.45f,0),.125f);
                if(k==2)Relic("VesperPlumb",t,new Vector3(0,.485f,0),1.991f).localRotation=Quaternion.Euler(180,0,0);
            }
            // The chart sits on the near side, below the three working ports.
            // All parts are visual only. A diver can still swim out either way.
            void BuildReconstruction()
            {
                lastTable=NewPart("Drift chart",nave,new Vector3(0,.533f,-.902f));
                lastTable.localRotation=Quaternion.Euler(-15,0,0);
                Relic("RedstartBoard",lastTable,Vector3.zero,1);
                for(int side=-1;side<=1;side+=2)
                    Relic("WindwatchBase",nave,new Vector3(side*1.032f,-.232f,-.899f),.83f);
                foundering=NewPart("Last watch",lastTable,Vector3.zero);
                Relic("WayfarerSkiff",foundering,Vector3.zero,.652f);
                Relic("WayfarerSail",foundering,new Vector3(0,.06f,.042f),.517f);
                otherVessel=Relic("WayfarerSkiff",lastTable,Vector3.zero,.601f);
                surveyPin=Relic("VesperPlumb",lastTable,Vector3.zero,.53f);
                looseLoad=Relic("StormbirdFloat",lastTable,Vector3.zero,.32f);
                echoTrace=ThreadColor(new Color(.248f,.952f,.881f,1.34f));
                borrowed=FineLine(lastTable,echoTrace,.018f,2);
                lastTable.gameObject.SetActive(false);
            }
            void PlayReconstruction(LowChapel c,int seed,long ms)
            {
                bool showing=c.clues==7;
                if(lastTable.gameObject.activeSelf!=showing)lastTable.gameObject.SetActive(showing);
                minuteHand.gameObject.SetActive(showing);
                if(!showing)
                {
                    apparitions[1].localRotation=apparitions[2].localRotation=Quaternion.identity;
                    return;
                }
                int rig=c.wreckDials,minutes=LowChapel.WreckMinutes(rig);
                int load=LowChapel.WreckLoad(rig),tide=LowChapel.WreckFlow(rig);
                float t=Mathf.Clamp01((ms-c.wreckAt)%5100/3240f);
                float elapsed=minutes*t;
                float surge=1-Mathf.Pow(1-Mathf.Clamp01(t*3.3f),3);
                int cause=c.wreckFiled?c.Address(seed):-1;
                float breach=cause==2?.132f*t:0;
                float strike=cause==1?Mathf.Sin(Mathf.PI*surge):0;
                float slide=cause==0?.117f*surge*load:0;
                minuteHand.localRotation=Quaternion.Euler(0,0,-90*minutes);
                apparitions[1].localRotation=Quaternion.Euler(0,0,-9*LowChapel.WreckList(rig));
                apparitions[2].localRotation=Quaternion.Euler(0,48*tide,0);
                foundering.localPosition=new Vector3(slide+.052f*strike,.122f-breach,.213f);
                foundering.localRotation=Quaternion.Euler(8*t+37*breach,11*strike,-9*load*elapsed+14*strike);
                if(otherVessel.gameObject.activeSelf!=(cause==1))otherVessel.gameObject.SetActive(cause==1);
                otherVessel.localPosition=new Vector3(-1.237f+.849f*surge,.114f,.173f+.16f*t);
                otherVessel.localRotation=Quaternion.Euler(0,90-42*surge,0);
                // One brass pin shows the recorded endpoint. The model drifter
                // starts at the loaded rail and then runs with the current.
                surveyPin.localPosition=new Vector3(.228f*LowChapel.WreckDrift(c.WreckLog(seed)),.054f,-.429f);
                var origin=new Vector3(.228f*load,.172f,.076f);
                var point=origin+new Vector3(.228f*tide*elapsed,0,-.414f*t);
                looseLoad.localPosition=point;
                looseLoad.localRotation=Quaternion.Euler(0,42*t,-13*tide);
                borrowed.SetPosition(0,origin);
                borrowed.SetPosition(1,point);
            }
            void RaiseChapel(DivePlot p,LowChapel c)
            {
                int page=caseID=c.page;
                caseDecision=c.decisions;
                mapping=c.recording;
                caseCycle=c.cycle;
                nave=NewPart("Vesper",root,LowChapel.Base(p)-p.bed);
                if(page==8)
                {
                    echoTrace=ThreadColor(new Color(.959f,.517f,.22f,1.45f));
                    borrowed=FineLine(nave,echoTrace,.023f,2);
                    for(int i=0;i<3;i++)
                    {
                        var dot=sight[i]=NewPart("False sounding",nave,c.Target(p.seed,i));
                        Relic("StormbirdFloat",dot,Vector3.zero,.34f);
                        for(int j=0;j<=i;j++)Relic("VesperPlumb",dot,Vector3.down*(.321f+j*.19f),.379f);
                        sconces[i]=dot.gameObject.AddComponent<Light>();
                        sconces[i].color=new Color(.287f,.854f,1);
                        sconces[i].range=2.1f;
                    }
                    understudy=Specimen(378,1.22f,nave);
                    return;
                }
                fulcrum=NewPart("Inclination",nave,Vector3.zero);
                transept=NewPart("Transept",nave,Vector3.forward*2.11f);
                // The rocker has paired aisles. A central nave would put a
                // column in front of each register.
                for(int j=0;j<(page==1 || page==5?0:page==9?3:2);j++)
                {
                    var arch=Relic("VesperArch",transept,new Vector3(.031f*j,-.345f,j*1.75f),1);
                    if(page==9)Mirage(arch);
                }
                if(page==6)
                {
                    BuildReconstruction();
                    for(int j=-1;j<=1;j+=2)
                    {
                        var deck=Relic(j<0?"PloverUpper":"PloverMain",transept,new Vector3(j*.63f,.029f,1.48f),.36f);
                        deck.localRotation=Quaternion.Euler(j*12,j*47,j*14);
                    }
                }
                if(page==9)
                {
                    dust=NewPart("Fines",nave,new Vector3(0,1.16f,1.85f)).gameObject.AddComponent<ParticleSystem>();
                    dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main=dust.main;
                    main.playOnAwake=false;main.maxParticles=234;
                    main.startColor=new Color(.561f,.528f,.416f,.214f);
                    main.startSize=new ParticleSystem.MinMaxCurve(.036f,.188f);
                    main.startSpeed=new ParticleSystem.MinMaxCurve(.056f,.26f);
                    main.startLifetime=new ParticleSystem.MinMaxCurve(4.1f,10.6f);
                    var form=dust.shape;form.shapeType=ParticleSystemShapeType.Sphere;form.radius=1.71f;
                    var stream=dust.emission;stream.enabled=false;
                    powder=new Material(Resources.Load<Shader>("Haven/VaultFoam"));
                    powder.SetFloat("_Silt",1);
                    dust.GetComponent<ParticleSystemRenderer>().sharedMaterial=powder;
                    lectern=NewPart("Surveyor's mark",transept,new Vector3(0,1.41f,-.02f));
                    Emblem(lectern,c.Address(p.seed));
                    understudy=Relic("VesperArch",transept,new Vector3(-2.38f,-.32f,.67f),.652f);
                    Mirage(understudy);
                }
                if(page is 2 or 7 or 10)
                {
                    understudy=NewPart("Shoal",transept,Vector3.zero);
                    for(int i=0;i<7;i++)
                    {
                        var fish=Specimen(i%2==1?51:50,.291f+.049f*i,understudy);
                        fish.localPosition=new Vector3(Mathf.Sin(i*7.43f)*.811f,i*.149f,-.6f+Mathf.Sin(i*1.83f));
                    }
                }
                for(int n=0;n<3;n++)
                {
                    var q=c.Target(p.seed,n);
                    var foot=q-Vector3.up*1.113f;
                    var column=Relic("CinchWall",fulcrum,foot-Vector3.up*.056f,.387f);
                    TintStudy(column,21);
                    for(int k=-1;k<=1;k+=2)
                    {
                        var shoe=Relic("VesperTile",fulcrum,foot+new Vector3(k*.564f,-.289f,0),1.36f);
                        TintStudy(shoe,21);
                    }
                    Relic("VesperPort",fulcrum,foot,1);
                    for(int j=0;j<3;j++)
                    {
                        var coral=Relic(j==0?"NacreFan":"CormorantKelp",fulcrum,
                            foot+new Vector3(.566f-j*.564f,-.17f,.751f+j*.09f),.38f+.119f*Mathf.Sin(n*7+j));
                        TintStudy(coral,j==0?33:37);
                    }
                    var show=apparitions[n]=NewPart("Trace",fulcrum,q);
                    var hinge=shutters[n]=NewPart("Dog",fulcrum,q+(page==1?Vector3.up:Vector3.left)*.817f);
                    var target=sight[n]=NewPart("Lens",fulcrum,q+Vector3.back*.292f);
                    var l=sconces[n]=target.gameObject.AddComponent<Light>();
                    l.color=new Color(.976f,.637f,.281f);l.range=3.21f;
                    if(page is 1 or 3 or 7)
                    {
                        var cover=Relic("VesperTile",hinge,(page==1?Vector3.down:Vector3.right)*.817f,1.51f);
                        cover.localRotation=Quaternion.Euler(-90,0,0);
                        if(page==1)Emblem(show,c.Window(p.seed,n));
                        if(page==7)for(int j=0;j<=n;j++)
                            Relic("VesperPlumb",hinge,new Vector3(.817f+.187f*(j-n*.5f),-.171f,-.391f),.818f);
                    }
                    else if(page==2)
                    {
                        if(n==0)Haven("Clipper",show,Vector3.zero,.063f).localRotation=Quaternion.Euler(0,70,0);
                        else Relic("PloverValve",show,Vector3.zero,.66f);
                    }
                    else if(page==6)
                    {
                        if(n==0)
                        {
                            Relic("BrineClock",show,Vector3.zero,.55f);
                            minuteHand=Relic("TrestleHand",show,Vector3.back*.126f,1);
                            minuteHand.localScale=new Vector3(1.77f,1.77f,.344f);
                        }
                        if(n==1)Relic("PloverRail",show,Vector3.zero,.19f);
                        if(n==2)Haven("Clipper",show,Vector3.zero,.065f);
                    }
                    else if(page==4)
                    {
                        if(!echoTrace)echoTrace=ThreadColor(new Color(.71f,.531f,.273f,1));
                        probeLines[n]=FineLine(fulcrum,echoTrace,.012f,10);
                        Relic(n==0?"LeadChalk":n==1?"LeadCage":"LeadPlate",show,Vector3.zero,1.25f);
                        probeAt[n]=float.NegativeInfinity;
                    }
                    else if(page==9)
                    {
                        Relic("LeadYoke",fulcrum,q,1);
                        Relic("LeadVent",show,Vector3.zero,1);
                        show.localRotation=Quaternion.Euler(-12,0,0);
                    }
                    else if(page==10 && c.decisions==1)Relic("PloverPost",show,Vector3.down*.708f,.822f);
                    else
                    {
                        for(int j=0;j<=n;j++)
                            Relic("VesperPlumb",show,new Vector3(.31f*(j-n*.5f),-.337f,0),1.25f);
                    }
                }
            }
            internal void ShowChapel(DivePlot p,float distance,float time,long ms)
            {
                var c=p.chapel;
                if(c==null || c.page<=0 || c.page>10 || distance>70*70 || !p.Station || !p.Landed)
                {
                    if(nave)ReleaseChapel();
                    return;
                }
                if(!nave || caseID!=c.page || mapping!=c.recording || caseCycle!=c.cycle || caseDecision!=c.decisions)
                {
                    ReleaseChapel();
                    RaiseChapel(p,c);
                }
                if(caseID==8)
                {
                    borrowed.positionCount=Mathf.Min(12,c.swim?.Count??0);
                    for(int k=0;k<borrowed.positionCount;k++)borrowed.SetPosition(k,c.swim[k]);
                    for(int k=0;k<3;k++)
                    {
                        sight[k].gameObject.SetActive(!c.recording);
                        sconces[k].intensity=c.copyIndex==k?2+.6f*Mathf.Sin(3*time):.1f;
                    }
                    understudy.gameObject.SetActive(c.copyIndex==3);
                    if(c.copyIndex==3)understudy.localPosition=sight[2].localPosition+Vector3.up*.49f+Vector3.right*Mathf.Sin(time);
                    return;
                }
                bool haze=c.Haze(ms);
                if(caseID==6)PlayReconstruction(c,p.seed,ms);
                if(caseID==5 && balance)fulcrum.localRotation=balance.localRotation;
                if(caseID==9)
                {
                    if(haze && puff!=c.silt){puff=c.silt;dust.Emit(74);}
                    transept.gameObject.SetActive(haze);
                    lectern.gameObject.SetActive(c.jets==7);
                    understudy.gameObject.SetActive(c.annex>0);
                }
                else if(understudy)
                {
                    understudy.gameObject.SetActive(caseID==10?c.decisions==2:caseID==2?c.Lost(p.seed)!=1:c.Complete);
                    understudy.localPosition=new Vector3(.79f*Mathf.Sin(.77f*time),1.42f+.271f*Mathf.Cos(time),-.69f);
                    understudy.localRotation=Quaternion.Euler(0,61*Mathf.Sin(.836f*time),0);
                }
                for(int i=0;i<3;i++)
                {
                    bool on=c.Read(i);
                    if(caseID==6 && c.clues==7)on=c.WreckMatches(p.seed,i);
                    if(caseID==3)on=i==0?c.ReplyPulse(ms) || c.Echoing(ms):i==1?c.shining:c.selection>0 || c.Echoing(ms);
                    if(caseID==9)on=haze && (c.jets&(1<<i))!=0;
                    if(caseID==10)on=c.decisions==1;
                    if(caseID==1 || caseID==3)
                        shutters[i].localRotation=Quaternion.RotateTowards(shutters[i].localRotation,caseID==1?Quaternion.Euler(on?111:0,0,0):Quaternion.Euler(0,on?108:0,0),Time.deltaTime*122);
                    if(caseID==4)
                    {
                        // Observe the host's clue bits. A late observer sees
                        // the same tool on its way back to the cable stop.
                        int bit=1<<i;
                        if(on && (probeRead&bit)==0)probeAt[i]=time;
                        if(on)probeRead|=bit;else probeRead&=~bit;
                        float phase=Mathf.Clamp01((time-probeAt[i])/2.8f);
                        float drop=Mathf.Sin(phase*Mathf.PI);
                        var head=c.Target(p.seed,i);
                        float tide=Mathf.Sin(time*1.36f+i*1.7f);
                        var hook=apparitions[i];
                        hook.localPosition=head+new Vector3(tide*(.033f+.036f*drop),-.786f*drop+.032f*tide,-.178f);
                        hook.localRotation=Quaternion.Euler(6*drop,11*tide,4*tide);
                        var stop=head+Vector3.up*.858f;
                        var eye=hook.localPosition+hook.localRotation*Vector3.up*.312f;
                        var line=probeLines[i];
                        for(int k=0;k<10;k++)
                        {
                            float a=k/9f;
                            line.SetPosition(k,Vector3.Lerp(stop,eye,a)+
                                new Vector3(.015f*tide,0,-.038f)*Mathf.Sin(a*Mathf.PI));
                        }
                        sight[i].localPosition=hook.localPosition+Vector3.back*.21f;
                    }
                    if(caseID==9)
                    {
                        float swivel=on?Mathf.Sin(time*3+i)*8:0;
                        apparitions[i].localRotation=Quaternion.Euler(-12+swivel,0,0);
                    }
                    if(caseID==5)apparitions[i].gameObject.SetActive(!on);
                    if(caseID==2 && i==0)apparitions[i].localRotation=Quaternion.Euler(0,0,c.Lost(p.seed)==0?-44:0);
                    if(caseID==7)
                    {
                        // Independently of hue, the absorbed sample sinks into
                        // the recess. The others tip out and face the observer.
                        float angle=!on?0:i==c.Address(p.seed)?-52:32;
                        shutters[i].localRotation=Quaternion.RotateTowards(shutters[i].localRotation,
                            Quaternion.Euler(0,angle,0),Time.deltaTime*106);
                        if(i==c.Address(p.seed))on=false;
                    }
                    var lamp=sconces[i];
                    lamp.color=on?new Color(.247f,.965f,1):new Color(1,.573f,.227f);
                    lamp.intensity=distance>22*22?0:on?2.121f:.531f;
                }
            }
        }
    }
}
