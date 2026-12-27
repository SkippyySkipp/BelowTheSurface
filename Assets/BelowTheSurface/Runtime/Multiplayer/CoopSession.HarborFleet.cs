using System;
using System.Collections.Generic;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Serializable] sealed class Launch
        {
            public int id;
            public float yaw,depth;
            public Vector3 point;
            [NonSerialized] internal float throttle,rudder,dive,heartbeat,speed,send;
        }
        readonly Dictionary<int,Launch> launches=new();
        readonly Dictionary<BoatPrefab,(int tier,Transform crest)> prows=new();
        bool piloting;
        Camera helmCamera;
        RenderTexture monitor;
        float controlTime;
        VisualElement screen;
        Label instruments;

        void SetProw(BoatPrefab boat,bool show)
        {
            if(prows.TryGetValue(boat,out var old))
            {
                if(show && old.tier==boat.HullTier && old.crest)return;
                if(old.crest)Destroy(old.crest.gameObject);
                prows.Remove(boat);
            }
            if(!show)return;
            float bow=boat.HasWorkDeck?boat.BowLength:2.56f;
            var crest=Haven("Cup",boat.transform,new Vector3(0,boat.HasWorkDeck?.39f:.22f,bow),.58f);
            crest.localRotation=Quaternion.identity;
            prows.Add(boat,(boat.HullTier,crest));
        }
        static Vector3 Dock(Berth card)=>card.World(new Vector3(Mathf.Max(16.8f,(card.book?.Plan.width??7)+5.4f),-1.32f,-6.5f));
        void ToggleLaunch(Berth b,bool launch)
        {
            b.pilot=launch;
            if(launch)launches[b.id]=new Launch{id=b.id,point=Dock(b),yaw=b.heading+110,heartbeat=Time.unscaledTime};
            else launches.Remove(b.id);
            nextHarbor=0;
        }
        void DriveLaunch(int id,Berth b,CoopInput input)
        {
            if(!b.pilot || !launches.TryGetValue(id,out var l) ||
                !float.IsFinite(input.x+input.z+input.vertical))return;
            if(input.releaseCarry){ToggleLaunch(b,false);return;}
            l.rudder=Mathf.Clamp(input.x,-1,1);
            l.throttle=Mathf.Clamp(input.z,-1,1);
            l.dive=b.book.vessel==5?Mathf.Clamp(input.vertical,-1,1):0;
            l.heartbeat=Time.unscaledTime;
        }
        void TickLaunches()
        {
            foreach(var pair in peers)
            {
                var p=pair.Value;
                var b=p.Harbor.card;
                if(!b.pilot || !launches.TryGetValue(pair.Key,out var l))continue;
                float quiet=Time.unscaledTime-l.heartbeat;
                if(quiet>6 || p.Diver.Health.IsDead || p.Diver.Motor.IsSwimming ||
                    !OnShore(b,p.Diver.Body.position))
                {ToggleLaunch(b,false);continue;}
                float dt=Mathf.Min(Time.deltaTime,.1f);
                l.yaw=Mathf.Repeat(l.yaw+(quiet>.5f?0:l.rudder)*47*dt,360);
                float top=b.book.vessel switch{1=>8.8f,2=>6.2f,3=>7,4=>5.7f,_=>5.2f};
                l.speed=Mathf.MoveTowards(l.speed,quiet>.5f?0:top*Mathf.Max(-.5f,l.throttle),3.5f*dt);
                var heading=Quaternion.Euler(0,l.yaw,0)*Vector3.forward;
                var q=l.point+heading*(l.speed*dt);
                var sea=OceanRenderer.Active;
                float floor=Seafloor.Height(q);
                float limit=Mathf.Clamp(sea.Settings.waterLevel-floor-2.3f,0,36);
                l.depth=Mathf.Clamp(l.depth+(quiet>.5f?0:l.dive)*3*dt,0,limit);
                q.y=sea.Settings.waterLevel-l.depth;
                var check=q+heading*(l.speed>=0?3:-3);
                if((q-b.coast).sqrMagnitude>108*108 || Seafloor.Height(check)>q.y-1.1f ||
                    sea.ReefAt(check,1.6f,out _) || Physics.CheckSphere(check,1.26f,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
                    l.speed=0;
                else l.point=q;
                if((l.point-b.coast).sqrMagnitude>107*107)l.point=Vector3.MoveTowards(l.point,b.coast,.2f);
                if(Time.time<l.send || !server && peers.Count<2)continue;
                l.send=Time.time+.125f;
                var msg=new CoopState{type="tender",feedback=JsonUtility.ToJson(l)};
                foreach(var viewer in peers)if(server || viewer.Value.Diver!=local)SendTo(viewer.Key,msg);
            }
        }
        void ReceiveLaunch(string json)
        {
            var l=JsonUtility.FromJson<Launch>(json);
            launches[l.id]=l;
        }
        void AnimateLaunch(Berth b,Transform ship,float t)
        {
            var l=b.pilot?launches.GetValueOrDefault(b.id):null;
            var pos=l?.point??Dock(b);
            float surface=WaterHeightSampler.Sample(pos).height;
            float depth=l?.depth??0;
            float afloat=Mathf.Clamp01(1-depth/2);
            pos.y=Mathf.Lerp(pos.y,surface-depth,afloat)+(b.book.vessel==5?.24f:-.08f);
            var turn=Quaternion.Euler(afloat*1.45f*Mathf.Sin(t),(l?.yaw??b.heading+110)+180,afloat*2.1f*Mathf.Sin(t*.63f));
            float blend=b.pilot?1-Mathf.Exp(-14*Time.deltaTime):1;
            ship.SetPositionAndRotation(Vector3.Lerp(ship.position,pos,blend),Quaternion.Slerp(ship.rotation,turn,blend));
        }
        void PilotKeys(Keyboard kb,bool end)
        {
            if(!end && controlTime>Time.unscaledTime)return;
            controlTime=Time.unscaledTime+.1f;
            var input=new CoopInput{type="harbor",slot=15,releaseCarry=end};
            if(kb!=null && Application.isFocused && !end)
            {
                input.x=kb.dKey.ReadValue()-kb.aKey.ReadValue();
                input.z=kb.wKey.ReadValue()-kb.sKey.ReadValue();
                input.vertical=kb.leftCtrlKey.ReadValue()-kb.spaceKey.ReadValue();
            }
            if(!school.Replica && peers.TryGetValue(MyBerth,out var peer))HarborOrder(MyBerth,peer,input);
            else Send(input);
        }
        void DisplayHelm()
        {
            var b=OwnBerth;
            if(b==null || !b.pilot || !homesArt.TryGetValue(b.id,out var a) || !a.ship || local.Health.IsDead)
            {
                if(piloting)ReleaseHelm();
                return;
            }
            if(!piloting)
            {
                if(ledger==null || !Camera.main)return;
                piloting=true;
                local.Motor.SetMenuOpen(true);
                local.Inventory.MenuOpen=true;
                local.Interaction.enabled=false;
                helmCamera=NewPart("Launch camera",transform,Vector3.zero).gameObject.AddComponent<Camera>();
                helmCamera.CopyFrom(Camera.main);
                helmCamera.fieldOfView=58;
                helmCamera.farClipPlane=380;
                monitor=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
                monitor.Create();
                helmCamera.targetTexture=monitor;
                helmCamera.enabled=true;
                ledger.style.display=DisplayStyle.Flex;
                ledger.Q("harbor").style.display=DisplayStyle.None;
                screen=new VisualElement();
                screen.AddToClassList("stations");
                screen.style.backgroundColor=new Color(.02f,.07f,.11f,.96f);
                screen.Add(new Image{image=monitor,scaleMode=ScaleMode.ScaleToFit,style={width=1112,height=626}});
                instruments=new Label();
                instruments.style.color=new Color(1,.81f,.51f);
                instruments.style.fontSize=18;
                instruments.style.marginTop=12;
                screen.Add(instruments);
                ledger.Add(screen);
            }
            var ship=a.ship;
            var focus=ship.position+Vector3.up*(b.book.vessel==2?2.8f:1.1f);
            var desired=ship.position+ship.forward*9+Vector3.up*5.7f+ship.right*5.5f;
            if(Physics.Linecast(focus,desired,out var hit,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
            {
                desired=ship.position+ship.right*8+Vector3.up*5.8f;
                if(Physics.Linecast(focus,desired,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
                    desired=ship.position+Vector3.up*11+ship.forward*2.2f;
            }
            helmCamera.transform.position=desired;
            helmCamera.transform.LookAt(focus);
            float depth=Mathf.Max(0,local.Profile.SeaLevel-ship.position.y);
            helmCamera.backgroundColor=Color.Lerp(Camera.main.backgroundColor,new Color(.015f,.12f,.2f),Mathf.Clamp01(depth*.15f));
            int distance=Mathf.RoundToInt(Vector3.Distance(ship.position,b.coast));
            instruments.text=$"WASD   Steer      {(b.book.vessel==5?"Ctrl / Space   Dive / rise      ":"")}{distance} / 108 m     {depth:0} m deep      K   Recall";
        }
        void ReleaseHelm()
        {
            if(!piloting)return;
            piloting=false;
            if(helmCamera)Destroy(helmCamera.gameObject);
            if(monitor){monitor.Release();Destroy(monitor);}
            screen?.RemoveFromHierarchy();
            if(ledger!=null){ledger.Q("harbor").style.display=DisplayStyle.Flex;ledger.style.display=DisplayStyle.None;}
            if(!panel && local?.Motor)
            {
                local.Inventory.MenuOpen=false;
                local.Motor.SetMenuOpen(false);
                local.Interaction.enabled=true;
            }
        }
    }
}
