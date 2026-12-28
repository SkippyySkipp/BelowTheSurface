using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            internal bool Walking { get; private set; }
            internal readonly int design;
            readonly Transform[] hinges=new Transform[2],stands=new Transform[4],signs=new Transform[3];
            Transform indicator;
            Vector3 skyScale;
            Vector3 stepPoint;
            float turnHead,dip,doors,footPhase,walkingSpeed,lever;
            internal bool deskOpen;
            int leases=-1,seenVersion,oldPhase,oldTrip,oldFold,oldFailures;
            readonly Transform[] coralTrays=new Transform[2],dispatches=new Transform[2];
            Transform rainVessel,relayFlag;
            int civicFrame=-1;
            Transform ferryBoard,ferryPawn,ferryStop,ferryPennant;

            // A pull-out pilot chart on the two bow rams. The skiff tracks
            // the actual launch, the iron shoe marks the next blocked lane
            // and the flag travels with the people on the return journey.
            void ReadLaunch(PackRun r,float dt)
            {
                if(!r.Rowing && !r.AtQuay)
                {
                    if(ferryBoard && ferryBoard.gameObject.activeSelf)ferryBoard.gameObject.SetActive(false);
                    return;
                }
                if(!ferryBoard)
                {
                    ferryBoard=NewPart("Launch chart",crown,new Vector3(0,.033f,4.597f));
                    for(int side=-1;side<=1;side+=2)
                    {
                        var ram=Fit("TrestleRam",ferryBoard,new Vector3(side*.362f,-.121f,-1.156f));
                        ram.localRotation=Quaternion.Euler(90,0,0);
                        ram.localScale=new Vector3(.548f,.927f,.548f);
                    }
                    Fit("DovecoteChart",ferryBoard,Vector3.zero).localScale=new Vector3(2.52f,.882f,2.52f);
                    ferryPawn=Fit("WayfarerSkiff",ferryBoard,Vector3.zero,.281f);
                    ferryStop=Fit("TrestleFoot",ferryBoard,Vector3.zero,.247f);
                    ferryPennant=Fit("FulmarFlag",ferryBoard,Vector3.zero,.51f,88);
                    dt=0;
                }
                if(!ferryBoard.gameObject.activeSelf){ferryBoard.gameObject.SetActive(true);dt=0;}
                Vector3 Cell(int lane,int row)=>new Vector3((lane-1)*.398f,.015f,(row-1.5f)*.37f);
                float ease=dt>0?1-Mathf.Exp(-dt*10):1;
                ferryPawn.localPosition=Vector3.Lerp(ferryPawn.localPosition,Cell(r.boatLane,r.FerryRow),ease);
                ferryPawn.localRotation=Quaternion.Euler(0,r.boatReach<3?180:0,0);
                ferryPennant.localPosition=r.boatReach<3?Cell(r.FerryDock,3):ferryPawn.localPosition+Vector3.up*.05f;
                ferryStop.gameObject.SetActive(r.Rowing);
                if(r.Rowing)ferryStop.localPosition=Cell(r.FerryBlock,r.FerryNext)+Vector3.up*.055f;
            }

            // The camera's feet are always in deck space, so a whole stride
            // and the load shifting beneath the stalls cannot leave it behind.
            void BuildPromenade(PackRun r)
            {
                if(horizon)skyScale=horizon.localScale;
                ReadChanges(r);
                for(int i=0;i<2;i++)
                {
                    var post=hinges[i]=NewPart("Fore gate",crown,new Vector3(i==0?-.693f:.693f,0,3.568f));
                    Fit("TrestleLeaf",post,Vector3.zero,1,i==0?0:180);
                }
                Fit("TrestleBinnacle",crown,new Vector3(0,0,-.53f));
                var hand=NewPart("Span selector",crown,new Vector3(0,.645f,-.53f));
                Fit("TrestleHand",hand,Vector3.zero);
                indicator=hand;
                lever=1-r.third;
                Fit("TrestleBellhouse",crown,new Vector3(.887f,0,3.047f),.95f,-18);
                // The barrel and mast stay on the articulated market frame.
                Fit("TrestleRam",market,new Vector3(-.83f,.5f,.128f),.354f);
                Fit("TrestleFoot",market,new Vector3(-.83f,.278f,.128f),.419f);
                Fit("TrestleHand",market,new Vector3(-.83f,.666f,.128f),1.18f,90);
                // Two places on the existing fourth counter. They remain
                // inside the stall's footprint, clear of the promenade.
                for(int i=0;i<2;i++)
                {
                    float x=i==0?-.293f:.293f;
                    var tray=coralTrays[i]=NewPart("Nursery tray",stands[3],new Vector3(x,.717f,-.268f));
                    Fit("FulmarFragile",tray,Vector3.up*.079f,.935f,27*i);
                    var letter=dispatches[i]=NewPart("Mail satchel",stands[3],new Vector3(x,.719f,-.262f));
                    Fit("DovecoteChart",letter,Vector3.zero,.463f,87);
                    Fit("FulmarFlag",letter,Vector3.up*.013f,.641f,-54);
                }
                // The fitted workshop travels aft, opposite the movable ballast.
                rainVessel=NewPart("Nursery reservoir",market,new Vector3(-1.138f,0,-2.697f));
                Fit("DovecoteSeeds",rainVessel,Vector3.zero,2.16f);
                TintStudy(Fit("NacreFan",rainVessel,Vector3.up*.648f,.765f,38),33);
                relayFlag=Fit("FulmarFlag",market,new Vector3(-1.138f,0,-2.697f),1.68f,-26);
                ReadWorkshop(r);
                ReadLeases(r);
            }

            void ReadWorkshop(PackRun r)
            {
                if(civicFrame==r.version)return;
                civicFrame=r.version;
                int project=r.Council?r.choice-1:r.Parcel;
                for(int i=0;i<2;i++)
                {
                    bool tended=r.Council || i<r.SafeSteps;
                    float size=tended?.678f:r.Loaded && i==r.SafeSteps?.562f:.273f;
                    coralTrays[i].localScale=dispatches[i].localScale=Vector3.one*size;
                    coralTrays[i].gameObject.SetActive(project==1);
                    dispatches[i].gameObject.SetActive(project==2);
                }
                rainVessel.gameObject.SetActive(r.Workshop==1);
                relayFlag.gameObject.SetActive(r.Workshop==2);
            }

            static readonly string[] Crests={"LacewingSail","NightwatchPearl","ServiceRose","SaffronDish","TrestleLeaf","TrestleBellhouse"};
            void ReadLeases(PackRun r)
            {
                if(leases==r.charters)return;
                leases=r.charters;
                for(int j=0;j<3;j++)
                {
                    if(signs[j])RemoveWatchPart(signs[j]);
                    signs[j]=null;
                    int id=j*2+(r.Rents(j*2)?0:1);
                    if(!r.Rents(id))continue;
                    // Each occupant hangs their own emblem under the ridgepole.
                    var sign=NewPart("Lease",stands[j],new Vector3(0,1.103f,0));
                    signs[j]=sign;
                    var piece=Fit(Crests[id],sign,Vector3.zero);
                    var renderers=piece.GetComponentsInChildren<MeshRenderer>();
                    if(renderers.Length==0)continue;
                    var b=renderers[0].bounds;
                    foreach(var mr in renderers)b.Encapsulate(mr.bounds);
                    var size=.318f/Mathf.Max(.001f,b.size.magnitude);
                    piece.localPosition=-sign.InverseTransformPoint(b.center)*size;
                    piece.localScale=Vector3.one*size;
                }
            }
            internal void WalkDeck(bool active)
            {
                if(game!=0 || !lens || Walking==active)return;
                Walking=active;
                if(active)
                {
                    stepPoint=new Vector3(0,0,.354f);
                    turnHead=180;dip=11;footPhase=walkingSpeed=0;
                }
                lens.fieldOfView=active?61:36;
                horizon.localScale=skyScale*(Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Tan(18*Mathf.Deg2Rad));
            }
            // The guard rail, stalls, bell, pilot house, telegraph and moving
            // ballast are all solid to the visitor. Slide along edges in small steps.
            bool Walkable(Vector3 p)
            {
                if(p.x*p.x/6.05f+p.z*p.z/12.04f>=1 || p.z<-.83f)return false;
                if((p-new Vector3(0,0,-.53f)).sqrMagnitude<.207f ||
                    (p-new Vector3(.887f,0,3.047f)).sqrMagnitude<.119f ||
                    (p-new Vector3(-.83f,0,.128f)).sqrMagnitude<.223f)return false;
                foreach(var stall in stands)
                {
                    var diff=Quaternion.Inverse(stall.localRotation)*(p-stall.localPosition);
                    // Include the full lateral travel of the sprung frame.
                    if(Mathf.Abs(diff.x)<.963f && Mathf.Abs(diff.z)<.733f)return false;
                }
                return true;
            }
            internal void MoveOnDeck(Vector2 move,float yaw,float pitch,float dt)
            {
                if(!Walking)return;
                turnHead=Mathf.Repeat(turnHead+yaw,360);
                dip=Mathf.Clamp(dip+pitch,-54,64);
                dt=Mathf.Clamp(dt,0,.1f);
                var stride=Quaternion.Euler(0,turnHead,0)*new Vector3(move.x,0,move.y);
                stride=Vector3.ClampMagnitude(stride,1)*(.943f*dt);
                int parts=Mathf.Max(1,Mathf.CeilToInt(stride.magnitude/.035f));
                var prev=stepPoint;
                for(int i=0;i<parts;i++)
                {
                    var x=stepPoint+Vector3.right*(stride.x/parts);
                    if(Walkable(x))stepPoint=x;
                    var z=stepPoint+Vector3.forward*(stride.z/parts);
                    if(Walkable(z))stepPoint=z;
                }
                float distance=Vector3.Distance(prev,stepPoint);
                footPhase=Mathf.Repeat(footPhase+distance*12,Mathf.PI*2);
                walkingSpeed=Mathf.MoveTowards(walkingSpeed,distance>.0001f?1:0,dt*8);
            }
            internal void ReadWalk(float dt)
            {
                if(game!=0 || !Application.isFocused || Keyboard.current is not Keyboard k)return;
                if(k.oKey.wasPressedThisFrame)WalkDeck(!Walking);
                if(!Walking)return;
                var mouse=Mouse.current;
                Vector2 delta=mouse!=null && mouse.rightButton.isPressed?mouse.delta.ReadValue()*.162f:Vector2.zero;
                var input=new Vector2(k.dKey.ReadValue()-k.aKey.ReadValue(),k.wKey.ReadValue()-k.sKey.ReadValue());
                MoveOnDeck(input,delta.x+(k.rightArrowKey.ReadValue()-k.leftArrowKey.ReadValue())*dt*112,
                    -delta.y+(k.downArrowKey.ReadValue()-k.upArrowKey.ReadValue())*dt*72,dt);
            }
            internal bool AtStation(PackRun r,int command)
            {
                if(OnLiner)return CloseToBeam(command);
                if(InAisle)return RailReach(r,command);
                if(Touring)return ParkReach(r,command);
                if(WalkingCity)return CityReach(r,command);
                if(Piloting && command==3 && !r.done && r.phase==0)return OverLake(r);
                if(Swimming && !Reading && !r.done && command==(r.Nature==0?3:4))return InReach(r);
                if(!Walking || r.done)return true;
                if(r.phase>0)return stepPoint.z>2.11f;
                if(r.Council)return command==4 || (stepPoint-new Vector3(0,0,-.53f)).sqrMagnitude<1.26f;
                if(command==4)return r.Parcel==0?(stepPoint-new Vector3(0,0,-.53f)).sqrMagnitude<1.26f:
                    stepPoint.z>.58f && stepPoint.z<2.61f;
                return command switch
                {
                    0=>(stepPoint-new Vector3(-.83f,0,.128f)).sqrMagnitude<1.19f,
                    1=>stepPoint.z>.58f && stepPoint.z<2.61f,
                    2 or 3=>(stepPoint-new Vector3(0,0,-.53f)).sqrMagnitude<1.26f,
                    _=>false
                };
            }
            internal string Wayfinding(PackRun r)
            {
                if(!Walking)return "O   Walk deck";
                if(r.done)return "O   Overview";
                if(r.Rowing && AtStation(r,4))return r.Guide();
                if(r.phase!=0)return AtStation(r,4)?"Bow gate   ·   O overview":"Walk forward to the bell by the bow gate";
                if(r.Council)return AtStation(r,0)?r.Guide():"Return to the telegraph to vote or leave the council.";
                if(r.Parcel!=0 && r.SafeSteps<2)return r.Loaded?"Return to the telegraph for the next step.":r.Guide();
                if(AtStation(r,2))return "Telegraph   ·   Ballast to port   ·   Canvas by the stalls";
                return AtStation(r,1)?"Canvas   ·   Telegraph aft":"Walk aft for the telegraph and ballast";
            }
            void ReadChanges(PackRun r)
            {
                if(seenVersion==r.version)return;
                if(seenVersion==r.version-1 && seenVersion>0)
                {
                    // The local desk supplies its own foley. Avoid playing the
                    // waterborne rig a second time while at the controls.
                    if(lens || !deskOpen)
                    {
                        string effect=r.misses>oldFailures?"KeelKnock":r.phase==2 && oldPhase==1?"Bell":
                            r.phase==1 || r.leg>oldTrip?"LiftRatchet":r.second!=oldFold?"ReelSteel":"Click";
                        BelowTheSurface.Player.DiveAudio.Play(effect,.23f,lens?null:space.position);
                    }
                }
                seenVersion=r.version;oldPhase=r.phase;oldTrip=r.leg;oldFold=r.second;oldFailures=r.misses;
            }
            void Promenade(PackRun r,float dt)
            {
                ReadChanges(r);
                ReadLeases(r);
                ReadWorkshop(r);
                ReadLaunch(r,dt);
                lever=Mathf.MoveTowards(lever,1-r.third,dt*4.87f);
                indicator.localRotation=Quaternion.Euler(0,0,lever*45);
                doors=Mathf.MoveTowards(doors,r.phase==2 || r.done || r.Rowing || r.AtQuay?1:0,dt*.861f);
                for(int i=0;i<2;i++)hinges[i].localRotation=Quaternion.Euler(0,(i==0?-1:1)*Mathf.SmoothStep(0,97,doors),0);
                if(!Walking)return;
                lens.transform.localPosition=crown.localPosition+crown.localRotation*
                    (stepPoint+Vector3.up*(.873f+.008f*walkingSpeed*Mathf.Sin(footPhase)));
                lens.transform.localRotation=crown.localRotation*Quaternion.Euler(dip,turnHead,0);
            }
        }
    }
}
