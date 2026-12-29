using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Header("Field gear")]
        [SerializeField, Min(1)] float knifeDamage=22, spearDamage=32, throwDamage=46, edgeBonus=10;
        [SerializeField, Min(.2f)] float swingDelay=.56f;
        [SerializeField] bool friendlyFire=true;
        [SerializeField, Range(0,1)] float crewDamage=.12f;
        [SerializeField, Min(1)] float launchSpeed=14, returnSpeed=11;
        [SerializeField, Min(10)] float guardianRespawnSeconds=110;
        [SerializeField, Min(50)] float guardianHealth=240;
        float wounds;
        const byte Knife=1,Spear=2,Flying=3,Stuck=4,Returning=5;

        // Only the selected slot can arm a diver. A thrown spear has its own
        // lifetime, so the net and knife remain usable while it is away.
        static byte SelectedWeapon(Diver d)
        {
            if (d.Health.IsDead || d.Motor.HelmBoat || d.Motor.Carrying || d.Motor.Carried || d.Motor.Climbing) return 0;
            var kit=d.Profile.Expedition;
            return d.Inventory.EquippedWeapon switch
            {
                Knife when kit.knife>0 => Knife,
                Spear when kit.spear>0 => Spear,
                _ => 0
            };
        }

        void UseTool(int id,Diver d,int request)
        {
            var kit=d.Profile.Expedition;
            if(d.Health.IsDead || d.Motor.InGuardianAttack || d.Motor.Carried || d.Motor.Carrying || d.Motor.Climbing) return;
            if(request==0)
            {
                if(d.Profile.HealKit(d.Health))
                {
                    Tell(id,$"Bandage on   ·   {d.Health.CurrentHealth:0} HP");
                    if(d==local) DiveAudio.Play("Patch",.65f);
                }
                return;
            }
            byte selected=SelectedWeapon(d);
            if(d.tool>=Flying && selected!=Knife)
            {
                if(request==3 && selected==Spear && d.tool==Stuck && Vector3.Distance(d.Motor.View.position,d.tip)<2.8f &&
                    !school.Obstructed(d.Motor.View,d.tip-d.Motor.View.position)) d.tool=Spear;
                return;
            }
            if(selected==0 || request is not (3 or 4) || Time.time<d.nextSwing || !Diving(d) ||
                SafeWater(d) || d.Profile.UsingVacuum || d.Profile.VacuumInHand) return;
            bool cast=request==4;
            if(cast && selected!=Spear) return;
            d.nextSwing=Time.time+swingDelay;
            unchecked { d.swing++; }
            Transform view=d.Motor.View;
            if(cast)
            {
                d.aim=view.forward;
                d.tip=view.position;
                d.tool=Flying;
                d.remaining=d.Profile.ThrowRange;
                return;
            }
            bool blade=selected==Knife;
            if(blade && CutRescue(d))return;
            Hit(d,view.position,view.forward,blade?1.94f:3.1f,blade?knifeDamage+edgeBonus*(kit.knife-1):
                spearDamage+edgeBonus*(kit.spear-1),false);
        }

        void CombatNotice(Diver d,string text)
        {
            foreach (var pair in peers)
                if (pair.Value.Diver==d) { Tell(pair.Key,text); break; }
        }

        bool Hit(Diver d,Vector3 from,Vector3 direction,float distance,float damage,bool cast)
        {
            if (school.Replica || damage<=0) return false;
            damage=d.Profile.WeaponDamage(damage,!cast && d.Inventory.EquippedWeapon==Knife,cast);
            bool InReach(Vector3 point,float radius)
            {
                Vector3 delta=point-from;
                float along=Mathf.Clamp(Vector3.Dot(direction,delta),0,distance);
                return (delta-along*direction).sqrMagnitude<=radius*radius &&
                    !school.Obstructed(d.Motor.View,point-d.Motor.View.position);
            }
            if(dive.phase is not (Hunt.Away or Hunt.Retreat or Hunt.Exhausted or Hunt.Restraining) &&
                (InReach(dive.shark,cast?.84f:1.12f) ||
                 InReach(dive.shark-dive.direction*(PredatorReach(dive.hunter)*.36f),Mathf.Clamp(PredatorReach(dive.hunter)*.28f,.5f,2)) ||
                 !cast && dive.phase==Hunt.Hold &&
                 peers.TryGetValue(dive.target,out var victim) && victim.Diver==d))
            {
                wounds+=damage;
                float hp=dive.hunter switch { Hunter.Eel=>44,Hunter.Siren=>102,Hunter.Mimic=>88,Hunter.Angler=>95,_=>75 };
                if(wounds>=hp)
                {
                    // Release any latch first. Away removes the predator from every
                    // view immediately, without playing the ordinary retreat swim.
                    Retreat(direction);
                    dive.phase=Hunt.Away;
                    dive.target=0;
                    nextHunt=Mathf.Max(nextHunt,Time.time+20);
                    nextStalker=Mathf.Max(nextStalker,Time.time+20);
                    listenAfter=Mathf.Max(listenAfter,Time.time+20);
                    CombatNotice(d,$"{dive.hunter} defeated");
                }
                else CombatNotice(d,$"{dive.hunter}   ·   {hp-wounds:0} HP");
                return true;
            }
            if(HitSentry(d,damage,InReach))return true;
            if(watches!=null)
            {
                for(int i=0;i<watches.Length;i++)
                {
                    var w=watches[i];
                    if(!w.awake || Time.time<w.defeatedUntil) continue;
                    var h=grounds[i].hunt;
                    float radius=Mathf.Clamp(h.reach*.55f,1.55f,3);
                    var spine=w.pose.forward*(radius*1.24f);
                    if(!InReach(w.pose.position,radius) && !InReach(w.pose.position+spine,radius*.82f) &&
                        !InReach(w.pose.position-spine,radius*.84f)) continue;
                    w.wounds+=damage;
                    float hp=guardianHealth+(int)h.kind*36;
                    if(w.wounds<hp) CombatNotice(d,$"{h.name}   ·   {hp-w.wounds:0} HP");
                    else
                    {
                        w.defeatedUntil=Time.time+guardianRespawnSeconds;
                        w.wounds=w.searchUntil=w.until=0;
                        CancelAttack(w);
                        w.awake=false;
                        CombatNotice(d,$"{h.name} defeated");
                    }
                    return true;
                }
            }
            if(school.StrikeLunarFish(d.Motor.View,from,direction,distance))
            {
                CombatNotice(d,"Attacking fish defeated");
                return true;
            }
            if(friendlyFire && crewDamage>0)
                foreach(var pair in peers)
                {
                    var other=pair.Value.Diver;
                    if(other==d || !Diving(other) || Protected(other) || !InReach(other.Motor.View.position-Vector3.up*.36f,.54f)) continue;
                    other.Health.PlayfulHit(damage*crewDamage);
                    return true;
                }
            return false;
        }

        void SimulateTools()
        {
            foreach(var pair in peers)
            {
                Diver d=pair.Value.Diver;
                if(d.Health.IsDead || !d.Motor.enabled) { d.tool=0; d.knifeInFlight=false; d.Inventory.FieldHeld=false; continue; }
                var selected=SelectedWeapon(d);
                d.knifeInFlight=d.tool>=Flying && selected==Knife;
                d.Inventory.FieldHeld=selected!=0;
                if(d.tool<Flying) { d.tool=selected; continue; }
                var kit=d.Profile.Expedition;
                var view=d.Motor.View;
                float dt=Mathf.Min(Time.deltaTime,.1f);
                if(d.tool==Flying)
                {
                    float step=Mathf.Min(d.remaining,dt*launchSpeed*d.Profile.SpearSpeed);
                    Vector3 end=d.tip+d.aim*step;
                    d.remaining-=step;
                    var ocean=OceanRenderer.Active;
                    bool blocked=(ocean && ocean.Settings && end.y>ocean.Settings.waterLevel+.12f) ||
                        end.y<=Seafloor.Height(end)+.16f || Physics.Linecast(d.tip,end,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
                    bool landed=!blocked && Hit(d,d.tip,d.aim,step,throwDamage+edgeBonus*(kit.spear-1),true);
                    if(!blocked) d.tip=end;
                    if(blocked || landed || d.remaining<=.001f)
                    {
                        d.tool=Stuck;
                        d.returnAt=Time.time+.58f;
                    }
                }
                else if(d.tool==Stuck && kit.recall>0 && Time.time>=d.returnAt) d.tool=Returning;
                else if(d.tool==Returning)
                {
                    var palm=view.TransformPoint(.24f,-.27f,.48f);
                    d.tip=Vector3.MoveTowards(d.tip,palm,dt*returnSpeed*FishingProfile.ReturnSpeed[kit.recall]);
                    if(Vector3.Distance(d.tip,palm)<.22f) d.tool=selected;
                }
            }
        }

        void ApplyTool(Diver d,DiverPose pose)
        {
            d.Profile.ShowAppearance(pose.costume);
            d.tool=pose.armament;
            d.remoteForge=pose.forgeMask;
            d.knifeInFlight=d.tool>=Flying && pose.heldItem==ItemDefinition.KnifeId;
            d.swing=pose.swing;
            d.tip=pose.spearPoint;
            d.aim=pose.spearDir;
        }

        void DisplayTools()
        {
            var kb=Keyboard.current;
            if(kb!=null && !local.Motor.HelmBoat && local.Motor.HasGameplayPointer && !local.Inventory.IsOpen && !local.Inventory.MenuOpen &&
                !panel && !local.Health.IsDead)
            {
                int request=kb.hKey.wasPressedThisFrame ? 0 :
                    local.Inventory.EquippedWeapon!=0 && Mouse.current?.leftButton.wasPressedThisFrame==true ? 3 :
                    local.Inventory.EquippedWeapon==Spear && local.tool==Spear && Mouse.current?.rightButton.wasPressedThisFrame==true ? 4 : -1;
                if(request>=0)
                {
                    if(school.Replica) Send(new CoopInput{type="fieldUse",slot=request});
                    else UseTool(1,local,request);
                }
            }
            if(school.Replica)
            {
                Present(local);
                foreach(var other in avatars.Values) Present(other);
            }
            else foreach(var p in peers.Values) Present(p.Diver);
        }

        void Present(Diver d)
        {
            var sea=OceanRenderer.Active;
            if(sea && sea.HasSnowSurface && d.Motor && !d.Health.IsDead)
            {
                // Same presentation path for the local diver, host peers and
                // interpolated remote avatars. The motor's origin is at the feet.
                if(!d.Motor.Aboard)
                    sea.TouchSnow(d.Body,d.Body.position+Vector3.up*.84f,.66f,.89f);
                if(d.tool>=Flying)sea.TouchSnow(d,d.tip,d.knifeInFlight?.21f:.26f,.24f);
            }
            if(!d.Visuals) return;
            d.Inventory.FieldHeld=d.tool is Knife or Spear || d.knifeInFlight || (d.tool>=Flying && d.Inventory.EquippedWeapon==Spear);
            byte forge=school.Replica && d!=local ? d.remoteForge : d.Profile.Expedition.ForgeMask;
            d.Visuals.SetField(d.tool,d.swing,d.tip,d.aim,d.knifeInFlight,forge);
        }

        string Bearing()
        {
            var delta=local.Motor.View.InverseTransformPoint(local.tip);
            if(delta.magnitude<2.8f) return "Within reach";
            if(Mathf.Abs(delta.y)>Mathf.Max(Mathf.Abs(delta.z),Mathf.Abs(delta.x))) return delta.y>0?"Above":"Below";
            if(delta.z<0) return "Behind";
            return Mathf.Abs(delta.x)<.2f*delta.z ? "Ahead" : delta.x<0?"Left":"Right";
        }

        string FieldHint()
        {
            if (panel || local.Motor.MenuOpen || local.Inventory.MenuOpen || local.Health.IsDead) return null;
            string hint=local.tool switch {
                Knife=>"[LMB] Slash", Spear=>"[LMB] Thrust    [RMB] Throw",
                Flying=>"Spear in flight", Returning=>"Recalling spear",
                Stuck=>(local.Inventory.EquippedWeapon==Spear ? "[LMB] Retrieve spear" : "Select spear to retrieve")+
                    $"   ·   {Bearing()}   ·   {Vector3.Distance(local.tip,local.Motor.View.position):0.0} m",
                _=>"" };
            if (local.knifeInFlight) hint="[LMB] Slash     "+hint;
            if(local.Profile.Kits>0) hint+=$"     [H] Heal ×{local.Profile.Kits}";
            return hint.Trim();
        }
    }
}
