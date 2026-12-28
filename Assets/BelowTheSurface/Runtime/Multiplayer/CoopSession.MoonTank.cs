using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Study coordinates face the back of the tank, including the narrow east
        // and west galleries. All distances below are in the lodge's local metres.
        internal readonly struct MoonLayout
        {
            internal readonly Vector3 centre,size,arch;
            internal readonly Quaternion frame;
            internal readonly float scale;
            internal readonly int beds,place;

            internal MoonLayout(HousePlan.Tank tank,int choice)
            {
                centre=tank.Centre;
                var volume=tank.Size;
                bool side=volume.z>volume.x;
                size=side?new Vector3(volume.z,volume.y,volume.x):volume;
                frame=Quaternion.Euler(0,side?Mathf.Sign(centre.x)*90:0,0);
                beds=choice>=3?2:1;
                place=choice%3;
                float span=Mathf.Min(size.x*.15f,Mathf.Min(size.y*.392f,size.z*.347f));
                scale=Mathf.Min(1.36f,span)*(beds==1?.76f:1);
                float along=Mathf.Max(0,size.x*.445f-1.51f*scale);
                arch=new Vector3((place-1)*along,-size.y*.5f+.183f,0);
            }
            internal Vector3 Point(Vector3 local)=>centre+frame*local;
            internal bool Fits(float length)=>length>0 && length<=scale*(beds==1?1.06f:.84f);
            internal Vector3 At(int lane,float length,bool rest,int seat,float t,out Vector3 heading)
            {
                var margin=size*.5f-Vector3.one*(length*.54f+.04f);
                float beat=t*.82f+lane*2.53f;
                float angle=lane*2.39996f+t*(.287f+.026f*(lane%3));
                float sway=Mathf.Sin(beat);
                Vector3 p;
                if(rest && seat>=0)
                {
                    float sign=beds==1?0:seat==0?-1:1;
                    p=arch+scale*new Vector3(.227f*sign,.363f+.169f*seat+.021f*sway,-.303f+.327f*seat);
                    heading=new Vector3(.11f*sign,.043f*sway,-1);
                }
                else if(rest)
                {
                    // Large fish rest beside the arch at their actual exhibit scale.
                    float bank=(lane&1)==0?-1:1;
                    p=new Vector3(bank*margin.x*(.32f+.129f*((lane/2)%5)+.043f*sway),
                        margin.y*(-.42f+.086f*Mathf.Sin(angle)),-margin.z*(.65f+.13f*(lane%2)));
                    heading=new Vector3(-bank,.037f*sway,-.23f);
                }
                else
                {
                    p=new Vector3(.906f*margin.x*Mathf.Sin(angle),margin.y*(.24f+.219f*(lane%3)+.096f*sway),
                        .737f*margin.z*Mathf.Cos(angle));
                    heading=new Vector3(margin.x*Mathf.Cos(angle),margin.y*.16f*Mathf.Cos(beat),-margin.z*Mathf.Sin(angle));
                }
                heading=frame*heading;
                return Point(p);
            }
        }

        // Preserve complete property blocks (morph, crest, bubble settings, etc.)
        // without cloning or mutating any of the shared fish or window materials.
        sealed class MoonSurface
        {
            readonly Renderer surface;
            readonly MaterialPropertyBlock original=new();
            readonly bool water;
            internal MoonSurface(Renderer body,bool pane=false)
            {
                surface=body;water=pane;
                surface.GetPropertyBlock(original);
            }
            internal void Apply(bool moon,MaterialPropertyBlock work)
            {
                if(!surface)return;
                if(!moon)
                {
                    surface.SetPropertyBlock(original.isEmpty?null:original);
                    return;
                }
                surface.GetPropertyBlock(work);
                if(water)work.SetFloat("_StudyMoon",1);
                else work.SetVector("_NacreView",new Vector4(1,0,1,0));
                surface.SetPropertyBlock(work);
            }
        }
        sealed class MoonTank
        {
            sealed class Resident
            {
                internal int lane,seat=-1;
                internal bool nocturnal,rest;
                internal string name;
                internal float length;
                internal Transform body,tail;
            }
            internal readonly Island room;
            internal readonly int index;
            readonly Resident[] byLane;
            readonly List<Resident> residents=new();
            readonly List<MoonSurface> surfaces=new();
            readonly MaterialPropertyBlock work=new();
            readonly Transform shell;
            readonly MeshRenderer[] nacre;
            readonly Light lamp;
            readonly Color daylight;
            readonly float brightness;
            internal bool moon;
            internal int layout;
            int saved;
            MoonLayout pose;
            string occupied;
            internal string Board=>(moon?"Moonlight":"Daylight")+"   ·   "+occupied;
            internal string Arrangement=>(pose.beds==1?"Single arch":"Double arch")+"   ·   "+
                (pose.place==0?"Left":pose.place==1?"Centre":"Right");

            internal MoonTank(CoopSession owner,Island island,HarborLog book,int tankIndex)
            {
                room=island;index=tankIndex;
                var tank=room.plan.tanks[index];
                saved=layout=Mathf.Clamp(book.Nacre.layout,0,5);
                byLane=new Resident[room.fish.Count];
                var occupants=new Dictionary<Transform,Exhibit>();
                foreach(var e in book.tank)
                    if(e.aquarium==index+1 && NacreLog.Indoor(book,e) && room.models.TryGetValue(e.fish.exhibitId,out var model) && model.model)
                        occupants[model.model]=e;
                for(int i=0;i<room.fish.Count;i++)
                {
                    var f=room.fish[i];
                    if(f.tank!=index || !occupants.TryGetValue(f.model,out var actual))continue;
                    var kind=owner.Resolve(actual.species);
                    if(!kind || !kind.HasModel)continue;
                    var r=byLane[i]=new Resident{body=f.model,tail=f.tail,lane=f.lane,length=f.length,
                        name=kind.DisplayName,nocturnal=NacreLog.Night(kind)};
                    residents.Add(r);
                    foreach(var surface in f.model.GetComponentsInChildren<Renderer>(true))
                        surfaces.Add(new MoonSurface(surface));
                }
                bool starter=room.plan.tier==1;
                var frame=starter?room.root:room.root.Find(tank.name);
                if(frame)
                {
                    // The Dock Lodge has two Saltwater panes. Match the lagoon
                    // centre exactly, never the coral filter at the entrance.
                    for(int i=0;i<frame.childCount;i++)
                    {
                        var pane=frame.GetChild(i);
                        if(pane.name=="Saltwater" && (room.root.InverseTransformPoint(pane.position)-tank.Centre).sqrMagnitude<.0004f &&
                            pane.TryGetComponent<MeshRenderer>(out var glass))
                        {surfaces.Add(new MoonSurface(glass,true));break;}
                    }
                    lamp=frame.Find(starter?"Lagoon glow":"Reef light")?.GetComponent<Light>();
                    if(lamp){daylight=lamp.color;brightness=lamp.intensity;}
                }
                shell=FoundryPart("NacreTunnel",room.root,Vector3.zero);
                TintStudy(shell,31);
                nacre=shell.GetComponentsInChildren<MeshRenderer>(true);
                Change(true,layout);
            }
            internal void Change(bool dark,int choice)
            {
                moon=dark;layout=Mathf.Clamp(choice,0,5);
                pose=new MoonLayout(room.plan.tanks[index],layout);
                shell.localPosition=pose.Point(pose.arch);
                shell.localRotation=pose.frame*Quaternion.Euler(0,180,0);
                shell.localScale=Vector3.one*pose.scale;
                foreach(var render in nacre)
                {
                    render.GetPropertyBlock(work);
                    var tint=work.GetVector("_Petrel");
                    tint.y=dark?1:0;work.SetVector("_Petrel",tint);
                    render.SetPropertyBlock(work);
                }
                foreach(var surface in surfaces)surface.Apply(dark,work);
                if(lamp)
                {
                    lamp.color=dark?new Color(.118f,.251f,.79f):daylight;
                    lamp.intensity=dark?brightness*.37f:brightness;
                }
                occupied=residents.Count==0?"No indoor catches":"Empty arch";
                int asleep=0;
                for(int j=0;j<residents.Count;j++)
                {
                    var f=residents[(j+pose.place*residents.Count/3)%residents.Count];
                    f.rest=f.nocturnal!=moon;f.seat=-1;
                    if(!f.rest || asleep>=pose.beds || !pose.Fits(f.length))continue;
                    occupied=asleep==0?f.name:f.name+" + "+occupied;
                    f.seat=asleep++;
                }
                room.nextSwim=0;
            }
            internal void Read(Keyboard keys,int stored)
            {
                if(stored!=saved){saved=stored;Change(moon,stored);}
                if(keys==null)return;
                if(keys.leftBracketKey.wasPressedThisFrame)Change(!moon,layout);
                else if(keys.rightBracketKey.wasPressedThisFrame)Change(moon,layout/3*3+(layout+1)%3);
                else if(keys.backslashKey.wasPressedThisFrame)Change(moon,(layout+3)%6);
            }
            internal bool Swim(int i,float t)
            {
                if((uint)i>=byLane.Length || byLane[i] is not Resident fish || !fish.body)return false;
                float beat=t*(fish.rest?1.62f:5.17f)+fish.lane*2.13f;
                var target=pose.At(fish.lane,fish.length,fish.rest,fish.seat,t,out var direction);
                float ease=1-Mathf.Exp(-Time.deltaTime*2.57f);
                fish.body.localPosition=Vector3.Lerp(fish.body.localPosition,target,ease);
                var turn=Quaternion.LookRotation(direction)*Quaternion.Euler(0,(fish.rest?1.83f:5)*Mathf.Sin(beat),0);
                fish.body.localRotation=Quaternion.Slerp(fish.body.localRotation,turn,1-Mathf.Exp(-Time.deltaTime*6));
                if(fish.tail)fish.tail.localRotation=Quaternion.Euler(0,(fish.rest?5:22)*Mathf.Sin(beat),0);
                return true;
            }
            internal string Activity(Transform model)
            {
                foreach(var fish in residents)
                    if(fish.body==model)return fish.seat>=0?"   ·   Sheltering":fish.rest?"   ·   Resting":"   ·   Foraging";
                return "";
            }
            internal string Hint(Transform eye)
            {
                if(!shell || !Aimed(eye,shell.position+Vector3.up*.55f,12,.884f))return null;
                return Board+"   ·   [  Light    ]  Move    Backslash  Size    K  Studies";
            }
            internal void Release()
            {
                foreach(var surface in surfaces)surface.Apply(false,work);
                if(lamp){lamp.color=daylight;lamp.intensity=brightness;}
                RemoveWatchPart(shell);
                room.night=null;
                room.nextSwim=0;
            }
        }
        int moonSelection;
        MoonTank moonTank;
        void EndMoonTank()
        {
            moonTank?.Release();moonTank=null;
        }
        void ViewMoonTank(int index)
        {
            if(server || Race || !ledgerOpen || OwnBerth is not Berth b || b.dock!=b.id || !b.planted ||
                !homesArt.TryGetValue(b.id,out var island) || (uint)index>=island.plan.tanks.Length)return;
            if(moonTank!=null && (moonTank.room!=island || moonTank.index!=index))EndMoonTank();
            if(moonTank==null)moonTank=island.night=new MoonTank(this,island,b.book,index);
            else moonTank.Change(!moonTank.moon,moonTank.layout);
            CloseLedger();
            HarborNotice(island.plan.tanks[index].name+"   ·   "+moonTank.Board+"   ·   [  Light    ]  Move    Backslash  Size");
        }
        void UpdateMoonTank(bool visible)
        {
            if(!visible || Race || OwnBerth is not Berth b || b.id!=b.dock || b.pilot || !b.planted ||
                local==null || local.Health.IsDead || !homesArt.TryGetValue(b.id,out var island) ||
                island!=moonTank.room || !island.root || island.night!=moonTank)
            {
                EndMoonTank();return;
            }
            bool free=Application.isFocused && !ledgerOpen && !panel && stage==null && !local.Inventory.IsOpen && !local.Motor.MenuOpen;
            moonTank.Read(free?Keyboard.current:null,b.book.Nacre.layout);
        }
    }
}
