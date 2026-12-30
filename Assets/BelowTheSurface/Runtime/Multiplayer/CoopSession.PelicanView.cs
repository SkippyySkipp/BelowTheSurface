using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        Transform pressureRoot,screw,topSeal,leftPlane,rightPlane,trim,depthNeedle;
        Transform chargeNeedle,speedNeedle,planeNeedle,stateNeedle,throttleGrip,trimGrip;
        float helmTime,spindle,oldHull;
        bool InPelican=>capsule?.Seat(MyBerth)>=0;
        // The interior follows the actual Pelican shell and glass hemisphere in
        // ArtSource/Haven/pelican.py, not its much wider collision spheres.
        internal static readonly Vector4 PelicanAirShape=new(1,.396f,1.529f,1.47f);
        internal static readonly Vector4 PelicanAirTail=new(-1.866f,-1.38f,1.32f,.24f);
        internal static bool PelicanAirLocal(Vector3 p)
        {
            var shape=PelicanAirShape;var tail=PelicanAirTail;
            if(p.z>=shape.y)return (p-Vector3.forward*shape.y).sqrMagnitude<shape.z*shape.z;
            if(p.z<tail.x)return false;
            float radius=Mathf.Lerp(tail.z,shape.w,Mathf.InverseLerp(tail.x,tail.y,p.z));
            radius=Mathf.Lerp(radius,shape.z,Mathf.InverseLerp(tail.w,shape.y,p.z));
            return p.x*p.x+p.y*p.y<radius*radius;
        }
        static void PublishPelicanAir(Transform craft)
        {
            if(!craft){Shader.SetGlobalVector("_BTS_PelicanAir",Vector4.zero);return;}
            Shader.SetGlobalMatrix("_BTS_ToPelican",craft.worldToLocalMatrix);
            Shader.SetGlobalVector("_BTS_PelicanTail",PelicanAirTail);
            Shader.SetGlobalVector("_BTS_PelicanAir",PelicanAirShape);
        }
        void HidePressure()
        {
            PublishPelicanAir(null);
            if(pressureRoot)RemoveWatchPart(pressureRoot);
            pressureRoot=null;
            chargeNeedle=speedNeedle=planeNeedle=stateNeedle=throttleGrip=trimGrip=null;
            screw=topSeal=leftPlane=rightPlane=trim=depthNeedle=null;
            if(local?.Motor && local.Motor.Pressurized)
            {
                local.Motor.Pressurized=false;
                local.Motor.ReleaseRaft();
            }
        }
        void PressureInput(int action,int number=0,float thrust=0,float turn=0,float down=0)
        {
            var command=new CoopInput{type="pelican",revision=capsule?.serial??pressureNumber,slot=action,specimen=number,
                x=turn,z=thrust,vertical=down};
            if(school.Replica)Send(command);
            else if(peers.TryGetValue(MyBerth,out var p))PressureOrder(MyBerth,p,command);
            if(ledgerOpen && action!=2)CloseLedger();
        }
        void LaunchPressure(Pelican c)
        {
            var root=pressureRoot=NewPart("Pelican bathyscaphe",transform,Vector3.zero);
            root.SetPositionAndRotation(c.center,c.Spin);
            FoundryPart("PelicanShell",root,Vector3.zero);
            FoundryPart("PelicanHelm",root,Vector3.forward*1.269f);
            var visor=FoundryPart("PelicanGlass",root,Vector3.forward*.396f);
            if(!glass)glass=new Material(Resources.Load<Shader>("Haven/Glazing"));
            void Glaze(Transform surface,int kind)
            {
                var props=new MaterialPropertyBlock();
                props.SetFloat("_DryGlass",kind);
                foreach(var window in surface.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots=window.sharedMaterials;
                    for(int i=0;i<slots.Length;i++)slots[i]=glass;
                    window.sharedMaterials=slots;
                    window.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    window.SetPropertyBlock(props);
                }
            }
            Glaze(visor,2);
            for(int i=0;i<3;i++)
                FoundryPart("PelicanChair",root,Pelican.Chair(i));
            Transform Pivot(string part,Vector3 position)
            {
                var hinge=NewPart(part,root,position);
                FoundryPart("Pelican"+part,hinge,Vector3.zero);
                return hinge;
            }
            Transform Pointer(int position)
            {
                var gauge=Pivot("Needle",new Vector3(position*.246f,-.032f*position*position,1.001f+.022f*Mathf.Abs(position)));
                float ratio=position==0?1:.09f/.155f;
                gauge.localScale=Vector3.one*ratio;
                var cover=Pivot("Pane",gauge.localPosition+Vector3.forward*(.116f*ratio));
                cover.localScale=Vector3.one*ratio;
                Glaze(cover,3);
                return gauge;
            }
            chargeNeedle=Pointer(-2);
            speedNeedle=Pointer(-1);
            depthNeedle=Pointer(0);
            planeNeedle=Pointer(1);
            stateNeedle=Pointer(2);
            throttleGrip=Pivot("Lever",new Vector3(-.58f,-.385f,1.046f));
            trimGrip=Pivot("Lever",new Vector3(.58f,-.385f,1.046f));
            leftPlane=Pivot("Plane",new Vector3(-1.486f,0,-1.33f));
            rightPlane=Pivot("Plane",new Vector3(1.486f,0,-1.33f));
            trim=Pivot("Plane",new Vector3(0,.476f,-3.047f));
            screw=Pivot("Screw",new Vector3(0,0,-4.154f));
            topSeal=Pivot("Hatch",new Vector3(.65f,2.12f,-1.338f));
            var lamp=NewPart("Reading light",root,new Vector3(0,1.029f,-.464f)).gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.color=new Color(1,.664f,.359f);lamp.range=2.28f;lamp.intensity=.87f;
            lamp.shadows=LightShadows.None;
            oldHull=c.integrity;
        }
        // Sealed instruments. The readings and levers follow
        // authoritative travel on every client, including a spectator.
        static void Indicate(Transform pointer,float fraction)
        {
            float angle=135-270*Mathf.Clamp01(fraction);
            pointer.localRotation=Quaternion.Euler(0,0,angle);
        }
        void PosePanel(Pelican c)
        {
            float drive=c.speed/6.4f;
            float down=c.vertical/2.98f;
            Indicate(chargeNeedle,c.battery*.01f);
            Indicate(speedNeedle,(drive+.44f)/1.44f);
            Indicate(depthNeedle,c.depth/Pelican.Rating);
            Indicate(planeNeedle,.5f+.5f*down);
            Indicate(stateNeedle,c.integrity*.01f);
            throttleGrip.localRotation=Quaternion.Euler(18*drive,0,-.156f*c.rate);
            trimGrip.localRotation=Quaternion.Euler(16*down,0,-.156f*c.rate);
        }
        void RenderPressure()
        {
            var c=capsule;
            bool stale=school.Replica && Time.unscaledTime-receivedPressure>4;
            if(c==null || stale || Race || local==null)
            {
                if(stale)capsule=null;
                if(pressureRoot || placedPressureCrew || local?.Motor && local.Motor.Pressurized)
                {
                    if(school.Replica || placedPressureCrew)RidePressure(null,true);
                    HidePressure();
                }
                return;
            }
            if(c.Seat(MyBerth)<0 && (local.Body.position-c.center).sqrMagnitude>124*124)
            {
                if(pressureRoot)HidePressure();
                if(school.Replica)RidePressure(c,true);
                return;
            }
            if(!pressureRoot)LaunchPressure(c);
            float k=school.Replica?1-Mathf.Exp(-20*Time.deltaTime):1;
            pressureRoot.SetPositionAndRotation(Vector3.Lerp(pressureRoot.position,c.center,k),Quaternion.Slerp(pressureRoot.rotation,c.Spin,k));
            PublishPelicanAir(pressureRoot);
            if(c.integrity<oldHull)DiveAudio.Play("HullStress",.43f,c.center);
            oldHull=c.integrity;
            spindle=Mathf.Repeat(spindle+c.speed*176*Time.deltaTime,360);
            PosePanel(c);
            screw.localRotation=Quaternion.Euler(0,0,spindle);
            topSeal.localRotation=Quaternion.Euler(0,0,-109*Mathf.SmoothStep(0,1,c.hatch));
            leftPlane.localRotation=Quaternion.Euler(c.vertical*8,0,180);
            rightPlane.localRotation=Quaternion.Euler(c.vertical*8,0,0);
            trim.localRotation=Quaternion.Euler(0,-c.rate*.68f,90);
            if(school.Replica)RidePressure(c,true);
            if(c.pilot!=MyBerth || Time.unscaledTime<helmTime)return;
            helmTime=Time.unscaledTime+.089f;
            var keys=Keyboard.current;
            bool ready=keys!=null && Application.isFocused && !local.Motor.MenuOpen && !ledgerOpen &&
                !local.Inventory.IsOpen && !panel && stage==null;
            PressureInput(2,0,ready?keys.wKey.ReadValue()-keys.sKey.ReadValue():0,
                ready?keys.dKey.ReadValue()-keys.aKey.ReadValue():0,
                ready?keys.leftCtrlKey.ReadValue()-keys.spaceKey.ReadValue():0);
        }
        static string SeaRole(int seat)=>seat==0?"Helm":seat==1?"Observation":"Navigation";
        string PressureHint()
        {
            var c=capsule;
            if(c==null || local==null || !local.Profile.Boat || !pressureRoot)return null;
            int seat=c.Seat(MyBerth);
            if(seat<0)return (local.Body.position-c.Lock).sqrMagnitude<28?"[M] Pelican   ·   Board at top hatch":null;
            if(c.tow || c.Fault)return "Reserve ballast   ·   Surface recovery tether engaged";
            if(c.cycling!=0)return "Lock cycling   ·   Hold position";
            if(Time.time<noticeUntil && !string.IsNullOrEmpty(telegram))return telegram;
            string door=SafeLock(c,local,out _)?"Exit clear":"Locked";
            var point=c.mark==default?BerthPoint(local.Profile.Boat):c.mark;
            return $"{SeaRole(seat)}   {c.yaw:000}°    {c.depth:0.0} / 48 m    {c.battery:0}% cell    {c.integrity:0}% hull    {c.Count}/3    {door}    [M]    "+
                (c.mark==default?"Dock  ":"Fix  ")+Bearing(local.Motor.View,point);
        }
    }
}
