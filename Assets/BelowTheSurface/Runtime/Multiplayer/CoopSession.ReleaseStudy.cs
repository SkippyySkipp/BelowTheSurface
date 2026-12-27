using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        Transform shelterArch,shadeGarden,practiceFish,practiceBoat,poolKelp,towTarget;
        readonly Transform[] practiceWake=new Transform[4];
        DecoyCourse guidedTow;
        long towStart;
        int towLane,towCue;
        bool towAction;
        float towPhase;
        Vector3 towAnimal;
        Quaternion towFacing;
        int studySlot;
        void Rehearse(int slot)
        {
            var lab=OwnBerth?.book?.Lab;
            if(!ledgerOpen || Race || slot<0 || lab?.sanctuary==null || slot>=lab.sanctuary.Count ||
                !AtHomePier(OwnBerth,local.Body.position) || !InsideHome(OwnBerth,local.Body.position))return;
            OpenStudy(15,"Release pool","Back to predators",new Color(.015f,.115f,.127f),40);
            studySlot=slot;
            observedId=lab.sanctuary[slot].fish.specimenId;
            var floor=FoundryPart("NacreBank",researchRoom,new Vector3(0,-2.6f,0));
            floor.localScale=new Vector3(2.27f,1,2.21f);TintStudy(floor,36);
            for(int i=0;i<17;i++)
            {
                var frond=FoundryPart("CormorantKelp",researchRoom,new Vector3(-8+i,-2.31f,2.09f+.81f*Mathf.Sin(i*3.03f)));
                frond.localScale=Vector3.one*(1.1f+.49f*Mathf.Sin(i*4.9f));
                frond.Rotate(0,79*i,0);
                TintStudy(frond,37);
            }
            shelterArch=FoundryPart("NacreTunnel",researchRoom,new Vector3(-3.94f,-2.476f,2.39f));
            shelterArch.localScale=new Vector3(2.18f,2.26f,1.16f);
            TintStudy(shelterArch,31);
            shadeGarden=NewPart("Grass",researchRoom,Vector3.zero);
            Garden(shadeGarden,new Vector3(0,.14f,.14f),new Vector3(15,5.47f,5.21f),1,false);
            poolKelp=NewPart("Movable kelp bed",researchRoom,Vector3.zero);
            for(int i=0;i<5;i++)
            {
                var p=new Vector3(.389f*(i-2),0,.43f*Mathf.Sin(i*2.17f));
                var frond=FoundryPart(i==1?"NacreFan":"CormorantKelp",poolKelp,p);
                frond.localScale=Vector3.one*(i==1?1.332f:1.79f+.46f*Mathf.Sin(i*1.28f));
                frond.Rotate(0,i*67,0);
                TintStudy(frond,i==1?33:37);
            }
            towTarget=FoundryPart("ChorusRipple",researchRoom,Vector3.zero);
            towTarget.localScale=Vector3.one*.756f;
            for(int i=0;i<practiceWake.Length;i++)
            {
                var ring=practiceWake[i]=FoundryPart("ChorusRipple",researchRoom,Vector3.zero);
                TintStudy(ring,40);
            }
            guidedTow=null;
            practiceFish=PelagicBody.Create(12,researchRoom).transform;
            practiceFish.localScale=Vector3.one*FishSchool.ModelScale(.821f);
            practiceBoat=Haven("Clipper",researchRoom,Vector3.zero,.51f);
            researchLens.transform.localPosition=new Vector3(.14f,1.46f,-10.83f);
            researchLens.transform.LookAt(researchRoom.position);
            resident=new LiveAnimal();
            WatchTraining();
        }
        void WatchTraining()
        {
            var stock=OwnBerth?.book?.Lab.sanctuary;
            if(!ledgerOpen || Race || stock==null || studySlot<0 || studySlot>=stock.Count ||
                stock[studySlot].fish.specimenId!=observedId || !InsideHome(OwnBerth,local.Body.position))
            {CloseStudy();return;}
            var e=stock[studySlot];
            var r=OwnBerth.book.Lab.Rehearsal.Find(e)??startDrill;
            float t=r.Pending?Mathf.Clamp((FulmarLine.Clock-r.began)*.001f,0,4.92f):0;
            var k=Keyboard.current;
            void Change(int op,int n=0)=>Order(92+op,n,studySlot,r.revision,e.fish.specimenId);
            bool manual=r.Pending && r.guiding;
            bool arrange=!r.Pending || manual;
            shelterArch.localPosition=r.Refuge+new Vector3(0,-1.156f,.64f);
            shelterArch.gameObject.SetActive(arrange || r.cover>0);
            poolKelp.gameObject.SetActive(arrange);
            poolKelp.localPosition=new Vector3((r.Kelp-1)*3.94f,-2.39f,1.1f);
            shadeGarden.gameObject.SetActive(r.cover==2);
            researchLens.backgroundColor=r.cover==2?new Color(.011f,.034f,.096f):new Color(.019f,.143f,.164f);
            bool ship=r.decoy==2;
            practiceBoat.gameObject.SetActive(ship);practiceFish.gameObject.SetActive(!ship);
            var decoy=ship?practiceBoat:practiceFish;
            towTarget.gameObject.SetActive(manual);
            foreach(var ring in practiceWake)ring.gameObject.SetActive(manual);
            researchLens.transform.localPosition=manual && ship?new Vector3(0,6.85f,-10.35f):new Vector3(.14f,1.46f,-10.83f);
            researchLens.transform.LookAt(researchRoom.position);
            if(manual)
            {
                GuideTow(r,e.aquarium,decoy,Application.isFocused?k:null);
                return;
            }
            guidedTow=null;
            if(k!=null && Application.isFocused)
            {
                if(k.xKey.wasPressedThisFrame && r.Pending)Change(5);
                else if(k.eKey.wasPressedThisFrame && (!r.Pending || t>=4.9f))Change(r.Pending?3:2);
                else if(!r.Pending)
                {
                    if(k.aKey.wasPressedThisFrame)Change(0,(r.cover+2)%3);
                    else if(k.dKey.wasPressedThisFrame)Change(0,(r.cover+1)%3);
                    else if(k.qKey.wasPressedThisFrame)Change(1,(r.decoy+1)%3);
                    else if(k.digit1Key.wasPressedThisFrame)Change(0,10+r.layout/3*3+(r.Arch+1)%3);
                    else if(k.digit2Key.wasPressedThisFrame)Change(0,10+(r.layout+3)%9);
                    else if(k.spaceKey.wasPressedThisFrame)Change(2,1);
                    else if(k.fKey.wasPressedThisFrame && r.CanChoose(r.cover))Change(4,r.cover);
                }
            }
            decoy.localPosition=r.Decoy(t);
            var tangent=r.Decoy(t+.08f)-decoy.localPosition;
            decoy.localRotation=ship?Quaternion.Euler(0,90,0):Quaternion.LookRotation(tangent);
            var at=r.Aim(e.aquarium,t);
            var dir=r.Aim(e.aquarium,t+.061f)-at;
            resident.Pose(e.aquarium,researchRoom,researchRoom.TransformPoint(at),Quaternion.LookRotation(dir),.77f,false);
            var status=r.Pending?t<4.9f?"Watching":Rehearsal.Behavior[r.Result(e.aquarium)]:PoolNotes(r,e.aquarium);
            ledger.Q<Label>("inhabitant").text=Rehearsal.Habitats[r.cover]+"   /   "+Rehearsal.Lures[r.decoy]+"   /   "+status;
            benchHelp.text=r.Pending?t<4.9f?"X   Stop the test":"E   Record   ·   X   Discard":
                "A/D  Site   ·   Q  Decoy   ·   1  Arch   ·   2  Kelp   ·   Space  Guide   ·   E  Auto"+
                (r.CanChoose(r.cover)?"   ·   F  Choose":"");
        }
        static string PoolNotes(Rehearsal r,int kind)
        {
            if(r.site==r.cover+1)return "Release site chosen";
            string next=(r.feeding&r.avoids&r.SiteBit)!=0?"Both tests clear":
                (r.feeding&r.SiteBit)!=0?"Try the tender":(r.avoids&r.SiteBit)!=0?"Try bait":"Hunt + avoid tender";
            string record=(r.flawless&r.CourseBit)!=0?"Perfect":(r.logged&r.CourseBit)!=0?"Clear":
                r.lastCourse==r.CourseBit?r.lastHits+"/8":r.lastCourse==0 && r.attempts>0?Rehearsal.Behavior[r.response]:"";
            string layout=Mathf.Abs(r.Arch-r.Kelp)==(kind==3?0:kind)?"Good cover":kind switch
                {1=>"Try adjacent",2=>"Try opposite",_=>"Try together"};
            return (record.Length>0?record+"   ·   ":"")+layout+"   ·   "+next;
        }
        void GuideTow(Rehearsal r,int kind,Transform decoy,Keyboard k)
        {
            // The active pool clock stops when the game loses focus. Reopening the desk
            // can start this pass again. Neither closing nor stopping records a result.
            if(guidedTow==null || towStart!=r.began)
            {
                guidedTow=new DecoyCourse(r,kind);
                towStart=r.began;towPhase=0;towLane=1;towCue=-1;towAction=false;
                towAnimal=new Vector3(2.97f,-.177f,.443f);
                towFacing=Quaternion.LookRotation(Vector3.left);
                decoy.localPosition=guidedTow.Target(0,towLane);
            }
            var course=guidedTow;
            bool boat=course.Boat;
            bool done=course.Steps==DecoyCourse.Count;
            if(k!=null)
            {
                if(k.xKey.wasPressedThisFrame){Order(97,0,studySlot,r.revision,observedId);return;}
                if(done && k.eKey.wasPressedThisFrame)
                {Order(95,course.Tape,studySlot,r.revision,observedId);return;}
                if(!done)
                {
                    if(k.digit1Key.wasPressedThisFrame)towLane=0;
                    if(k.digit2Key.wasPressedThisFrame)towLane=1;
                    if(k.digit3Key.wasPressedThisFrame)towLane=2;
                    if(k.fKey.wasPressedThisFrame)towAction=!towAction;
                }
            }
            float dt=k==null?0:Mathf.Min(.12f,Time.unscaledDeltaTime);
            if(!done)
            {
                towPhase=Mathf.Min(DecoyCourse.Count,towPhase+dt*1000f/DecoyCourse.Beat);
                if(towPhase>=course.Steps+1)
                {
                    int control=towLane+(towAction?3:0);
                    bool hit=control==course.cues[course.Steps];
                    course.Take(control);
                    DiveAudio.Play(hit?"EchoBlip":"HullStress",.16f);
                    towAction=false;
                    done=course.Steps==DecoyCourse.Count;
                }
            }

            int stage=Mathf.Min(DecoyCourse.Count-1,course.Steps);
            int cue=course.cues[stage];
            int selection=towLane+(towAction?3:0);
            var target=course.Target(stage+1,cue);
            towTarget.gameObject.SetActive(!done);
            towTarget.localPosition=target;
            towTarget.localRotation=Quaternion.Euler(boat?0:90,0,0);
            int tint=selection==cue?40:33;
            if(towCue!=tint){TintStudy(towTarget,tint);towCue=tint;}
            float step=towPhase-stage;
            towTarget.localScale=Vector3.one*Mathf.Lerp(boat?1.59f:1.06f,boat?.89f:.53f,step);
            var point=course.Target(towPhase,selection);
            if(towAction && !boat)point.y+=.249f*Mathf.Sin(step*Mathf.PI);
            var previous=decoy.localPosition;
            decoy.localPosition=Vector3.Lerp(previous,point,1-Mathf.Exp(-dt*13));
            var velocity=decoy.localPosition-previous;
            if(velocity.sqrMagnitude>.000001f)
            {
                var turn=boat?Quaternion.Euler(0,velocity.x<0?90:-90,0):Quaternion.LookRotation(velocity);
                decoy.localRotation=Quaternion.Slerp(decoy.localRotation,turn,1-Mathf.Exp(-dt*11));
            }
            float direction=towPhase<=4?1:-1;
            for(int j=0;j<practiceWake.Length;j++)
            {
                var pulse=practiceWake[j];
                pulse.gameObject.SetActive(!done && (boat?!towAction:towAction));
                float f=Mathf.Repeat(towPhase*2.4f+j*.25f,1);
                pulse.localPosition=decoy.localPosition+new Vector3(direction*f*(boat?2.318f:.74f),0,0);
                pulse.localScale=Vector3.one*(boat?.523f:.164f)*(1-f);
                pulse.localRotation=Quaternion.Euler(boat?0:90,0,0);
            }
            float trust=(course.Hits+1f)/(course.Steps+1);
            var follow=decoy.localPosition+new Vector3(direction*(boat?1.684f:.711f),boat?-1.52f:-.214f,.41f);
            var aim=done?course.Result==1?r.Refuge:follow:Vector3.Lerp(r.Refuge,follow,boat?1-.86f*trust:trust);
            var turnTo=aim-towAnimal;
            if(turnTo.sqrMagnitude>.01f)towFacing=Quaternion.Slerp(towFacing,Quaternion.LookRotation(turnTo),1-Mathf.Exp(-dt*5.7f));
            towAnimal=Vector3.MoveTowards(towAnimal,aim,dt*(boat?2.84f:4.76f));
            resident.Pose(kind,researchRoom,researchRoom.TransformPoint(towAnimal),researchRoom.rotation*towFacing,.77f,false);

            var title=ledger.Q<Label>("inhabitant");
            string progress=course.Hits+" / "+course.Need;
            if(done)
            {
                string note=course.Success?boat?"Avoided the tender":"Independent hunt":
                    !course.Ideal?"Rearrange cover":"Missed the approach";
                title.text=Rehearsal.Behavior[course.Result]+"   ·   "+course.Hits+"/8   ·   "+note;
                benchHelp.text="E   Record observation   ·   X   Discard";
                return;
            }
            string lane=boat?(cue%3==0?"Near":cue%3==1?"Middle":"Far"):(cue%3==0?"Deep":cue%3==1?"Middle":"High");
            string move=cue>=3?(boat?" + F coast":" + F flick"):"";
            string selected=(towLane+1)+(towAction?" + F":"");
            title.text=$"Pass {stage+1}/8   ·   {cue%3+1} {lane}{move}   ·   {(1-step)*DecoyCourse.Beat*.001f:0.0} s   ·   Hits {progress}";
            benchHelp.text="1 – 3  Lane   ·   F  Toggle "+(boat?"motor cut":"flick")+"   ·   Set "+selected+
                (selection==cue?"   ·   On course":"   ·   Adjust")+"   ·   X  Stop";
        }
        static readonly Rehearsal startDrill=new();
    }
}
