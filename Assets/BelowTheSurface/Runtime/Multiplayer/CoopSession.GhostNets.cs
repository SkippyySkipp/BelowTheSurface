using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // One live site per ocean. Clients draw this host-owned entry from the
        // existing dive snapshot, never roll a second catch or start their own timer.
        [Serializable] internal sealed class RescueSite
        {
            public Vector3 spot;
            public float yaw,born,cutAt,freeAt;
            public int serial,cuts,mesh;
            public string species;
            public FishCatch fish;
            public Quaternion Rotation=>Quaternion.Euler(0,yaw,0);
            public Vector3 Knot=>spot+Rotation*new Vector3(cuts==0?-.36f:.36f,.14f,0);
            public Vector3 Swimmer(float time)
            {
                float t=cuts<2?0:Mathf.Max(0,time-freeAt);
                float drift=Mathf.Max(0,t-6);
                return spot+Rotation*new Vector3(.12f*Mathf.Min(t,6)+drift*drift*.66f,.07f*Mathf.Sin(time*2)+t*.04f,.12f*t);
            }
        }
        int siteCounter,shownSite,lastCut;
        float netSearch;
        Transform netRoot,portNet,starboardNet,rescueFish,rescueTail;
        static int MeshGrade(float depth)
        {
            var bands=MarineRules.Current.meshDepth;
            return depth>=bands[1]?3:depth>=bands[0]?2:1;
        }
        bool SalvageAt(Vector3 spot,float depth)
        {
            using var pool=UnityEngine.Pool.ListPool<Seafloor.Site>.Get(out var sites);
            Seafloor.Nearby(OceanRenderer.Active,spot,38,sites);
            bool wreck=sites.Exists(s=>s.entry.id is "skiff" or "galleon" or "ironclad" or "quarter");
            bool danger=depth>=MarineRules.Current.meshDepth[1] ||
                dive.phase!=Hunt.Away && (spot-dive.shark).sqrMagnitude<28*28;
            return UnityEngine.Random.value<MarineRules.Current.SalvageChance(wreck,danger,OceanRenderer.Gale);
        }
        RescueSite NewRescue(Vector3 spot,float yaw,float depth,bool gear,float clock)
        {
            int serial=++siteCounter;
            var rng=new System.Random(unchecked(7919*serial+Mathf.RoundToInt(spot.x*20+spot.z)));
            var site=new RescueSite{spot=spot,yaw=yaw,born=clock,serial=serial};
            if(gear)site.mesh=MeshGrade(depth);
            else
            {
                var kind=PelagicCatalog.Roll(depth<8?0:depth<18?1:depth<32?2:depth<55?3:depth<85?4:depth<130?5:6,rng);
                site.species=kind.ItemId;
                site.fish=new FishCatch(kind,.39f+(float)rng.NextDouble()*.19f,depth)
                    {origin=1,condition=(byte)rng.Next(0,4)};
                site.fish.RollMutation(rng.Next(10000));
            }
            return site;
        }
        bool TrawlClear(Vector3 spot)
        {
            // Aim checks alone allow a net to float across a clear doorway,
            // or to appear inside an outcrop that has not streamed in yet.
            if(!float.IsFinite(spot.sqrMagnitude))return false;
            if(OverDiveSite(spot,0))return false;
            float floor=Seafloor.Height(spot);
            return float.IsFinite(floor) && spot.y-floor>=1.4f &&
                !Boats.DivingBell.Intersects(spot,2) &&
                !Physics.CheckSphere(spot,1.36f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        }
        void DriftNets()
        {
            var clock=OceanRenderer.Active.WaveTime;
            var site=dive.rescue;
            if(site!=null)
            {
                if((site.cuts>=2 && clock-site.freeAt>10) || (site.cuts<2 && clock-site.born>165))
                    dive.rescue=null;
                else return;
            }
            if(Time.time<netSearch)return;
            netSearch=Time.time+5;
            foreach(var person in peers.Values)
            {
                var d=person.Diver;
                if(!Diving(d) || d.Profile.AtHarbor || d.Profile.PressureDepth<2.5f)continue;
                var eye=d.Motor.View;
                var v=Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized;
                if(v.sqrMagnitude<.5f)continue;
                var spot=eye.position+Quaternion.Euler(0,UnityEngine.Random.Range(-31,32),0)*v*UnityEngine.Random.Range(7f,13f);
                if(!d.Profile.CanReach(spot) || !TrawlClear(spot) || school.Obstructed(eye,spot-eye.position))continue;
                dive.rescue=NewRescue(spot,eye.eulerAngles.y,d.Profile.PressureDepth,SalvageAt(spot,d.Profile.PressureDepth),clock);
                var wait=MarineRules.Current.siteWait;
                netSearch=Time.time+UnityEngine.Random.Range(wait[0],wait[1]+1);
                return;
            }
        }
        bool ReachesRescue(Diver d,Vector3 point,float range)
        {
            var view=d.Motor.View;
            var delta=point-view.position;
            return d.Profile.CanReach(point) && delta.sqrMagnitude<=range*range &&
                Vector3.Dot(view.forward,delta.normalized)>.86f && !school.Obstructed(view,delta);
        }
        bool CutRescue(Diver d)
        {
            var site=dive.rescue;
            if(site==null || site.cuts>=2 || !ReachesRescue(d,site.Knot,2.25f))return false;
            float now=OceanRenderer.Active.WaveTime;
            if(site.cuts==1 && now-site.cutAt<.33f)return true;
            site.cutAt=now;
            if(++site.cuts==2)
            {
                site.freeAt=now;
                if(site.mesh==0)
                {
                    var lab=d.Profile.Study;
                    lab.rescued++;
                    lab.Earn(3);
                    d.Profile.SaveHarbor();
                    CombatNotice(d,"Rescue +3 RP   ·   Scoop with your net or let it swim away.");
                }
            }
            return true;
        }
        string RecoverRescue(Diver d,int serial)
        {
            var site=dive.rescue;
            if(site==null || serial!=site.serial || site.cuts!=2 || !Diving(d))return "That rescue has ended.";
            var lab=d.Profile.Study;
            if(site.mesh>0)
            {
                if(!ReachesRescue(d,site.spot,2.6f))return "Move closer to the roll.";
                if(lab.uses>0)return "Finish your current mesh first.";
                lab.salvaged++;
                dive.rescue=null;
                d.Profile.FitMesh(site.mesh);
                return $"Reinforced mesh   ·   {lab.uses} scoops";
            }
            var species=Resolve(site.species);
            if(!species || !ReachesRescue(d,site.Swimmer(OceanRenderer.Active.WaveTime),2.6f))return "Swim closer.";
            if(!d.Inventory.NetEquipped || FishSchool.RequiredNet(species.SpeciesNumber)>d.Profile.NetLevel)
                return d.Inventory.NetEquipped?"Requires bigger net":"Equip your net.";
            if(!d.Inventory.AddSpecimen(species,site.fish))return "Make space in your pack.";
            dive.rescue=null;
            d.Profile.WearMesh();
            return species.DisplayName+"   ·   "+site.fish.State;
        }
        void DisplayRescue(RescueSite site)
        {
            var rig=local.Interaction;
            rig.MarineAction=null;
            rig.MarineHint=null;
            var eye=local.Motor.View;
            if(site==null || site.serial==0 || local.Profile.AtHarbor || Vector3.SqrMagnitude(site.spot-eye.position)>36*36)
            {
                if(netRoot)netRoot.gameObject.SetActive(false);
                return;
            }
            float clock=OceanRenderer.Active.WaveTime;
            if(!netRoot || shownSite!=site.serial)
            {
                if(netRoot){netRoot.gameObject.SetActive(false);Destroy(netRoot.gameObject);}
                shownSite=site.serial;
                lastCut=site.cuts;
                netRoot=NewPart("Abandoned trawl",transform,Vector3.zero);
                netRoot.SetPositionAndRotation(site.spot,site.Rotation);
                portNet=Haven("MarinePort",netRoot,Vector3.zero);
                starboardNet=Haven("MarineStarboard",netRoot,Vector3.zero);
                rescueTail=null;
                if(site.mesh>0)rescueFish=Haven("MarineRoll",netRoot,Vector3.zero);
                else
                {
                    var species=Resolve(site.species);
                    if(!species){Destroy(netRoot.gameObject);return;}
                    rescueFish=species.SpawnModel(netRoot).transform;
                    rescueFish.localScale=Vector3.one*FishSchool.ModelScale(site.fish.length);
                    rescueTail=rescueFish.Find("Tail");
                    CatchAppearance.Apply(rescueFish,site.fish.Appearance);
                }
            }
            netRoot.gameObject.SetActive(true);
            if(site.cuts!=lastCut){lastCut=site.cuts;DiveAudio.Play("Sever",.82f,site.spot);}
            float slack=site.cuts==0?0:Mathf.SmoothStep(0,1,(clock-(site.cuts==1?site.cutAt:site.freeAt))/.56f);
            void Fold(Transform part,int sign)
            {
                float pull=site.cuts==2?slack:0;
                float drop=site.cuts==2?(sign<0?1:slack):sign<0?slack:0;
                part.localPosition=new Vector3(pull*.74f*sign,-drop*.48f+.023f*Mathf.Sin(clock*1.7f),.028f*Mathf.Sin(clock));
                part.localRotation=Quaternion.Euler(3*Mathf.Sin(clock+sign),180,sign*drop*31);
            }
            Fold(portNet,-1);Fold(starboardNet,1);
            if(site.mesh==0)
            {
                float beat=Mathf.SmoothStep(.1f,1,.5f+.5f*Mathf.Sin(clock*2.8f));
                bool free=site.cuts==2;
                rescueFish.position=site.Swimmer(clock);
                rescueFish.localRotation=Quaternion.Euler(0,(free?64:90)+beat*7*Mathf.Sin(clock*8),free?0:11);
                if(rescueTail)rescueTail.localRotation=Quaternion.Euler(0,Mathf.Sin(clock*(free?7:16))*(free?25:14*beat),0);
            }
            if(!Diving(local))return;
            if(site.cuts<2 && ReachesRescue(local,site.Knot,2.5f))
                rig.MarineHint=local.Inventory.EquippedWeapon==Knife?$"[LMB] Cut {(site.cuts==0?"left":"right")} tie   ·   {site.cuts}/2":"Ghost net   ·   Equip a knife to cut the ties";
            else if(site.cuts==2 && ReachesRescue(local,rescueFish.position,2.6f))
            {
                rig.MarineHint=site.mesh>0?"[E] Recover reinforced mesh":local.Inventory.NetEquipped?"[E] Scoop rescued fish":"Equip your net or let it swim free";
                if(site.mesh>0 || local.Inventory.NetEquipped)rig.MarineAction=()=>Order(24,site.serial);
            }
        }
    }
}
