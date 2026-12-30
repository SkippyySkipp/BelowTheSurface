using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        HarpView reefView;
        float reefCheck,reefStore;
        int Gathered()
        {
            int mask=0;
            foreach(var b in berths.Values)if(b.litter is >=1 and <=3)mask|=1<<(b.litter-1);
            return mask;
        }
        // A carried piece is reserved, never part of the recovered mask. A stale
        // input from the old seat must not act on its next occupant's delivery.
        void ReturnReefPiece(Berth b,HarpReef reef)
        {
            if(b==null || b.litter==0)return;
            b.litter=0;
            if(reef is {revision:>0})reef.revision++;
            nextHarbor=0;
        }
        static bool CanClean(Diver d)=>Diving(d) && !d.Motor.HaulingRam && !d.Motor.Carried &&
            !d.Motor.Carrying && !d.Profile.AtHarbor && !d.Profile.OverLimit && !d.Motor.InGuardianAttack &&
            !d.Motor.Struggling && !d.Motor.Pulling && !d.Motor.Hooked && !d.Profile.UsingVacuum;
        int ReefFocus(HarpReef reef,Diver d,Berth b)
        {
            if(reef==null || reef.revision<=0 || b==null || !CanClean(d) ||
                (d.Body.position-reef.origin).sqrMagnitude>180)return -1;
            int taken=Gathered()|reef.landed;
            var eye=d.Motor.View;
            for(int n=0;n<=6;n++)
            {
                if(b.litter!=0 && n!=3 || n==3 && b.litter==0 || n<3 && (taken&(1<<n))!=0)continue;
                if(n==6 && (!reef.fractured || reef.Stage(0)!=3 || reef.Stage(1)!=3 ||
                    b.book.reefRead && b.book.reefSeed==Wreck.seed))continue;
                if(n is 4 or 5 && (reef.Stage(n-4) is 0 or 3 || (reef.tended&(1<<(n-4)))!=0))continue;
                var p=reef.Target(n,TideClock);
                if(d.Profile.CanReach(p) && Aimed(eye,p,2.72f,n==2?.941f:.917f) &&
                    !school.Obstructed(eye,p-eye.position))return n;
            }
            return -1;
        }
        string ReefPrompt(bool pressed)
        {
            var r=Wreck?.reef;
            int i=ReefFocus(r,local,OwnBerth);
            if(i<0)return null;
            if(pressed)
            {
                var input=new CoopInput{type="harp",slot=i,revision=r.revision};
                if(school.Replica)Send(input);
                else if(peers.TryGetValue(1,out var host))WorkReef(1,host,input);
                local.Interaction.PlayDiveAction(false);
                DiveAudio.Play(i<3?"ReelSteel":i==3?"Click":"Bubbles",.23f);
            }
            return $"[{local.Interaction.InteractKey}]   "+HarpReef.Work[i];
        }
        void WorkReef(int id,Peer peer,CoopInput input)
        {
            var v=Wreck;
            var r=v?.reef;
            var b=peer.Harbor.card;
            int i=input.slot;
            if(r==null || !peers.TryGetValue(id,out var current) || current!=peer ||
                r.revision!=input.revision || (uint)i>6 || !peer.Harbor.arrived ||
                Time.unscaledTime<peer.NextDiveAction || ReefFocus(r,peer.Diver,b)!=i)return;
            peer.NextDiveAction=Time.unscaledTime+.36f;
            string message;
            if(i<3)
            {
                b.litter=i+1;
                r.revision++;
                message="Recovered   /   Take it to the pot with the blue light.";
            }
            else if(i==3)
            {
                if(!r.Recover(b.litter-1))return;
                b.litter=0;
                message=r.landed==7?"All clear   /   Brush the flutes and prune the fan to help the reef recover.":
                    "Stowed   /   "+HarborLog.Bits(r.landed)+" of 3 pieces recovered.";
            }
            else if(i<=5)
            {
                if(!r.Tend(i-4))return;
                message=i==4?"Old growth trimmed. Watch the new branches.":"Silt cleared. The flutes will open sooner.";
            }
            else
            {
                b.book.reefRead=true;
                b.book.reefSeed=v.seed;
                peer.Diver.Profile.SaveHarbor();
                message="Field note   /   A drowned river once carved the arch at Harp Reef.";
            }
            SaveCut();
            Tell(id,message,null);
        }

        bool FaultClear(HarpReef r)
        {
            if(Boats.DivingBell.Intersects(r.origin,7))return false;
            foreach(var who in peers.Values)
            {
                var d=who.Diver;
                if((d.Body.position-r.origin).sqrMagnitude<36 || (d.Motor.View.position-r.origin).sqrMagnitude<36 ||
                    d.Profile.Boat && (d.Profile.Boat.transform.position-r.origin).sqrMagnitude<100)return false;
                var b=who.Harbor.card;
                if(b.reserve>0 && (b.container-r.origin).sqrMagnitude<36 || b.planted && (b.coast-r.origin).sqrMagnitude<2500)return false;
            }
            return true;
        }
        void UpdateReef(TideVault v)
        {
            bool host=!school.Replica;
            if(host && !(v.reef is {revision:>0}) && Time.time>=reefCheck)
            {
                reefCheck=Time.time+180;
                bool Reserved(Vector3 p)
                {
                    if(dive.rescue is { } site && Vector3.ProjectOnPlane(site.spot-p,Vector3.up).sqrMagnitude<14*14)return true;
                    foreach(var who in peers.Values)
                    {
                        var b=who.Harbor.card;
                        if(Vector3.ProjectOnPlane(who.Diver.Body.position-p,Vector3.up).sqrMagnitude<14*14 ||
                            b.planted && Vector3.ProjectOnPlane(b.coast-p,Vector3.up).sqrMagnitude<52*52)return true;
                    }
                    return false;
                }
                var site=HarpReef.Plot(v,Reserved);
                if(site!=null && FaultClear(site)){v.reef=site;SaveCut();}
            }
            // A loaded chart can replace the site without unloading the
            // surrounding Petrel. Retire its colliders before making a new span.
            if(reefView!=null && !reefView.Matches(v.seed,v.reef))
            {
                reefView.Release();
                reefView=null;
                if(host)foreach(var card in berths.Values)ReturnReefPiece(card,null);
            }
            if(v.reef is not {revision:>0} r)
            {
                if(host)school.VisitHarp(null);
                return;
            }
            bool near=!server && local!=null && (local.Body.position-r.origin).sqrMagnitude<4900;
            if(host)
            {
                bool sailing=false;
                foreach(var who in peers.Values)
                {
                    var d=who.Diver;
                    var b=who.Harbor.card;
                    float range=(d.Body.position-r.origin).sqrMagnitude;
                    near|=range<4900;
                    if(d.Health.IsDead || d.Profile.AtHarbor || range>625)
                    {
                        ReturnReefPiece(b,r);
                    }
                    if(!d.Profile.AtHarbor && !d.Health.IsDead && who.Harbor.arrived)sailing=true;
                }
                if(sailing && r.landed==7 && (r.age<160 || !r.fractured))
                {
                    bool change=r.Advance(Time.deltaTime,r.Warning && FaultClear(r));
                    if(change || Time.time>=reefStore){SaveCut();reefStore=Time.time+24;}
                }
            }
            if(host)school.VisitHarp(near?r:null);
            const float contact=16;
            float approach=Offing(r.origin);
            if((near || !server && approach<110*110) && (reefView!=null || StartScenery(r.origin,contact)))
            {
                reefView??=new HarpView(transform,r,v.seed);
                if(reefView.Prepare(server || approach<=contact*contact) && near)
                    reefView.Refresh(r,Gathered(),TideClock,server?null:local?.Motor.View);
                else reefView.Hide();
            }
            else if(reefView!=null)reefView.Hide();
        }
        string ReefReading(TideVault v,HarborLog h)
        {
            if(v?.reef is not {revision:>0} r || local.Vitals.OxygenNormalized<.35f)return null;
            var eye=local.Motor.View;
            if(r.Warning && (eye.position-r.origin).sqrMagnitude<484)return "Tremor   ·   Stay 6 m away from the sealed arch";
            if(OwnBerth.litter!=0)return "Salvage pot   ·   "+Bearing(eye,r.Target(3,TideClock));
            if(!h.trackReef)return null;
            int taken=Gathered()|r.landed;
            for(int i=0;i<3;i++)
                if((taken&(1<<i))==0)return (i==2?"Flask":"Snag")+"   ·   "+Bearing(eye,r.Target(i,TideClock));
            if(r.landed!=7)return "Harp Reef   ·   Waiting for the last delivery";
            for(int i=0;i<2;i++)
                if(r.Stage(i)<3 && (r.tended&(1<<i))==0)return "Tend coral   ·   "+Bearing(eye,r.Target(i+4,TideClock));
            for(int i=0;i<2;i++)
                if(r.Stage(i)<3)
                    return (i==0?"Fan   ·   Pennants":"Flutes   ·   Butterflies")+"   ·   "+
                        Mathf.CeilToInt(r.SecondsToMaturity(i))+" s to full growth   ·   "+Bearing(eye,r.Target(i+4,TideClock));
            if(h.reefRead && h.reefSeed==v.seed)
                return "Harp Reef   ·   Sunfins and skippers   ·   "+Bearing(eye,r.Target(5,TideClock));
            return "River arch   ·   "+Bearing(eye,r.Target(6,TideClock));
        }

        sealed class HarpView
        {
            readonly Transform root;
            readonly ExcavationBuild work;
            Transform plug,bottle;
            readonly Transform[] nets=new Transform[2],beds=new Transform[2],rocks=new Transform[8];
            readonly Vector3[] rests=new Vector3[8];
            Vector3 basket;
            int packed=-1;
            readonly int[] stages={-1,-1};
            ParticleSystem silt;
            Material sediment;
            bool open,warned;
            float fell=-100;
            readonly int chart;
            readonly Vector3 anchor,feet;
            internal bool Matches(int seed,HarpReef reef)=>reef is {revision:>0} && chart==seed &&
                anchor==reef.origin && feet==reef.footY;
            internal HarpView(Transform parent,HarpReef reef,int seed)
            {
                chart=seed;anchor=reef.origin;feet=reef.footY;
                root=NewPart("Harp Reef",parent,Vector3.zero);
                root.SetPositionAndRotation(reef.origin,Quaternion.identity);
                root.gameObject.SetActive(false);
                work=new ExcavationBuild(Build(reef));
            }
            internal bool Prepare(bool immediate)=>work.Prepare(immediate);
            System.Collections.Generic.IEnumerator<int> Build(HarpReef reef)
            {
                var block=new MaterialPropertyBlock();
                void Finish(Transform part,int surface)
                {
                    foreach(var face in part.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        face.GetPropertyBlock(block);
                        // The two colonies scale uniformly from their authored foot.
                        // Supply the original renderer scale once, before growth begins.
                        var finish=new Vector4(0,0,0,surface);
                        if(surface is 10 or 11)
                        {
                            finish.x=1f/Mathf.Max(.00001f,Mathf.Abs(face.transform.lossyScale.x));
                            finish.y=part.position.y;
                        }
                        block.SetVector("_Petrel",finish);
                        face.SetPropertyBlock(block);
                    }
                }
                Finish(Haven("MarineHarpSpan",root,Vector3.zero,1,true),12);
                plug=Haven("MarineHarpSeal",root,Vector3.zero,1,true);
                Finish(plug,12);
                work.CookSolids(root);
                yield return 0;
                open=reef.fractured;
                plug.gameObject.SetActive(!open);
                for(int k=0;k<rocks.Length;k++)
                {
                    var q=new Vector3((k%2==0?1:-1)*(1.86f+.39f*Mathf.Sin(k)),0,(k<4?-1:1)*(1.31f+.21f*k));
                    q.y=Seafloor.Height(reef.origin+q)-reef.origin.y+.06f;
                    rests[k]=q;
                    rocks[k]=FoundryPart("HarpStone",root,q);
                    rocks[k].localRotation*=Quaternion.Euler(0,147*k,16*Mathf.Sin(k));
                    if(k%2==1)yield return 0;
                }
                for(int i=0;i<2;i++)
                {
                    var foot=reef.Target(4+i,0)-reef.origin-Vector3.up*.45f;
                    FoundryPart("HarpShelf",root,foot);
                    beds[i]=FoundryPart(i==0?"HarpFan":"HarpFlutes",root,foot+Vector3.up*.087f);
                    Finish(beds[i],10+i);
                    nets[i]=FoundryPart("HarpSnag",root,foot+Vector3.up*.14f);
                    yield return 0;
                }
                basket=reef.Target(3,0)-reef.origin-Vector3.up*.7f;
                Finish(FoundryPart("HarpBasket",root,basket),13);
                SeabedApron.Harp(root,reef);
                yield return 0;
                bottle=FoundryPart("HarpFlask",root,HarpReef.Float(0));
                silt=NewPart("Silt",root,Vector3.up*.53f).gameObject.AddComponent<ParticleSystem>();
                silt.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=silt.main;
                main.loop=false;main.playOnAwake=false;main.maxParticles=70;
                main.startSize=new ParticleSystem.MinMaxCurve(.044f,.19f);
                main.startSpeed=new ParticleSystem.MinMaxCurve(.11f,.71f);
                main.startLifetime=new ParticleSystem.MinMaxCurve(1.2f,3.7f);
                main.startColor=new Color(.49f,.4f,.28f,.34f);
                var shape=silt.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=1.2f;
                var emit=silt.emission;emit.enabled=false;
                sediment=new Material(Resources.Load<Shader>("Haven/VaultFoam"));
                sediment.SetFloat("_Silt",1);
                silt.GetComponent<ParticleSystemRenderer>().sharedMaterial=sediment;
            }
            // Reuse each loose prop. Rebuild the load from the three saved bits
            // so a late arrival sees exactly the same hamper, in any delivery order.
            void PackHarp(HarpReef r)
            {
                if(packed==r.landed)return;
                packed=r.landed;
                int layer=0;
                for(int n=0;n<2;n++)
                {
                    bool stowed=(packed&(1<<n))!=0;
                    var net=nets[n];
                    net.localPosition=stowed?basket+Vector3.up*(.075f+.266f*layer):
                        r.Target(n+4,0)-r.origin-Vector3.up*.31f;
                    net.localRotation=Quaternion.Euler(0,stowed?(n==0?161:237):180,0);
                    net.localScale=stowed?new Vector3(.425f+.043f*layer,.66f,.537f):Vector3.one;
                    if(stowed)layer++;
                }
                if((packed&4)==0)return;
                bottle.localPosition=basket+new Vector3(.077f,.28f+.264f*layer,-.065f);
                bottle.localRotation=Quaternion.Euler(-16,156,-22);
            }
            internal void Refresh(HarpReef r,int gathered,float t,Transform eye)
            {
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                bool close=eye && (r.origin-eye.position).sqrMagnitude<900;
                if(r.Warning && !warned && close){DiveAudio.Play("KeelKnock",.62f,r.origin);warned=true;}
                if(open!=r.fractured)
                {
                    open=r.fractured;
                    plug.gameObject.SetActive(!open);
                    fell=close && open?t:-100;
                    if(!open){warned=false;silt.Clear();}
                    else if(close)
                    {
                        DiveAudio.Play("SurfThunder",.76f,r.origin);
                        silt.Emit(70);
                    }
                }
                float age=t-fell;
                for(int k=0;k<rocks.Length;k++)
                {
                    var rock=rocks[k];
                    if(rock.gameObject.activeSelf!=open)rock.gameObject.SetActive(open);
                    if(!open)continue;
                    float u=Mathf.Clamp01((age-.054f*k)/.94f);
                    var from=new Vector3(.59f*Mathf.Sin(k),2.22f+.19f*k,0);
                    rock.localPosition=Vector3.Lerp(from,rests[k],u*u)+Vector3.up*(.33f*Mathf.Sin(Mathf.PI*u));
                }
                for(int i=0;i<2;i++)
                {
                    int stage=r.Stage(i);
                    float size=stage switch{0=>.19f,1=>.34f,2=>.69f,_=>.99f};
                    var bed=beds[i];
                    if(stages[i]<0)bed.localScale=Vector3.one*size;
                    stages[i]=stage;
                    if(bed.localScale.y!=size)bed.localScale=Vector3.one*Mathf.MoveTowards(bed.localScale.y,size,Time.deltaTime*.096f);
                    int bit=1<<i;
                    bool net=(r.landed&bit)!=0 || (gathered&bit)==0;
                    if(nets[i].gameObject.activeSelf!=net)nets[i].gameObject.SetActive(net);
                }
                PackHarp(r);
                bool stowed=(r.landed&4)!=0;
                bool show=stowed || (gathered&4)==0;
                if(bottle.gameObject.activeSelf!=show)bottle.gameObject.SetActive(show);
                if(show && !stowed)
                {
                    bottle.localPosition=HarpReef.Float(t);
                    bottle.localRotation=Quaternion.Euler(16*Mathf.Cos(t),59*t,64+16*Mathf.Sin(t));
                }
            }
            internal void Hide(){if(root.gameObject.activeSelf)root.gameObject.SetActive(false);}
            internal void Release(){work.Cancel();root.gameObject.SetActive(false);Object.Destroy(root.gameObject);Object.Destroy(sediment);}
        }
    }
}
