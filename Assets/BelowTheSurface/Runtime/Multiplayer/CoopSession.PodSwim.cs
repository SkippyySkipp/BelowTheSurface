using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // The shared choices are the migration. Each diver can steer their
        // own view of the animal without steering someone else's camera.
        internal sealed partial class PackVista
        {
            Transform swimRing;
            readonly Transform[] foregroundReef=new Transform[5];
            Vector2 position,stroke;
            int swimmer=-1;
            float heading,bank;
            internal bool Swimming { get; private set; }

            internal void Swim(PackRun run,bool active)
            {
                if(game!=1)return;
                Swimming=active && !Reading && !run.done;
                swimmer=-1;
                spin=0;
                if(swimRing)swimRing.gameObject.SetActive(false);
                // The cuttlefish uses a close lens in the field guide. Here it
                // has to clear the iron opening, even with its fins spread.
                players[0].localScale=Vector3.one*(Swimming?1.372f:1.941f);
                foreach(var fan in foregroundReef)if(fan)fan.gameObject.SetActive(!Swimming);
                if(Swimming)StartLeg(run);
            }
            void StartLeg(PackRun run)
            {
                dart=-1;
                swimmer=run.Nature;
                position=new Vector2(0,swimmer==1?-2.34f:-1.88f);
                stroke=Vector2.zero;
                heading=bank=0;
            }
            static Vector2 Lane(PackRun r)=>r.CalfOffer?new Vector2(0,.16f):r.Nature switch
            {
                0=>new Vector2(r.second==0?-2.236f:(r.second-1)*1.67f,.621f),
                1=>new Vector2((r.Good-1)*1.824f,-.47f),
                2 when r.TrackingCalf=>new Vector2((r.CalfTarget-1)*1.742f,r.calfLeg switch
                    {1 or 4=>.39f,2=>1.38f,_=>-.72f}),
                _=>new Vector2((r.Good-1)*1.742f,1.25f)
            };
            static bool Located(PackRun r)=>r.Nature==0 || r.phase==1 || r.CalfOffer;
            internal bool InReach(PackRun r)=>Swimming && !Reading && !r.done && swimmer==r.Nature &&
                Located(r) && (position-Lane(r)).sqrMagnitude<=.49f;
            internal string Guidance(PackRun r)
            {
                if(r.done)return "";
                if(r.TrackingCalf && (r.phase==0 || InReach(r)))return r.Guide();
                if(r.CalfOffer && InReach(r))return "Call the pod or find the lost calf";
                if(!Located(r))return r.Nature==1?"Sweep for life below the sand":"Call across the reef";
                if(InReach(r))return r.Nature switch
                {
                    0=>"In reach   ·   Match "+PackRun.Plate[r.Good]+" and slip past",
                    1=>"In reach   ·   Choose "+PackRun.Water[r.Good]+" and dig",
                    _=>"In reach   ·   Match the echo and reply"
                };
                Vector2 d=Lane(r)-position;
                bool side=Mathf.Abs(d.x)>.45f;
                string z=Mathf.Abs(d.y)<.45f?"":d.y>0?"forward":"back";
                string x=side?d.x>0?"right":"left":"";
                return "Swim "+z+(side && z.Length>0?" and ":"")+x+" to the light";
            }

            internal void ReadPod(PackRun run,float dt)
            {
                if(game!=1 || Reading)return;
                var keys=Application.isFocused?Keyboard.current:null;
                if(keys?.oKey.wasPressedThisFrame==true)Swim(run,!Swimming);
                if(!Swimming)return;
                Vector2 axis=Vector2.zero;
                if(keys!=null)
                {
                    axis.x=(keys.dKey.isPressed || keys.rightArrowKey.isPressed?1:0)-(keys.aKey.isPressed || keys.leftArrowKey.isPressed?1:0);
                    axis.y=(keys.wKey.isPressed || keys.upArrowKey.isPressed?1:0)-(keys.sKey.isPressed || keys.downArrowKey.isPressed?1:0);
                }
                Paddle(run,axis,dt);
            }
            internal void Paddle(PackRun r,Vector2 axis,float dt)
            {
                if(!Swimming || Reading)return;
                if(r.done){Swim(r,false);return;}
                if(swimmer!=r.Nature)StartLeg(r);
                dt=Mathf.Clamp(dt,0,.1f);
                // A cuttlefish can brake sharply. A whale banks into a turn
                // and carries more momentum. The ray hugs the sand.
                float speed=swimmer==0?2.39f:swimmer==1?1.69f:1.85f;
                float thrust=swimmer==0?9.1f:swimmer==1?6.61f:4.78f;
                stroke=Vector2.MoveTowards(stroke,Vector2.ClampMagnitude(axis,1)*speed,thrust*dt);
                var wish=position+stroke*dt;
                position=new Vector2(Mathf.Clamp(wish.x,-2.61f,2.61f),Mathf.Clamp(wish.y,-2.44f,swimmer==0?.693f:swimmer==1?.36f:1.71f));
                if(position.x!=wish.x)stroke.x=0;
                if(position.y!=wish.y)stroke.y=0;
                float turn=stroke.sqrMagnitude>.008f?Mathf.Atan2(stroke.x,stroke.y)*Mathf.Rad2Deg:0;
                float lean=Mathf.Clamp(-Mathf.DeltaAngle(heading,turn)*.32f,-17,17);
                heading=Mathf.MoveTowardsAngle(heading,turn,(swimmer==0?305:swimmer==1?194:127)*dt);
                bank=Mathf.MoveTowards(bank,lean,74*dt);
            }

            void FollowPod(PackRun run,float t,Transform animal,out Vector3 eye,out Vector3 focus)
            {
                if(swimmer!=run.Nature)StartLeg(run);
                var target=Lane(run);
                if(!swimRing)
                {
                    swimRing=Fit("ChorusRipple",space,Vector3.zero,.61f);
                    TintStudy(swimRing,40);
                }
                swimRing.gameObject.SetActive(Located(run));
                swimRing.localPosition=new Vector3(target.x,swimmer==1?-.974f:swimmer==2?.61f:.04f,target.y+(swimmer==2?2.033f:0));
                swimRing.localRotation=Quaternion.Euler(swimmer==1?0:swimmer==2?44:79,swimmer==0 && run.second==0?17:0,0)*
                    Quaternion.Euler(0,t*16,0);
                float depth=swimmer==1?-.46f:swimmer==2?.38f:.088f;
                var body=new Vector3(position.x,depth+.061f*Mathf.Sin(t*1.639f),position.y);
                animal.localPosition=body;
                animal.localRotation=Quaternion.Euler(3.2f*Mathf.Cos(t*1.11f),heading,bank);
                if(swimmer==2)
                {
                    bool searching=run.TrackingCalf && !run.CalfLocated;
                    var close=body+new Vector3(run.calfPass==2?-1.6f:1.6f,.56f+.11f*Mathf.Sin(t*1.1f),-.862f);
                    if(searching)
                    {
                        calf.localPosition=new Vector3((run.CalfTarget-1)*1.74f+.093f*Mathf.Sin(t),.691f,4.173f);
                        calf.localRotation=Quaternion.Euler(4*Mathf.Cos(t),165+21*Mathf.Sin(t),0);
                    }
                    else
                    {
                        calf.localPosition=close;
                        calf.localRotation=Quaternion.Euler(5*Mathf.Cos(t),heading+8*Mathf.Sin(t),bank*.72f);
                    }
                }
                focus=body+Vector3.forward*(swimmer==0?.514f:.169f);
                eye=body+(swimmer==2?new Vector3(0,6.41f,-7.49f):
                    swimmer==1?new Vector3(0,5.554f,-3.68f):new Vector3(0,2.027f,-4.091f));
            }
        }
    }
}
