using System;
using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        string TagCatch(int id,Peer peer,int slot)
        {
            var d=peer.Diver;
            var h=d.Profile.Harbor;
            if(h.tag?.original>0)return "One transmitter per diver. Wait for your tagged fish to return.";
            var bag=d.Inventory;
            var held=bag.SelectedSlot;
            if(!d.Motor.IsSwimming || !d.Vitals.HeadUnderwater || held==null || held.Catches.Count==0 ||
                bag.SelectedIndex!=slot)return "Hold a fish underwater to release it with a tag.";
            var tag=new PassageTag{owner=d.Nickname,original=held.HeldLength,released=Now,origin=d.Body.position,
                catchData=new Exhibit(held.Item.ItemId,held.HeldCatch)};
            int key=school.TagRelease(bag,d.Motor.View,who=>TagFound(id,peer,tag,who));
            if(key==0)return "Find open water outside the bell.";
            h.tag=tag;
            trackedTags[id]=key;
            h.news="Released "+held.Item.DisplayName+" · "+Mathf.RoundToInt(tag.original*100)+" cm";
            d.Profile.SaveHarbor();
            return h.news;
        }
        void TagFound(int id,Peer owner,PassageTag tag,PlayerInventory who)
        {
            trackedTags.Remove(id);
            var p=owner.Diver.Profile;
            var h=p.Harbor;
            if(h.tag!=tag)return;
            h.tag=null;
            h.news="A predator took the tagged fish.";
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(!who || d.Inventory!=who)continue;
                var fish=tag.Grown(Now);
                float metres=Vector3.Distance(tag.origin,d.Body.position);
                h.news=$"{tag.owner}’s {Resolve(tag.catchData.species).DisplayName} recovered by {d.Nickname} · {tag.original*100:0} to {fish.length*100:0} cm · {metres:0} m from release";
                if(pair.Key!=id){d.Profile.Harbor.news=h.news;d.Profile.SaveHarbor();Tell(pair.Key,h.news);}
                break;
            }
            p.SaveHarbor();
            Tell(id,h.news);
        }
        void FollowTag(int id,Peer peer)
        {
            var m=peer.Harbor;
            var tag=peer.Diver.Profile.Harbor.tag;
            if(tag==null || tag.original<=0 || Time.time<m.tagCheck || Now-tag.released<180)return;
            m.tagCheck=Time.time+12;
            if(trackedTags.TryGetValue(id,out int prior) && school.Meal(prior,out _))return;
            // Prefer another active diver. A solo sighting still needs a real dive.
            foreach(var pair in peers.OrderBy(e=>e.Key==id))
            {
                var d=pair.Value.Diver;
                if(d.Health.IsDead || !d.Vitals.HeadUnderwater || !d.Motor.IsSwimming ||
                    Vector3.Distance(d.Body.position,tag.origin)<25 || d.Vitals.DepthMeters<3)continue;
                var fish=tag.Grown(Now);
                int key=school.PassThrough(Resolve(tag.catchData.species),fish,d.Motor.View,who=>TagFound(id,peer,tag,who));
                if(key==0)continue;
                trackedTags[id]=key;
                Tell(pair.Key,$"Tagged fish ahead · {tag.owner} · {fish.length*100:0} cm");
                m.tagCheck=Time.time+180;
                return;
            }
        }

        static readonly string[] zones={"galleon","geode","habitat","ironclad","quarter","wyrm","furnace","portico","sanctum"};
        static DiscoveryCatalog.Entry Ruin(Berth b)=>Array.Find(DiscoveryCatalog.Current.entries,
            item=>item.id==zones[b.active-1]);
        static float Heading(Berth b)=>((b.routeSeed%360)+b.node*137.5f)*Mathf.Deg2Rad;
        static Vector3 CacheAt(Berth b)=>b.goal+LegendGrounds.Radial(Heading(b))*(Ruin(b).radius+1);
        static Vector3 RelicAt(Berth b)
        {
            var q=CacheAt(b);
            q.y=Seafloor.Height(q)+.35f;
            return q;
        }
        string BeginSounding(Peer peer)
        {
            var b=peer.Harbor.card;
            b.node=0;
            b.origin=peer.Diver.Profile.Boat.PassagePoint??peer.Diver.Profile.Boat.transform.position;
            b.routeSeed=UnityEngine.Random.Range(1,100000000);
            if(!FindStation(b,peer.Diver.Profile))return "No clear anchorage. Try deeper water.";
            return "Uncharted Waters · follow the bearing to the first cache.";
        }
        bool FindStation(Berth b,FishingProfile p)
        {
            var rng=new System.Random(b.routeSeed+b.node);
            int first=rng.Next(8);
            b.active=b.node==3?9:1+(first+b.node*3)%8;
            var entry=Ruin(b);
            for(int i=0;i<128;i++)
            {
                var q=b.origin+LegendGrounds.Radial(Heading(b)+i*2.4f)*(45+rng.Next(0,64)+i*1.7f);
                q.y=Seafloor.Height(q);
                float depth=p.SeaLevel-q.y;
                if(depth<14 || depth>p.DepthLimit-2 || OceanRenderer.Active.ReefAt(q,entry.radius+3,out _))continue;
                if(berths.Values.Any(x=>x!=b && x.active!=0 && (x.goal-q).sqrMagnitude<625))continue;
                bool clear=true;
                for(int j=0;j<8;j++)
                {
                    var edge=q+LegendGrounds.Radial(j*.785398f)*entry.radius;
                    if(Mathf.Abs(Seafloor.Height(edge)-q.y)>2.8f){clear=false;break;}
                }
                if(!clear)continue;
                b.goal=q-Vector3.up*.37f;
                var point=RelicAt(b)+Vector3.up*.55f;
                if(!p.CanReach(point) || DeepWater.ClearStone(point,.57f)!=point)continue;
                if(Physics.CheckSphere(point,.57f,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))continue;
                b.depth=p.SeaLevel-point.y;
                return true;
            }
            b.active=0;
            return false;
        }
        void AdvanceSounding(Peer peer)
        {
            var b=peer.Harbor.card;
            var d=peer.Diver;
            var p=d.Profile;
            var h=p.Harbor;
            var point=RelicAt(b)+Vector3.up*.55f;
            var eye=d.Motor.View;
            if(!d.Motor.IsSwimming || d.Health.IsDead || !p.CanReach(point) || (eye.position-point).sqrMagnitude>8 ||
                Vector3.Dot(eye.forward,(point-eye.position).normalized)<.45f || school.Obstructed(eye,point-eye.position))return;
            h.treasures++;
            b.node++;
            string message="Cache recovered · "+Ruin(b).title;
            if(b.node==3)
            {
                h.charts++;
                if(h.pages!=127)
                {
                    message=clues[HarborLog.Bits(h.pages)];
                    h.pages=(h.pages<<1)|1;
                }
            }
            if(b.node==4)
            {
                h.openings++;
                h.fourthStop=b.goal;
                message="The drowned city answers. Keeper of the Signal is yours.";
                if(Wreck!=null && ChartCove(b,p,Wreck,b.goal))message+="   ·   New cove in K.";
            }
            p.PearlReward(b.node==4?25000:750+b.active*175);
            if(b.node<3 || b.node==3 && h.pages==127)
            {
                if(!FindStation(b,p))message+=" · No safe passage. Start a new chart from the deck.";
            }
            else b.active=0;
            Tell(b.id,message);
        }
    }
}
