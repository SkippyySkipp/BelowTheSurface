using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        const float PullDuration=.65f;
        float localPull=-1;

        static bool FreeStroke(Diver d)=>Diving(d) && !d.Profile.AtHarbor && !d.Motor.Carried &&
            !d.Motor.Carrying && !d.Motor.HaulingRam && !d.Motor.Struggling && !d.Motor.Pulling && !d.Motor.Hooked &&
            !d.Motor.Seating && !d.Motor.InGuardianAttack && !d.Motor.MenuOpen && !d.Profile.UsingVacuum &&
            !d.Profile.VacuumInHand && !Boats.DivingBell.Sheltered(d.Motor.View.position);

        internal static bool VestUnbound(Berth b)=>!b.flying && !b.pilot && !(Linked(b) && b.link.agreed);
        static bool VestHandsFree(Diver d)=>!d.Motor.ChamberLine && !d.Motor.RaftSeat && !d.Motor.Pressurized &&
            !d.Motor.PoweredGrip && !d.Motor.SailOpen && d.Inventory.SelectedSlot is not {IsEmpty:false,Item:{IsFish:true}};
        bool ClearAscent(Diver d,float distance)=>FreeStroke(d) && VestHandsFree(d) &&
            !Ocean.WinterLead.Overhead(d.Motor.View.position) && d.Motor.ClearAbove(distance) &&
            !school.Obstructed(d.Motor.View,Vector3.up*distance);

        void VentLifeVest(int id,Peer peer,bool blocked)
        {
            var m=peer.Harbor;
            m.card.lifting=false;
            m.card.jacketRevision++;
            m.pullingTab=-1;
            peer.Diver.Motor.LifeVest=false;
            nextHarbor=0;
            if(blocked)Tell(id,"Vest vented   ·   Check overhead before ascending.",null);
        }

        static bool CanGlide(Diver d,Berth b)=>!b.lifting && !d.Profile.OverLimit && FreeStroke(d) && EmptyGrip(d) &&
            !d.Inventory.IsOpen && !d.Health.Critical && d.Vitals.OxygenNormalized>.24f;
        void OpenFoil(int id,Peer peer,CoopInput input)
        {
            var b=peer.Harbor.card;
            var d=peer.Diver;
            if(Race || !peer.Harbor.arrived || b.book==null || b.book!=d.Profile.Harbor || b.wingRevision!=input.revision ||
                input.slot is <0 or >1 || b.flying==(input.slot==1) || input.slot==1 && !CanGlide(d,b))return;
            b.flying=input.slot==1;
            b.wingRevision++;
            d.Motor.SailOpen=b.flying;
            nextHarbor=0;
        }

        void PullTab(int id,Peer peer,CoopInput input)
        {
            var m=peer.Harbor;
            var b=m.card;
            var d=peer.Diver;
            if(Race || !m.arrived || b.id!=id || !peers.TryGetValue(id,out var actor) || actor!=peer ||
                b.book==null || b.jacketRevision!=input.revision || b.book!=d.Profile.Harbor)return;
            if(input.slot==0)
            {
                m.pullingTab=-1;
                if(b.lifting)VentLifeVest(id,peer,false);
                return;
            }
            if(!b.book.cartridge || !b.book.jacket || b.lifting || input.slot is <1 or >2)return;
            if(!VestUnbound(b) || !VestHandsFree(d))
            {
                m.pullingTab=-1;
                if(input.slot==1)Tell(id,Linked(b) && b.link.agreed?"[Y] Release your buddy before inflating. Charge kept.":
                    b.flying?"[,] Fold the wing first. Charge kept.":"Release cargo, gear and lines first. Charge kept.",null);
                return;
            }
            if(!ClearAscent(d,1.32f))
            {
                if(input.slot==1)Tell(id,"No clearance   ·   Charge kept.",null);
                m.pullingTab=-1;
                return;
            }
            if(input.slot==1){m.pullingTab=Time.time;return;}
            float elapsed=Time.time-m.pullingTab;
            if(m.pullingTab<0 || elapsed<PullDuration-.08f || elapsed>3)return;
            m.pullingTab=-1;
            // An unsolicited invitation must not block an emergency ascent.
            if(Linked(b))Detach(b.link);
            b.book.cartridge=false;
            b.lifting=true;
            m.ventAt=Time.time+24;
            b.jacketRevision++;
            d.Profile.SaveHarbor();
            nextHarbor=0;
        }

        void PropulsionFor(int id,Peer peer)
        {
            var d=peer.Diver;
            var m=peer.Harbor;
            var b=m.card;
            if(d==null || !d.Motor)return;
            var motor=d.Motor;
            float use=motor.PoweredStroke;
            motor.PoweredStroke=0;
            var h=b.book;
            if(!m.arrived || h==null || Race)
            {
                motor.SailOpen=motor.PoweredGrip=motor.LifeVest=false;
                return;
            }
            if(m.pullingTab>=0 && (Time.time-m.pullingTab>3 || !VestUnbound(b) || !ClearAscent(d,1.32f)))m.pullingTab=-1;
            if(b.lifting)
            {
                bool free=VestUnbound(b) && VestHandsFree(d) && FreeStroke(d);
                bool blocked=free && !ClearAscent(d,.89f);
                if(Time.time>=m.ventAt || !free || blocked)VentLifeVest(id,peer,blocked);
            }
            if(use>0 && h.battery>0 && d.Profile.Expedition.scooter)
            {
                // Accumulate simulation time on the host. Replicate only whole seconds.
                m.chargeTime+=use*(b.duty==3?.9f:1);
                if(m.chargeTime>=1)
                {
                    int debit=Mathf.Min(h.battery,Mathf.FloorToInt(m.chargeTime));
                    h.battery-=debit;
                    m.chargeTime-=debit;
                    if(h.battery==0 || h.battery%10==0)d.Profile.SaveHarbor();
                }
                if(Time.time>=m.wakeAt)
                {
                    m.wakeAt=Time.time+.81f;
                    school.ScatterFrom(motor.View.position,5.2f,motor.View.forward);
                    if(InOpenWater(d))BroadcastNoise(id,d);
                }
            }
            if(b.flying && !CanGlide(d,b))
            {
                b.flying=false;
                b.wingRevision++;
                nextHarbor=0;
            }
            motor.SailOpen=b.flying;
            motor.LifeVest=b.lifting;
            motor.PoweredGrip=CanDrive(d,b) && h.battery>0;
            bool spinning=use>0 && motor.PoweredGrip;
            if(spinning!=b.spinning){b.spinning=spinning;nextHarbor=0;}
        }

        static bool CanDrive(Diver d,Berth b)=>!b.lifting && d.Profile.Expedition.scooter &&
            d.Inventory.SelectedSlot is {IsEmpty:false} slot && slot.Item.IsScooter &&
            !d.Profile.OverLimit && !d.Profile.Jammed && FreeStroke(d);

        void ReadPullTab(Berth b)
        {
            var key=Keyboard.current?.lKey;
            void SendPull(int op)
            {
                var input=new CoopInput{type="ascentVest",slot=op,revision=b.jacketRevision};
                if(school.Replica)Send(input);
                else if(peers.TryGetValue(MyBerth,out var owner))PullTab(MyBerth,owner,input);
            }
            bool accept=key!=null && Application.isFocused && FreeStroke(local);
            if(b.lifting)
            {
                localPull=-1;
                if(key!=null && Application.isFocused && key.wasPressedThisFrame)SendPull(0);
            }
            else if(localPull>=0 && (!accept || !key.isPressed || !b.book.cartridge))
            {
                localPull=-1;
                SendPull(0);
            }
            else if(accept && b.book.cartridge)
            {
                if(key.wasPressedThisFrame){localPull=Time.time;SendPull(1);}
                if(localPull>=0 && Time.time-localPull>=PullDuration){localPull=-1;SendPull(2);}
            }
        }

        void UpdatePropulsion()
        {
            if(!school)return;
            if(!school.Replica)foreach(var pair in peers)PropulsionFor(pair.Key,pair.Value);
            if(server || local==null)return;
            var b=OwnBerth;
            if(Race || b?.book==null)
            {
                localPull=-1;
                local.Motor.SailOpen=local.Motor.Roast=local.Motor.PoweredGrip=local.Motor.LifeVest=false;
                if(local.Visuals)local.Visuals.WingPose(false,0,Time.deltaTime);
                return;
            }
            if(school.Replica)
            {
                local.Motor.SailOpen=b.flying && CanGlide(local,b);
                local.Motor.Roast=b.fed && b.book.Kitchen.meal==2;
                local.Motor.PoweredGrip=b.book.battery>0 && CanDrive(local,b);
                local.Motor.LifeVest=b.lifting && VestUnbound(b) && ClearAscent(local,.89f);
            }
            if(b.book.jacket || localPull>=0)ReadPullTab(b);
            if(Keyboard.current?.commaKey.wasPressedThisFrame==true && Application.isFocused && !ledgerOpen && (b.flying || CanGlide(local,b)))
            {
                var command=new CoopInput{type="hydroplane",slot=b.flying?0:1,revision=b.wingRevision};
                if(school.Replica)Send(command);
                else if(peers.TryGetValue(MyBerth,out var owner))OpenFoil(MyBerth,owner,command);
            }
            void Show(Diver d,Berth state)
            {
                if(d?.Visuals && state?.book!=null)
                {
                    d.Visuals.Propulsion(state.book.battery/(float)HarborLog.FullBattery,state.spinning,state.book.jacket,state.lifting);
                    d.Visuals.WingPose(state.flying && !state.lifting,d.Motor.Incidence,Time.deltaTime);
                }
            }
            Show(local,b);
            foreach(var a in avatars)
                if(a.Value!=local && berths.TryGetValue(a.Key,out var remote))Show(a.Value,remote);
            if(!school.Replica)foreach(var entry in peers.Values)
                if(entry.Diver!=local)Show(entry.Diver,entry.Harbor.card);
        }

        string EquipmentReading()
        {
            var b=OwnBerth;
            if(b.lifting)return "Vest rising   ·   [L] Vent";
            if(localPull>=0)return $"Pull tab   ·   {Mathf.Clamp01((Time.time-localPull)/PullDuration):P0}";
            if(!Diving(local) || local.Vitals.OxygenNormalized<=.35f)return null;
            if(b.flying)
            {
                var flow=Thermocline.Sample(local.Body.position,local.Profile.SeaLevel);
                return $"Wing   ·   {(flow.y>.53f?"Upwelling":flow.x>0?"East flow":"West flow")}   ·   A / D   Bank   ·   W / S   Dive / flare   ·   [,] Fold";
            }
            if(local.Inventory.SelectedSlot is {IsEmpty:false} item && item.Item.IsScooter)
                return b.book.battery<=0?"Scooter empty   ·   Recharge at home":$"Scooter   {b.book.battery} s   ·   Swim forward";
            return null;
        }
    }
}
