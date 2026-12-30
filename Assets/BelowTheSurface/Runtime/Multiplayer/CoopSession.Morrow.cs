using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using Unity.Jobs;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        float morrowAttempt,blindFor;
        bool noticedSuit;
        MorrowView morrowView;
        readonly ApproachLoad morrowKit=new("MorrowCut","MorrowLung","MorrowRib","MorrowSuit",
            "MorrowHood","MorrowHose","MorrowSocket","MorrowEye","MorrowCamera","HarpStone","RedstartPin");
        bool InCut=>Wreck?.morrow is {revision:>0} cutaway && local?.Motor &&
            !local.Profile.AtHarbor && cutaway.Within(local.Motor.View.position,4);
        bool Interrupted=>stage!=null || signalLoad!=null || dialogue.Speaking || Time.unscaledTime<captionUntil ||
            panel || ledgerOpen || local==null || !local.Motor || local.Motor.MenuOpen || local.Inventory.IsOpen;
        void ClearMorrow()
        {
            morrowView?.Release();
            morrowView=null;
            blindFor=morrowAttempt=0;
            noticedSuit=false;
        }
        void ShiftSuit(MorrowCut c,float dt)
        {
            if(c.seat is <0 or >=2 || !school || school.Replica)return;
            bool present=false,watching=false;
            Vector3 from=c.Suit(c.seat),to=c.Suit(c.seat+1);
            foreach(var pair in peers)
            {
                var who=pair.Value;
                var d=who.Diver;
                if(!d.Motor || !d.Motor.View){watching=true;continue;}
                var eye=d.Motor.View;
                bool stale=local!=d && Time.unscaledTime-who.LastMoveAt>.45f;
                if((eye.position-c.center).sqrMagnitude<26*26 && Diving(d) && !d.Profile.AtHarbor)
                {
                    present=true;
                    if(!stale && Aimed(eye,from+Vector3.up*.73f,10,.74f))noticedSuit=true;
                }
                watching|=MorrowCut.Watches(eye.position,eye.forward,from,stale) ||
                    MorrowCut.Watches(eye.position,eye.forward,to,stale);
            }
            if(watching || !present || !noticedSuit || !server && Interrupted || OceanRenderer.Gale ||
                OceanRenderer.BloodMoon || tide.serial!=0 || !string.IsNullOrEmpty(migration.id))
            {
                blindFor=0;
                return;
            }
            blindFor+=Mathf.Min(.16f,dt);
            if(blindFor<1.25f)return;
            c.seat++;c.revision++;
            blindFor=0;noticedSuit=false;
            SaveCut();
        }
        void UpdateMorrow(TideVault v)
        {
            if(!school.Replica && !(v.morrow is {revision:>0}) && Time.time>=morrowAttempt)
            {
                morrowAttempt=Time.time+160;
                bool Reserved(Vector3 p)
                {
                    foreach(var who in peers.Values)
                    {
                        var b=who.Harbor.card;
                        if(Vector3.ProjectOnPlane(p-who.Diver.Body.position,Vector3.up).sqrMagnitude<15*15 ||
                            b.planted && Vector3.ProjectOnPlane(b.coast-p,Vector3.up).sqrMagnitude<58*58)return true;
                    }
                    return false;
                }
                var result=MorrowCut.Locate(v,Reserved);
                if(result!=null)
                {
                    v.morrow=result;
                    SaveCut();
                }
            }
            var c=v.morrow;
            if(c==null || c.revision<=0 || (uint)c.seat>2)return;
            float range=Offing(c.center);
            bool near=range<65*65;
            if(near && !school.Replica)ShiftSuit(c,Time.deltaTime);
            // Read the Blender pieces along the approach. Prepare under a
            // sleeping root so scenery, collisions and clues appear together.
            // A loaded save or remote diver inside the mouth must never wait.
            if(range>152*152 || server && !near){morrowView?.Sleep();return;}
            if(!server)morrowKit.Read();
            if(morrowView==null && !StartScenery(c.center,19))return;
            morrowView??=new MorrowView(c,transform);
            if(!morrowView.Prepare(server || range<=19*19))return;
            if(!near){morrowView.Sleep();return;}
            var eye=server?null:local?.Motor.View;
            bool hear=!server && !Interrupted && Diving(local) && local.Vitals.OxygenNormalized>.29f &&
                !local.Profile.PredatorNearby && !OceanRenderer.BloodMoon && !OceanRenderer.Gale && !local.Motor.Struggling;
            morrowView.lamp=!server && local!=null && ReefLamp(local) && local.Vitals.OxygenNormalized>.32f;
            morrowView.Refresh(c,eye,TideClock,hear,OwnBerth?.book?.morrowRecords??0);
        }

        static readonly Vector3 EyeCluster=MorrowCut.Cluster;
        static readonly string[] MorrowTips={"Read the cuff","Study the eye cluster","Recover damaged camera"};
        static Vector3 Secret(MorrowCut c,int i)=>i switch
        {
            0=>c.Suit(c.seat)+Vector3.up*.74f,
            1=>c.center+EyeCluster,
            _=>c.center+MorrowCut.Witness
        };
        int MorrowFocus(Diver d,MorrowCut c,HarborLog h)
        {
            if(c==null || c.revision<=0 || (uint)c.seat>2 || h==null || !CanClean(d) || !c.Within(d.Body.position,3))return -1;
            var eye=d.Motor.View;
            for(int i=0;i<3;i++)
            {
                if((h.morrowRecords&(1<<i))!=0)continue;
                var p=Secret(c,i);
                if(d.Profile.CanReach(p) && Aimed(eye,p,i==0?2.64f:2.17f,.92f) &&
                    !school.Obstructed(eye,p-eye.position))return i;
            }
            return -1;
        }
        static bool ReefLamp(Diver d)=>d.Profile.Optic>0 && d.Profile.OpticOn;
        int EyeFocus(Diver d,MorrowCut c,HarborLog h)
        {
            if(c==null || c.revision<=0 || h==null || !MorrowCut.KnowsEyes(h.morrowRecords) ||
                !CanClean(d) || d.Vitals.OxygenNormalized<=.32f || d.Profile.PredatorNearby ||
                !c.Within(d.Body.position,3))return -1;
            var eye=d.Motor.View;
            int pupil=c.SightEye(eye.position,eye.forward);
            if(pupil<0)return -1;
            var point=c.EyePoint(pupil);
            return d.Profile.CanReach(point) && !school.Obstructed(eye,point-eye.position)?pupil:-1;
        }
        string MorrowPrompt(bool pressed)
        {
            var c=Wreck?.morrow;
            var h=OwnBerth?.book;
            int i=MorrowFocus(local,c,h),pupil=-1;
            if(i<0)
            {
                pupil=EyeFocus(local,c,h);
                if(pupil<0)return null;
                if(pupil==3)return c.EyeStory;
                if(!ReefLamp(local))return "The eyes remember the camera. Shine a headlamp here.";
                i=1;
            }
            if(i==2 && MorrowCut.Breath(TideClock)>.31f)return "Ribs closing   ·   Pull back or wait for release";
            string label=pupil<0?MorrowTips[i]:c.EyeHint(pupil);
            if(pressed)
            {
                var input=new CoopInput{type="morrow",revision=c.revision,slot=i,specimen=pupil+1};
                if(school.Replica)Send(input);
                else if(peers.TryGetValue(1,out var host))StudyMorrow(1,host,input);
                local.Interaction.PlayDiveAction(false);
            }
            return $"[{local.Interaction.InteractKey}]   "+label;
        }
        void StudyMorrow(int id,Peer peer,CoopInput input)
        {
            var c=Wreck?.morrow;
            var h=peer.Diver.Profile.Harbor;
            int i=input.slot;
            if(c==null || input.revision!=c.revision || (uint)i>2 || !peer.Harbor.arrived ||
                Time.unscaledTime<peer.NextDiveAction)return;
            if(input.specimen!=0)
            {
                // Never convert a duplicate observation into a switch press.
                // Stale input and aiming at someone else's socket are harmless.
                if(i!=1 || input.specimen is <1 or >3 || EyeFocus(peer.Diver,c,h)!=input.specimen-1 ||
                    !c.TouchEye(input.specimen-1,input.revision,h.morrowRecords,ReefLamp(peer.Diver)))return;
                peer.NextDiveAction=Time.unscaledTime+.51f;
                SaveCut();
                Tell(id,c.EyeNote,null);
                return;
            }
            if(MorrowFocus(peer.Diver,c,h)!=i)return;
            if(i==2 && MorrowCut.Breath(Time.time)>.31f){Tell(id,"Wait for the ribs to open.",null);return;}
            peer.NextDiveAction=Time.unscaledTime+.51f;
            h.morrowRecords|=1<<i;
            peer.Diver.Profile.SaveHarbor();
            nextHarbor=0;
            Tell(id,i==0?"Salt has sealed the gloves shut. The hose leads nowhere.":
                i==1?"Three pupils, one heartbeat. The far rib hides a lens.":
                "Frame 17 recovered   ·   J  /  Clues. Try a headlamp at the eyes.",null);
        }
        string MorrowReading(TideVault v,HarborLog h)
        {
            if(v?.morrow is not {revision:>0} hole || local.Vitals.OxygenNormalized<.06f)return null;
            var eye=local.Motor.View;
            var p=eye.position-hole.center;
            if(Mathf.Abs(p.x)<2.35f && Mathf.Abs(p.z)<5.7f && p.y<3.4f)
            {
                var outAt=hole.center+new Vector3(0,1.51f,p.z<0?-6.67f:6.67f);
                string motion=local.Vitals.OxygenNormalized<.32f?"Low air":MorrowCut.Phase(TideClock) switch
                {
                    <2.4f=>"Still",<4.7f=>"Contraction soon",<8.5f=>"Contracting",_=>"Releasing"
                };
                return motion+"   ·   Open end   ·   "+Bearing(eye,outAt);
            }
            if(!h.trackMorrow || local.Vitals.OxygenNormalized<.35f)return null;
            return "Morrow Cut   ·   "+Bearing(eye,hole.center+new Vector3(0,1.54f,-6.33f));
        }

        // Source meshes are shared by repeated galleries. Schedule each
        // solid once per site and join before either activation or teardown.
        sealed class ExcavationBuild
        {
            System.Collections.Generic.IEnumerator<int> building;
            internal ExcavationBuild(System.Collections.Generic.IEnumerator<int> steps)=>building=steps;
            internal void CookSolids(Transform root)
            {
                var seen=new System.Collections.Generic.HashSet<Mesh>();
                foreach(var shape in root.GetComponentsInChildren<MeshCollider>(true))
                    if(!shape.convex && shape.sharedMesh && shape.sharedMesh.isReadable && seen.Add(shape.sharedMesh))
                        cooking=new Cook{id=shape.sharedMesh.GetEntityId(),options=shape.cookingOptions}.Schedule(cooking);
                JobHandle.ScheduleBatchedJobs();
            }
            internal void Cancel()
            {
                cooking.Complete();
                building?.Dispose();
                building=null;
            }
            struct Cook : IJob
            {
                internal EntityId id;
                internal MeshColliderCookingOptions options;
                public void Execute()=>Physics.BakeMesh(id,false,options);
            }
            JobHandle cooking;
            internal bool Prepare(bool immediate)
            {
                if(building==null)return true;
                double deadline=Time.realtimeSinceStartupAsDouble+.0015;
                while(building.MoveNext())
                    if(!immediate && Time.realtimeSinceStartupAsDouble>=deadline)return false;
                if(!immediate && !cooking.IsCompleted)return false;
                cooking.Complete();
                building.Dispose();
                building=null;
                return true;
            }
        }

        sealed class MorrowView
        {
            readonly Transform root;
            Transform suit,umbilical,lung,device;
            Mesh bank;
            readonly ExcavationBuild work;
            readonly Transform[] ribs=new Transform[7],eyes=new Transform[4],lids=new Transform[4],buds=new Transform[3];
            Light eyeshine;
            internal bool lamp;
            int previous=-1;
            float drawUp=-1;
            bool? recovered;
            internal MorrowView(MorrowCut c,Transform parent)
            {
                root=NewPart("Morrow Cut",parent,Vector3.zero);
                root.SetPositionAndRotation(c.center,Quaternion.identity);
                root.gameObject.SetActive(false);
                work=new ExcavationBuild(Build(c));
            }
            internal bool Prepare(bool immediate)=>work.Prepare(immediate);
            System.Collections.Generic.IEnumerator<int> Build(MorrowCut c)
            {
                foreach(var step in Seafloor.BuildBank(root,false,mesh=>bank=mesh))yield return step;
                yield return 0;
                var props=new MaterialPropertyBlock();
                Transform Load(string part,Transform mount,Vector3 p,int mode,bool walls=false)
                {
                    var t=Haven("MarineMorrow"+part,mount,p,1,walls);
                    foreach(var f in t.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        f.GetPropertyBlock(props);
                        props.SetVector("_Petrel",new Vector4(c.center.x,c.center.y,c.center.z,mode));
                        f.SetPropertyBlock(props);
                    }
                    return t;
                }
                Load("Cut",root,Vector3.zero,12,true);
                work.CookSolids(root);
                yield return 0;
                suit=NewPart("Oilskin",root,Vector3.zero);
                Load("Suit",suit,Vector3.zero,14);
                yield return 0;
                var helmet=Load("Hood",suit,new Vector3(.038f,.76f,-.17f),14);
                helmet.localRotation=Quaternion.Euler(-17,164,14);
                umbilical=Load("Hose",suit,new Vector3(.26f,.92f,-.13f),14);
                yield return 0;
                lung=Load("Lung",root,Vector3.zero,15);
                yield return 0;
                for(int i=0;i<7;i++)
                {
                    ribs[i]=Load("Rib",root,Vector3.forward*((i-3)*1.207f),15);
                    yield return 0;
                }
                for(int i=0;i<4;i++)
                {
                    yield return 0;
                    var watch=NewPart("Operculum",root,MorrowCut.Pupil(i));
                    watch.localRotation=Quaternion.Euler(0,-71,0);
                    watch.localScale=Vector3.one*(i==1?.94f:i==3?.86f:.72f);
                    lids[i]=Load("Socket",watch,Vector3.zero,15);
                    eyes[i]=Load("Eye",watch,Vector3.back*.056f,14);
                    if(i==3){watch.gameObject.SetActive(false);continue;}
                    var bud=buds[i]=FoundryPart("RedstartPin",watch,new Vector3(0,.192f,-.046f));
                    bud.localRotation=Quaternion.Euler(-64,0,0);
                    bud.localScale=Vector3.one*.49f;
                    bud.gameObject.SetActive(false);
                }
                eyeshine=NewPart("Amber reflection",root,EyeCluster+Vector3.right*.53f).gameObject.AddComponent<Light>();
                eyeshine.range=1.08f;eyeshine.color=new Color(1,.628f,.235f);
                eyeshine.intensity=0;eyeshine.enabled=false;
                device=Load("Camera",root,MorrowCut.Witness,14);
                device.localRotation=Quaternion.Euler(-9,231,19);
                var mount=FoundryPart("HarpStone",root,MorrowCut.Witness+new Vector3(.33f,-.28f,.04f));
                mount.localScale=new Vector3(.96f,.61f,.63f);
            }
            internal void Refresh(MorrowCut c,Transform view,float t,bool audible,int records)
            {
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                suit.position=c.Suit(c.seat);
                suit.localRotation=Quaternion.Euler(0,c.seat==0?-16:c.seat==1?24:166,0);
                if(!view)return;
                float distance=(view.position-c.center).sqrMagnitude;
                bool near=distance<22*22;
                if(lung.gameObject.activeSelf!=near)
                {
                    lung.gameObject.SetActive(near);
                    foreach(var rib in ribs)rib.gameObject.SetActive(near);
                }
                if(!near)
                {
                    previous=-1;
                    recovered=null;
                    drawUp=-1;
                    eyeshine.enabled=false;
                    eyes[3].parent.gameObject.SetActive(false);
                    foreach(var bud in buds)if(bud.gameObject.activeSelf)bud.gameObject.SetActive(false);
                    device.gameObject.SetActive((records&4)==0);
                    return;
                }
                bool steady=PlayerPrefs.GetInt("BTS.Steady")!=0;
                float beat=MorrowCut.Breath(t);
                float reach=steady?.027f:.126f;
                lung.localScale=new Vector3(1-reach*beat,1+.084f*beat,1);
                // Only a nearby diver with the photograph can see the hidden
                // eye. The original one-look record and retreat stay unchanged.
                Vector3 focus=c.center+EyeCluster-view.position;
                bool close=MorrowCut.KnowsEyes(records) && focus.sqrMagnitude<20;
                bool shining=close && lamp && Vector3.Dot(view.forward,focus.normalized)>.79f;
                bool showing=close && c.EyeAnswer;
                if(eyes[3].parent.gameObject.activeSelf!=showing)eyes[3].parent.gameObject.SetActive(showing);
                eyeshine.intensity=Mathf.MoveTowards(eyeshine.intensity,shining?(steady?.31f:.63f):0,Time.deltaTime*.82f);
                eyeshine.enabled=eyeshine.intensity>.001f;
                // The sockets ride the leading sac through its stroke.
                for(int i=0;i<(showing?4:3);i++)
                {
                    var mount=eyes[i].parent;
                    var point=MorrowCut.Pupil(i);
                    point.x-=EyeCluster.x*reach*beat;
                    mount.localPosition=point;
                    if(i==3)continue;
                    bool target=shining && c.EyeGroup>=0 && !c.EyeAnswer && (c.EyeGoal&(1<<i))!=0;
                    if(buds[i].gameObject.activeSelf!=target)buds[i].gameObject.SetActive(target);
                }
                for(int i=0;i<ribs.Length;i++)
                {
                    float pulse=MorrowCut.Breath(t-.119f*i);
                    ribs[i].localScale=new Vector3(1-reach*pulse+.028f*Mathf.Sin(7.49f*i),1-.108f*pulse+.033f*Mathf.Cos(2.3f*i),1);
                    ribs[i].localRotation=Quaternion.Euler(2.46f*Mathf.Cos(2.31f*i),180+4.34f*Mathf.Sin(i*8.16f),3.14f*Mathf.Sin(i*2.11f));
                }
                umbilical.localRotation=Quaternion.Euler(9*Mathf.Sin(t*.93f),180+13*Mathf.Sin(t*.76f),7*Mathf.Cos(t*1.04f));
                for(int i=0;i<(showing?4:3);i++)
                {
                    var iris=eyes[i];
                    var mount=iris.parent;
                    var delta=view.position-iris.position;
                    float blink=Mathf.SmoothStep(0,1,Mathf.Abs(Mathf.Repeat(t+.12f*i,6.3f)-2.85f)*4);
                    bool examined=delta.sqrMagnitude<13 && Vector3.Dot(view.forward,-delta.normalized)>.945f;
                    float requested=examined?.045f:Mathf.Max(.04f,blink);
                    if(i==3)requested=1;
                    else if(shining)requested=c.EyeGroup<0?.71f:(c.eyeMask&(1<<i))!=0?1:.045f;
                    float aperture=Mathf.MoveTowards(iris.localScale.y,requested,Time.deltaTime*(steady?1.8f:shining?2.8f:5.5f));
                    iris.localScale=new Vector3(1,aperture,1);
                    lids[i].localScale=new Vector3(1,.59f+.41f*aperture,1);
                    if(delta.sqrMagnitude>.04f)
                    {
                        var neutral=mount.rotation*Quaternion.Euler(0,180,0);
                        iris.rotation=Quaternion.RotateTowards(neutral,Quaternion.LookRotation(delta),17);
                    }
                }
                bool taken=(records&4)!=0;
                if(taken && recovered==false && (view.position-device.position).sqrMagnitude<9)
                {
                    drawUp=t;
                    DiveAudio.Play("Click",.38f,device.position);
                }
                recovered=taken;
                float u=drawUp<0?1:Mathf.SmoothStep(0,1,(t-drawUp)/.56f);
                if(taken && u<1)device.position=Vector3.Lerp(c.center+MorrowCut.Witness,
                    view.position+view.forward*.53f-view.up*.24f+view.right*.11f,u);
                if(device.gameObject.activeSelf== (taken && u>=1))device.gameObject.SetActive(!taken || u<1);
                int phase=MorrowCut.Phase(t)<3?0:MorrowCut.Phase(t)<8?1:2;
                if(phase!=previous && previous>=0 && audible && distance<100 && phase!=0)
                    DiveAudio.Play(phase==1?"HullStress":"OtherBreath",steady?.14f:.33f,c.center+Vector3.up);
                previous=phase;
            }
            internal void Sleep(){if(root.gameObject.activeSelf)root.gameObject.SetActive(false);}
            internal void Release()
            {
                Sleep();
                work.Cancel();
                Object.Destroy(root.gameObject);
                if(bank)Object.Destroy(bank);
            }
        }
    }
}
