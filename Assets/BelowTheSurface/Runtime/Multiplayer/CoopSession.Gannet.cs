using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // 0 find the valve, 1 release the pump, 2 recover a set-down load, 3 cleared.
        // The carrier is session-only. Losing the carrier restores the last valid pickup.
        int courier,support;
        // Network IDs can be reused before the next mine tick. Only the
        // actual connection that took a handle may carry or release it.
        Peer pumpCarrier,pumpHelper;
        bool HoldsPump(Peer who,bool helping)
        {
            int id=helping?support:courier;
            return id!=0 && who!=null && who==(helping?pumpHelper:pumpCarrier) &&
                peers.TryGetValue(id,out var current) && current==who && who.Harbor.arrived &&
                who.Harbor.card.id==id && (helping?who.Harbor.card.supportsPump:who.Harbor.card.carryingPump);
        }
        bool Grasp(Diver helper,Diver carrier,bool take)
        {
            if(helper==carrier || !HandsFreeForPump(helper) || !HandsFreeForPump(carrier) ||
                helper.Profile.Boat!=carrier.Profile.Boat || helper.Profile.OverLimit)return false;
            var a=helper.Motor.View;
            var b=carrier.Motor.View;
            var delta=FirstPersonBodyVisuals.RamCenter(b)+b.forward*.196f-a.position;
            float reach=take?.92f:1.15f;
            return delta.sqrMagnitude<=reach*reach && Vector3.Dot(a.forward,delta.normalized)>(take?.77f:.14f) &&
                !school.Obstructed(a,delta);
        }
        void Unbrace()
        {
            if(pumpHelper is Peer buddy)
            {
                buddy.Harbor.card.supportsPump=false;
                if(buddy.Diver?.Motor)buddy.Diver.Motor.HaulingRam=buddy.Diver.Motor.BracedRam=false;
                if(buddy.Diver?.Visuals)buddy.Diver.Visuals.SupportPump(null);
            }
            if(pumpCarrier?.Diver?.Motor)pumpCarrier.Diver.Motor.BracedRam=false;
            support=0;pumpHelper=null;
            nextHarbor=0;
        }
        float mineAttempt;
        MineSet cut;

        void ReleasePump()
        {
            Unbrace();
            if(pumpCarrier is Peer holder)
            {
                holder.Harbor.card.carryingPump=false;
                if(holder.Diver?.Motor)holder.Diver.Motor.HaulingRam=false;
            }
            courier=0;pumpCarrier=null;
        }

        void ClearMine()
        {
            ReleasePump();
            if(local?.Motor)local.Motor.HaulingRam=local.Motor.BracedRam=false;
            if(local?.Visuals)local.Visuals.SupportPump(null);
            if(local?.Visuals)local.Visuals.HoldPump(false);
            cut?.Release();
            cut=null;
        }

        static bool HandsFreeForPump(Diver d)=>Diving(d) && !d.Motor.Pulling && !d.Motor.Hooked &&
            !d.Motor.Carrying && !d.Motor.Carried && !d.Motor.Struggling && !d.Profile.AtHarbor &&
            !d.Motor.InGuardianAttack && !d.Profile.VacuumInHand && !d.Profile.UsingVacuum &&
            !d.Motor.Seating && !d.Motor.LifeVest && !d.Motor.RaftSeat && !d.Health.Critical &&
            !d.Profile.OverLimit && d.Inventory.SelectedSlot is not {IsEmpty:false};

        void SaveCut()
        {
            if(peers.TryGetValue(1,out var host))host.Diver.Profile.SaveHarbor();
            nextHarbor=0;
        }
        bool HasPump()
        {
            if(!school.Replica)return courier!=0;
            foreach(var b in berths.Values)if(b.carryingPump)return true;
            return false;
        }

        void DropPump(GannetCut mine,Peer carrier,bool delivered)
        {
            if(!HoldsPump(carrier,false) || mine==null || Wreck?.gannet!=mine)return;
            var d=carrier.Diver;
            var h=d.Profile.Harbor;
            var p=d.Motor.View.position-mine.crossing;
            bool filed=mine.stage>=3;
            if(!filed && delivered && HandsFreeForPump(d) && h.haul.Count<6 && peers.TryGetValue(1,out var captain))
            {
                // Credit, the ram and the depleted mine must survive together.
                var service=h.Service;
                string prior=JsonUtility.ToJson(service);
                var crew=Wreck?.sound;
                int board=crew?.board??0,serial=crew?.revision??0,stage=mine.stage;
                bool left=mine.deliveredLeft;
                h.haul.Add(new RecoveredPart{part=1,grade=100,ticket=++h.haulSerial});
                mine.deliveredLeft=p.x< -13.35f;
                mine.stage=3;
                mine.revision++;
                RecordService(d,1,"Recovered mine pump");
                filed=d.Profile.SaveWithCaptain(captain.Diver.Profile);
                if(filed)Tell(courier,"Gannet Cut   ·   Pristine steel ram stored on the salvage rack.",null);
                else
                {
                    h.haul.RemoveAt(h.haul.Count-1);h.haulSerial--;
                    JsonUtility.FromJsonOverwrite(prior,service);
                    if(crew!=null){crew.board=board;crew.revision=serial;}
                    mine.deliveredLeft=left;mine.stage=stage;mine.revision--;
                    Tell(courier,"Could not store the ram. Recover it again from the mine.",null);
                }
            }
            if(!filed && GannetCut.InPassage(p))
            {
                // Set the ram upright on its shoe, clear of the track and the cart.
                if(p.z< -1.6f){p.x=p.x<0?-1.11f:1.11f;p.z=Mathf.Max(-12,p.z);}
                else{p.x=Mathf.Clamp(p.x,-12,8.15f);p.z=p.z<0?-1.16f:1.16f;}
                p.y=.068f;
                mine.drop=p;
                mine.stage=2;
            }
            ReleasePump();
            if(filed)nextHarbor=0;
            else {mine.revision++;SaveCut();}
        }

        bool CanWorkMine(Diver d,GannetCut mine)
        {
            float reach=Mathf.Clamp(d.Profile.Stat(Gear.Recovery),2.22f,3.75f);
            return mine.stage is >=0 and <3 && Diving(d) && !d.Profile.AtHarbor && !d.Profile.OverLimit &&
                !d.Motor.Carried && !d.Motor.Carrying && !d.Motor.Struggling &&
                CanSalvage(d,mine.Find,reach,.957f) && !school.Obstructed(d.Motor.View,mine.Find-d.Motor.View.position);
        }

        void WorkMine(int id,Peer peer,CoopInput input)
        {
            var mine=Wreck?.gannet;
            if(school.Replica || !peers.TryGetValue(id,out var sender) || sender!=peer || peer.Harbor.card.id!=id ||
                mine==null || mine.revision<=0 || input.revision!=mine.revision || !peer.Harbor.arrived ||
                Time.unscaledTime<peer.NextDiveAction)return;
            var d=peer.Diver;
            if(courier==id && input.slot==4)
            {
                DropPump(mine,peer,false);
                return;
            }
            if(support==id && input.slot==6 && HoldsPump(peer,true))
            {
                Unbrace();
                mine.revision++;
                return;
            }
            if(courier!=0 && input.slot==5 && support==0 && peers.TryGetValue(courier,out var lead) &&
                HoldsPump(lead,false) && !Linked(peer.Harbor.card) && Grasp(d,lead.Diver,true))
            {
                support=id;pumpHelper=peer;
                peer.Harbor.card.supportsPump=true;
                d.Motor.HaulingRam=d.Motor.BracedRam=lead.Diver.Motor.BracedRam=true;
                mine.revision++;
                nextHarbor=0;
                Tell(id,"Grip secured   ·   Stay by the orange handle. Interact to let go.",null);
                return;
            }
            if(courier!=0 || input.slot!=mine.stage || !CanWorkMine(d,mine) || Linked(peer.Harbor.card))return;
            if(mine.stage==0)
            {
                mine.stage=1;
                Tell(id,"Brake released   ·   Follow the gold diamonds to the ore cart.",null);
            }
            else
            {
                if(!HandsFreeForPump(d) || d.Profile.Harbor.haul.Count>=6)return;
                courier=id;pumpCarrier=peer;
                peer.Harbor.card.carryingPump=true;
                d.Motor.HaulingRam=true;
                Tell(id,"Carry the ram through either blue exit. Interact to set it down.",null);
            }
            peer.NextDiveAction=Time.unscaledTime+.41f;
            mine.revision++;
            SaveCut();
            if(local==d)d.Interaction.PlayDiveAction(false);
        }

        string MinePrompt(bool pressed)
        {
            var mine=Wreck?.gannet;
            if(mine==null || mine.revision<=0 || OwnBerth?.book==null || mine.stage==3)return null;
            bool carrying=OwnBerth.carryingPump;
            if(!carrying && HasPump())
            {
                bool holding=OwnBerth.supportsPump;
                if(!holding)
                {
                    Diver worker=null;
                    foreach(var member in berths.Values)
                    {
                        if(member.supportsPump)return null;
                        if(member.carryingPump)worker=Source(member.id);
                    }
                    if(worker==null || Linked(OwnBerth) || !Grasp(local,worker,true))return null;
                }
                if(pressed)
                {
                    var grip=new CoopInput{type="gannet",slot=holding?6:5,revision=mine.revision};
                    if(school.Replica)Send(grip);
                    else if(peers.TryGetValue(MyBerth,out var buddy))WorkMine(MyBerth,buddy,grip);
                }
                return $"[{local.Interaction.InteractKey}] "+(holding?"Release the second grip":"Steady the orange grip");
            }
            if(!carrying && (!CanWorkMine(local,mine) || Linked(OwnBerth)))return null;
            if(!carrying && mine.stage!=0)
            {
                if(!HandsFreeForPump(local))return "Steel ram   ·   Empty your hands first";
                if(OwnBerth.book.haul.Count>=6)return "Steel ram   ·   Rack full";
            }
            string verb=carrying?"Set down the ram":mine.stage==0?"Release the cart brake":"Carry the steel ram   ·   2.4 kg";
            if(pressed)
            {
                var request=new CoopInput{type="gannet",slot=carrying?4:mine.stage,revision=mine.revision};
                if(school.Replica)Send(request);
                else if(peers.TryGetValue(MyBerth,out var self))WorkMine(MyBerth,self,request);
            }
            return $"[{local.Interaction.InteractKey}] {verb}";
        }

        static string ExitReading(Transform eye,GannetCut mine,Vector3 rel)
        {
            var exit=GannetCut.ExitPost(rel);
            return (rel-exit).sqrMagnitude<6.25f ?
                "Swim past the twin lights" : "Twin lights   ·   Exit "+Bearing(eye,mine.crossing+exit);
        }
        string MineReading(TideVault v,HarborLog h)
        {
            var mine=v?.gannet;
            if(mine==null || mine.revision<=0)return null;
            var eye=local.Motor.View;
            var rel=eye.position-mine.crossing;
            if(local.Vitals.OxygenNormalized<=.35f)
            {
                if(!GannetCut.InPassage(rel))return null;
                if(h.returnComputer)return DiveReturn.Read(local.Motor,local.Vitals,local.Profile,school,v);
                // Free emergency wayfinding even before the computer refit.
                return "Low air   ·   "+ExitReading(eye,mine,rel);
            }
            if(GannetCut.InPassage(rel))
            {
                if(OwnBerth.carryingPump || mine.stage==3 || HasPump())
                {
                    return ExitReading(eye,mine,rel);
                }
                return (mine.stage==0?"Brake valve   ·   ":"Steel ram   ·   ")+Bearing(eye,mine.Find);
            }
            return h.trackMine?"Gannet Cut   ·   "+Bearing(eye,mine.crossing+GannetCut.Mouth):null;
        }

        void UpdateMine(TideVault v)
        {
            bool host=!school.Replica;
            if(host && !(v.gannet is {revision:>0}) && Time.time>=mineAttempt)
            {
                mineAttempt=Time.time+120;
                v.gannet=GannetCut.Locate(v);
                if(v.gannet!=null)SaveCut();
            }
            if(!(v.gannet is {revision:>0} mine))return;
            if(host && courier!=0)
            {
                if(!peers.TryGetValue(courier,out var carrier) || !HoldsPump(carrier,false))
                {
                    ReleasePump();
                    mine.revision++;
                    SaveCut();
                }
                else
                {
                    var d=carrier.Diver;
                    if(support!=0 && (!peers.TryGetValue(support,out var buddy) || !HoldsPump(buddy,true) ||
                        !Grasp(buddy.Diver,d,false)))
                    {
                        Unbrace();
                        mine.revision++;
                    }
                    var pos=d.Motor.View.position-mine.crossing;
                    bool outOfMine=GannetCut.Outside(pos);
                    if(outOfMine || !HandsFreeForPump(d) || pos.sqrMagnitude>324)DropPump(mine,carrier,outOfMine);
                }
            }
            float range=Offing(mine.crossing);
            bool near=range<80*80;
            if((near || !server && range<134*134) && (cut!=null || StartScenery(mine.crossing,25)))
            {
                cut??=new MineSet(mine,transform);
                if(cut.Prepare(server || range<=25*25) && near)
                    cut.Refresh(mine,HasPump(),server?null:local?.Motor.View,OwnBerth?.book?.recoveredFilm??0);
                else cut.Hide();
            }
            else cut?.Hide();
            if(server)return;
            Diver worker=null;
            bool braced=false;
            foreach(var member in berths.Values)
            {
                if(member.carryingPump)worker=Source(member.id);
                if(member.supportsPump)braced=true;
            }
            void Draw(Diver d,Berth card)
            {
                if(d==null || !d.Motor)return;
                bool active=card?.carryingPump==true;
                bool assisting=card?.supportsPump==true && worker?.Motor;
                d.Motor.HaulingRam=active || assisting;
                d.Motor.BracedRam=assisting || active && braced;
                if(!d.Visuals)return;
                d.Visuals.HoldPump(active);
                d.Visuals.SupportPump(assisting?worker.Motor.View:null);
            }
            Draw(local,OwnBerth);
            if(host)foreach(var peer in peers.Values)
            {
                if(peer.Diver!=local)Draw(peer.Diver,peer.Harbor.card);
            }
            else foreach(var a in avatars)
                if(a.Value!=local)Draw(a.Value,berths.GetValueOrDefault(a.Key));
        }

        sealed class MineSet
        {
            readonly Transform root;
            readonly ExcavationBuild work;
            Transform brake,ram;
            Quaternion railAngle;
            LostCamera camera;
            internal bool HasCamera=>camera?.Visible==true;
            Mesh bank;
            MeshRenderer[] trim;
            bool detail=true;
            int change;
            internal MineSet(GannetCut mine,Transform parent)
            {
                root=NewPart("Gannet Cut",parent,Vector3.zero);
                root.SetPositionAndRotation(mine.crossing,Quaternion.identity);
                root.gameObject.SetActive(false);
                work=new ExcavationBuild(Build());
            }
            internal bool Prepare(bool immediate)=>work.Prepare(immediate);
            IEnumerator<int> Build()
            {
                foreach(var step in Seafloor.BuildBank(root,true,mesh=>bank=mesh))yield return step;
                yield return 0;
                var block=new MaterialPropertyBlock();
                Transform Mount(string part,Vector3 offset,float yaw,bool blue,bool collision=true)
                {
                    var mount=NewPart(part,root,offset);
                    mount.localRotation=Quaternion.Euler(0,yaw,0);
                    var art=Haven("MarineGannet"+part,mount,Vector3.zero,1,collision);
                    Vector3 lamp=mount.position;
                    if(collision)lamp+=mount.rotation*new Vector3(blue?-1.49f:1.49f,1.72f,-1.26f);
                    foreach(var r in art.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        r.GetPropertyBlock(block);
                        block.SetVector("_Petrel",new Vector4(lamp.x,lamp.y,lamp.z,blue?9:8));
                        r.SetPropertyBlock(block);
                    }
                    return art;
                }
                Transform sleeper=null;
                Mount("Crossing",Vector3.zero,0,true);
                yield return 0;
                Mount("Rubble",new Vector3(0,0,3.19f),0,false);
                Mount("Rubble",new Vector3(13.39f,0,0),90,false);
                yield return 0;
                for(int i=1;i<=2;i++)
                {
                    Mount("Gallery",Vector3.back*(i*5),0,true);
                    Mount("Gallery",Vector3.left*(i*5),90,true);
                    sleeper=Mount("Gallery",Vector3.right*(i*5),90,false);
                    Mount("Daymark",new Vector3(-1.51f,1.71f,-i*5-1.26f),0,true,false);
                    Mount("Daymark",new Vector3(-i*5-1.26f,1.71f,1.51f),90,true,false);
                    Mount("Claim",new Vector3(i*5-1.26f,1.71f,-1.51f),90,false,false);
                    yield return 0;
                }
                Mount("Daymark",new Vector3(-1.41f,1.81f,-1.46f),90,true,false);
                Mount("Claim",new Vector3(1.53f,1.81f,1.32f),0,false,false);
                Mount("Cart",GannetCut.Cart,90,false);
                work.CookSolids(root);
                yield return 0;
                camera=new LostCamera(root,GannetLens,new Vector3(-8,-67,16),sleeper,new Vector3(8.74f,1.71f,-1.51f));
                brake=SoundingPart("Valve",root,GannetCut.Key);
                brake.localScale=Vector3.one*2.38f;
                brake.localRotation=Quaternion.Euler(-90,0,0);
                ram=SoundingPart("Cylinder",root,GannetCut.Load);
                FirstPersonBodyVisuals.FitRail(ram);
                railAngle=ram.localRotation;
                ram.localScale=Vector3.one*1.53f;
                FoundryPart("DavitSaddle",root,GannetCut.NearSaddle);
                var saddle=FoundryPart("DavitSaddle",root,GannetCut.LeftSaddle);
                saddle.localRotation=Quaternion.Euler(0,90,0);
                trim=System.Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(true),x=>x.name.EndsWith("Trim",System.StringComparison.Ordinal));
            }
            internal void Refresh(GannetCut mine,bool busy,Transform eye,int film)
            {
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                camera.Refresh(eye,(film&1)!=0,Time.time);
                bool near=eye && (eye.position-mine.crossing).sqrMagnitude<(detail?1764:1444);
                if(detail!=near)
                {
                    foreach(var r in trim)r.enabled=near;
                    detail=near;
                }
                if(change!=0 && change!=mine.revision && near)DiveAudio.Play("LiftRatchet",.42f,mine.Find);
                change=mine.revision;
                brake.localRotation=Quaternion.RotateTowards(brake.localRotation,Quaternion.Euler(-90,mine.stage==0?0:148,0),Time.deltaTime*213);
                bool docked=mine.stage==3;
                if(docked)
                {
                    var lead=Quaternion.Euler(0,mine.deliveredLeft?90:0,0);
                    ram.localPosition=(mine.deliveredLeft?GannetCut.LeftSaddle:GannetCut.NearSaddle)+lead*new Vector3(-.29f,.81f,0);
                    ram.localRotation=lead*Quaternion.Euler(0,180,90);
                }
                else
                {
                    ram.localPosition=mine.stage==2?mine.drop:GannetCut.Load;
                    ram.localRotation=railAngle;
                }
                bool shown=!busy;
                if(ram.gameObject.activeSelf!=shown)ram.gameObject.SetActive(shown);
            }
            internal void Hide(){if(root && root.gameObject.activeSelf)root.gameObject.SetActive(false);}
            internal void Release()
            {
                Hide();
                work.Cancel();
                if(root)Destroy(root.gameObject);
                if(bank)Destroy(bank);
            }
        }
    }
}
