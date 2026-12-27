using System.Collections.Generic;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        void MissedRush(Diver prey)
        {
            if(dive.hunter is not (Hunter.Blacktip or Hunter.Angler or Hunter.Eel) ||
                !Diving(prey) || forcedHunt || Vector3.Distance(prey.Motor.View.position,dive.shark)>14)
            {Retreat(dive.direction);return;}
            dive.phase=Hunt.Exhausted;
            dive.attempt++;
            dive.handler=dive.helper=0;
            dive.tension=0;
            dive.windowEnd=OceanRenderer.Active.WaveTime+MarineRules.Current.window+prey.Profile.Research(4);
        }

        string ClipPredator(Diver diver,int id,int serial)
        {
            if(serial!=dive.attempt || dive.phase is not (Hunt.Exhausted or Hunt.Restraining) ||
                OceanRenderer.Active.WaveTime>=dive.windowEnd || !Diving(diver) ||
                !ReachesRescue(diver,dive.shark,4.5f))return "Move within 4 m and face the exhausted predator.";
            if(!diver.Inventory.NetEquipped)return "Equip your fishing net to secure the line.";
            if(dive.handler==id || dive.helper==id)return "Stay close while the line tightens.";
            if(dive.handler!=0)
            {
                if(dive.helper!=0 || Race)return "Another diver has the line.";
                dive.helper=id;
                return "Supporting the capture.";
            }
            var log=diver.Profile.Study;
            if(log.landed!=0)return "Deliver your last capture first.";
            if(log.lines<=0)return "Buy a line in Marine lab at your house.";
            dive.handler=id;
            dive.phase=Hunt.Restraining;
            return "Keep your net out and stay within 5 m.";
        }

        bool HoldingLine(int id)
        {
            if(!peers.TryGetValue(id,out var peer))return false;
            var d=peer.Diver;
            var v=d.Motor.View;
            return Diving(d) && d.Inventory.NetEquipped && d.Profile.CanReach(dive.shark) &&
                Vector3.SqrMagnitude(v.position-dive.shark)<25 && !school.Obstructed(v,dive.shark-v.position);
        }

        void Restrain(float dt)
        {
            float clock=OceanRenderer.Active.WaveTime;
            bool pulling=dive.phase==Hunt.Restraining;
            if(clock>=dive.windowEnd || pulling && !HoldingLine(dive.handler))
            {
                dive.handler=dive.helper=0;
                Retreat(dive.direction);
                return;
            }
            float pulse=Mathf.Sin(clock*(dive.hunter==Hunter.Eel?6:3));
            dive.direction=Quaternion.AngleAxis(pulse*dt*(pulling?65:17),Vector3.up)*dive.direction;
            dive.shark+=(dive.direction*.21f+Vector3.up*(.11f*pulse))*dt;
            if(!pulling)return;
            if(dive.helper!=0 && !HoldingLine(dive.helper))dive.helper=0;
            dive.tension+=dt*(dive.helper!=0?1.85f:1)/Mathf.Max(.5f,MarineRules.Current.restraint);
            if(dive.tension<1)return;
            var owner=peers[dive.handler].Diver.Profile;
            var log=owner.Study;
            if(log.lines>0 && log.landed==0)
            {
                log.landed=1+(int)dive.hunter;
                log.towId=System.Guid.NewGuid().ToString("N");
                log.aboard=false;
                log.encounters++;log.lines--;
                log.predatorKinds|=1<<(log.landed-1);
                log.Earn(6);log.revision++;
                owner.SaveHarbor();
                Tell(dive.handler,"Captured! Swim back to your boat with the line.");
                if(dive.helper!=0 && peers.TryGetValue(dive.helper,out var other))
                {
                    other.Diver.Profile.Study.Earn(4);
                    other.Diver.Profile.SaveHarbor();
                    Tell(dive.helper,"Assisted capture   ·   +4 RP");
                }
            }
            dive.handler=dive.helper=0;
            Retreat(dive.direction);
            dive.phase=Hunt.Away;
            nextHunt=Mathf.Max(nextHunt,Time.time+30);
            nextHarbor=0;
        }
        void SecureCatch(Diver d)
        {
            var log=d.Profile.Study;
            if(log.landed==0 || log.aboard || !d.Motor.Aboard || d.Motor.VisitingDeck || d.Profile.AtHarbor)return;
            log.aboard=true;
            log.revision++;
            d.Profile.SaveHarbor();
            CombatNotice(d,"Secured   ·   K → Harbor menu → Marine lab → Predators");
            nextHarbor=0;
        }
        sealed class LiveAnimal
        {
            public int species;
            public Transform body;
            public ReefSharkVisual shark;
            public DeepPredatorVisual deep;
            public RescueLine line;
            public void Pose(int kind,Transform parent,Vector3 spot,Quaternion direction,float size,bool tow)
            {
                if(!body || species!=kind)
                {
                    Dispose();
                    species=kind;
                    body=NewPart("Research specimen",parent,Vector3.zero);
                    if(kind==1)shark=body.gameObject.AddComponent<ReefSharkVisual>();
                    else deep=body.gameObject.AddComponent<DeepPredatorVisual>();
                    if(tow)
                    {
                        var band=Haven("MarineHarness",body,Vector3.zero,kind==2?.49f:kind==1?.83f:1.15f);
                        band.localPosition=Vector3.back*.12f;
                        line=new RescueLine(body);
                    }
                }
                body.gameObject.SetActive(true);
                body.SetPositionAndRotation(spot,direction);
                body.localScale=Vector3.one*size;
                if(shark)shark.Animate(Time.time,.18f,.15f+.09f*Mathf.Sin(Time.time*3));
                else deep.Pose(kind==3,false,false,Camera.main);
            }
            public void Dispose()
            {
                line?.Dispose();line=null;
                if(body){body.gameObject.SetActive(false);Object.Destroy(body.gameObject);}
                body=null;shark=null;deep=null;
            }
        }
        readonly Dictionary<int,LiveAnimal> tows=new();
        RescueLine clipLine;
        void ClearTows()
        {
            clipLine?.Dispose();
            foreach(var copy in tows.Values)copy.Dispose();
            tows.Clear();
        }
        void PresentCapture(DiveState state)
        {
            if(state.phase is Hunt.Exhausted or Hunt.Restraining && Diving(local))
            {
                int serial=state.attempt;
                var rig=local.Interaction;
                string timer=Mathf.CeilToInt(Mathf.Max(0,state.windowEnd-OceanRenderer.Active.WaveTime))+" s";
                bool clipped=state.handler==MyBerth || state.helper==MyBerth;
                rig.MarineHint=clipped?$"Stay close   ·   Securing {Mathf.Min(100,(int)(state.tension*100))}%":
                    !local.Inventory.NetEquipped?"Exhausted   ·   Equip your net   ·   "+timer:
                    ReachesRescue(local,state.shark,4.5f)?(state.handler==0?"[E] Attach line   ·   ":"[E] Help secure   ·   ")+timer:
                    "Exhausted   ·   Face the predator within 4 m   ·   "+timer;
                rig.MarineAction=clipped?null:()=>Order(25,serial);
                if(clipped)
                {
                    clipLine??=new RescueLine(transform);
                    clipLine.Moor(local.Profile.Boat,state.shark,local.Body.position+Vector3.up);
                }
                else clipLine?.Hide();
            }
            else clipLine?.Hide();
            foreach(var pair in tows)
                if(!berths.TryGetValue(pair.Key,out var b) || b.book.Lab.landed==0 || b.dock!=0)
                    pair.Value.Dispose();
            foreach(var pair in berths)
            {
                var b=pair.Value;
                int kind=b.book.Lab.landed;
                if(kind==0 || b.dock!=0)continue;
                var person=b.id==MyBerth?local:avatars.GetValueOrDefault(b.id);
                if(person==null)continue;
                var boat=person.Profile.Boat;
                if(!boat)continue;
                bool tied=b.book.Lab.aboard;
                var t=tied?boat.transform:person.Body;
                var eye=tied?t.position-t.forward*(boat.SternLength*t.lossyScale.z+1):t.position+Vector3.up;
                var point=eye-t.forward*3.4f;
                point.y=Mathf.Min(point.y,WaterHeightSampler.Sample(point).height-1.35f);
                point=DeepWater.FreeWater(point,1);
                if(!tows.TryGetValue(b.id,out var animal))tows[b.id]=animal=new LiveAnimal();
                if(animal.body && (point-animal.body.position).sqrMagnitude<100)
                    point=Vector3.Lerp(animal.body.position,point,1-Mathf.Exp(-Time.deltaTime*3));
                animal.Pose(kind,transform,point,Quaternion.LookRotation(t.forward),1,true);
                animal.line.Moor(boat,point+Vector3.up*.53f,eye);
            }
        }
    }
}
