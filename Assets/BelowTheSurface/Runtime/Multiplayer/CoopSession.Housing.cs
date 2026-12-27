using System;
using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // The same writing desk faces diagonally into the entrance hall on every floor plan.
        static readonly Quaternion DeskRotation=Quaternion.Euler(0,45,0);
        // Leave the center of the glass open. The same anchor drives the
        // lectern, collision, white label and the all-tanks interaction.
        static Vector3 BookStand(HousePlan plan)
        {
            var tank=plan.tanks[0];
            return new Vector3(tank.Size.x*.5f-1.98f,plan.floor,tank.Centre.z-tank.Size.z*.5f-.93f);
        }
        static bool ResearchTable(HousePlan plan,out Vector3 table)
        {
            table=default;
            if(plan.tier<3 || plan.rooms==null)return false;
            foreach(var room in plan.rooms)
            {
                if(room.name!="Office")continue;
                table=HousePlan.Point(room.at)+new Vector3(0,.847f,.993f);
                return true;
            }
            return false;
        }
        void BuildDesk(Island a)
        {
            var stand=NewPart("Collection book",a.root,BookStand(a.plan));
            stand.localRotation=Quaternion.Euler(0,203,0);
            Block(stand,Vector3.up*.54f,new Vector3(.91f,1.08f,.562f));
            if(!server)
            {
                Haven("FishLectern",stand,Vector3.zero);
                var light=NewPart("Book light",stand,new Vector3(0,1.38f,-.131f)).gameObject.AddComponent<Light>();
                light.range=1.36f;
                light.intensity=.64f;
                light.color=new Color(1,.764f,.493f);
            }
            var at=a.plan.Desk;
            at.y=a.plan.floor;
            var desk=a.desk=NewPart("Harbor desk",a.root,at);
            desk.localRotation=DeskRotation;
            Block(desk,new Vector3(0,.47f,0),new Vector3(1.93f,.94f,.899f));
            if(server)return;
            Haven("HarborDesk",desk,Vector3.zero);
            if(!Race)a.box=new KeepsakeTray(desk);
            var seal=FoundryPart("ServicePearl",desk,new Vector3(-.53f,.553f,-.463f));
            seal.localScale=Vector3.one*.67f;
            if(a.plan.tier>=2)Haven("MarineStudy",desk,Vector3.zero);
            if(ResearchTable(a.plan,out var table))
            {
                Haven("MarineScope",a.root,table+Vector3.right*.834f);
                if(a.plan.tier>=4)Haven("MarineVials",a.root,table+Vector3.forward*.334f);
            }
            var lamp=NewPart("Reading light",desk,new Vector3(.71f,1.255f,-.131f)).gameObject.AddComponent<Light>();
            lamp.range=2.22f;
            lamp.intensity=1.53f;
            lamp.color=new Color(1,.634f,.317f);
        }

        static bool InsideHome(Berth b,Vector3 world)
        {
            return b?.book!=null && b.planted && b.dock==b.id && InLodge(b,world);
        }
        static bool InLodge(Berth b,Vector3 world)
        {
            var plan=b.book.Plan;
            var f=b.Local(world);
            float above=f.y-plan.floor;
            return Mathf.Abs(f.x)<(plan.tier==1?6.32f:plan.width) && f.z>(plan.tier==1?-5.34f:-4.74f)
                && f.z<plan.back && above>=-.36f && above<plan.upper+.95f;
        }

        static RectTransform HomeMarker(Transform root,string title,Color32? accent=null)
        {
            var panel=new GameObject(title,typeof(RectTransform),typeof(Canvas));
            var rect=(RectTransform)panel.transform;
            rect.SetParent(root,false);
            rect.sizeDelta=new Vector2(326,61);
            panel.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            // Only outdoor owner names need a plate against the bright sky.
            if(accent.HasValue)
            {
                var bg=panel.AddComponent<UnityEngine.UI.Image>();
                bg.color=new Color32(9,32,42,226);bg.raycastTarget=false;
                var edge=new GameObject("Trim",typeof(RectTransform),typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
                edge.transform.SetParent(rect,false);
                edge.color=accent.Value;edge.raycastTarget=false;
                edge.rectTransform.sizeDelta=new Vector2(326,5);
                edge.rectTransform.anchoredPosition=Vector2.down*29;
            }
            var text=new GameObject("Name",typeof(RectTransform),typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
            text.transform.SetParent(rect,false);
            text.rectTransform.sizeDelta=new Vector2(305,54);
            text.text=title;text.raycastTarget=false;
            Player.InteractionText.Apply(text,34,305,1.2f,false);
            return rect;
        }
        void ShowHomeMarkers(Berth b,Island a)
        {
            if(Race)ShowOwner(b,a);
            bool sharedDesk=!Race && OwnBerth?.dock==b.id && b.id!=MyBerth;
            if(b.id!=MyBerth && !sharedDesk)return;
            var plan=a.plan;
            var eye=local.Motor.View;
            var pos=b.Local(eye.position);
            bool show=(b.dock==b.id || sharedDesk) && !ledgerOpen && !local.Motor.MenuOpen && !local.Inventory.IsOpen &&
                pos.z> -12 && pos.z<plan.face+3.65f && Mathf.Abs(pos.x)<(plan.tier==1?6.31f:plan.width*.36f)
                && pos.y<plan.floor+3.74f;
            void Sign(ref RectTransform label,string title,Vector3 at,bool visible)
            {
                if(!show || !visible)
                {
                    if(label && label.gameObject.activeSelf)label.gameObject.SetActive(false);
                    return;
                }
                if(!label)label=HomeMarker(a.root,title);
                if(!label.gameObject.activeSelf)label.gameObject.SetActive(true);
                label.localPosition=at;
                var ray=label.position-eye.position;
                if(ray.sqrMagnitude>.001f)label.rotation=Quaternion.LookRotation(ray,Vector3.up);
                label.localScale=Vector3.one*Mathf.Clamp(ray.magnitude*.00108f,.00171f,.016f);
            }
            var marker=BookStand(plan)+Vector3.up*1.82f;
            Sign(ref a.deskSign,"Harbor desk",plan.Desk+Vector3.up*(plan.tier>=2 && b.book.Lab.honor!=0?1.39f:.95f),
                pos.z<1.17f && pos.z> -9.22f && (pos-plan.Desk).sqrMagnitude>1.86f);
            Sign(ref a.collection,"Fish collection",marker,!sharedDesk && pos.z<marker.z+.35f && pos.z> -9.22f &&
                (pos-marker).sqrMagnitude>2.56f);
        }

        int HarborPoint(Berth b,Vector3 world)
        {
            if(CanStudy(b,world))
            {
                var lodge=berths[b.dock];
                var reachPoint=lodge.Local(world)+Vector3.up;
                if(ResearchTable(lodge.book.Plan,out var table) && (reachPoint-table).sqrMagnitude<3.61f)return -4;
                if(b.id!=b.dock)
                {
                    if(!Race && FacingLocker(lodge,world,local.Motor.View.forward))return -6;
                    return (reachPoint-lodge.book.Plan.Desk).sqrMagnitude<4 ? -3:0;
                }
            }
            if(b==null || !b.planted || b.dock!=b.id || b.book==null)return 0;
            var plan=b.book.Plan;
            var feet=b.Local(world);
            var hand=feet+Vector3.up;
            if(!InsideHome(b,world))return 0;
            if((hand-BookStand(plan)-Vector3.up).sqrMagnitude<1.56f*1.56f)return -2;
            if(!Race)
            {
                if(AllowTray(local,b) && homesArt.TryGetValue(b.id,out var room) && room.box!=null &&
                    Aimed(local.Motor.View,room.box.tray.position+Vector3.up*.049f,2.18f,.992f))return -7;
                if(FacingLocker(b,world,local.Motor.View.forward))return -6;
                var facing=Quaternion.Inverse(b.Rotation)*local.Motor.View.forward;
                var basket=Drifter.Spot(plan)-feet;
                if(basket.sqrMagnitude<1.47f && Vector3.Dot(facing,(basket-Vector3.up*1.23f).normalized)>.78f)return -5;
            }
            var reach=Quaternion.Inverse(DeskRotation)*(hand-plan.Desk);
            var edge=new Vector2(Mathf.Max(0,Mathf.Abs(reach.x)-.96f),Mathf.Max(0,reach.z-.45f));
            bool atDesk=Mathf.Abs(reach.y)<.83f && reach.z>-.48f && edge.sqrMagnitude<1.47f*1.47f;
            // The west annex shares the corner. Let the player turn between the
            // glass and the book without stepping away from either one.
            if(atDesk && (plan.tier!=1 || plan.tanks.Length==1))return -1;
            for(int j=0;j<plan.tanks.Length;j++)
            {
                var tank=plan.tanks[j];
                var delta=hand-tank.Centre;
                if(Mathf.Abs(delta.y)>tank.Size.y*.5f+.15f)continue;
                if(plan.tier>1 && (tank.Size.x>tank.Size.z
                    ? delta.z>=0 || Mathf.Abs(delta.x)>tank.Size.x*.5f+.18f
                    : delta.x*tank.Centre.x<0 || Mathf.Abs(delta.z)>tank.Size.z*.5f+.18f))continue;
                var towardGlass=tank.Bounds.ClosestPoint(hand)-hand;
                if(towardGlass.sqrMagnitude>=2.18f*2.18f)continue;
                if(atDesk)
                {
                    var look=Quaternion.Inverse(b.Rotation)*local.Motor.View.forward;
                    if(Vector3.Dot(look,(plan.Desk-hand).normalized)>=Vector3.Dot(look,towardGlass.normalized))return -1;
                }
                return j+1;
            }
            return atDesk?-1:0;
        }
        Island StageResidence(Berth b,HousePlan plan)
        {
            if(plan==null || plan.tier<2 || !Resources.Load<GameObject>("Haven/"+plan.asset))return null;
            var a=new Island{plan=plan,root=NewPart("Saltglass • "+b.name,transform,b.coast)};
            a.root.rotation=b.Rotation;
            a.root.gameObject.SetActive(false);
            try
            {
                var prefab=Haven(plan.asset,a.root,Vector3.zero);
                var filters=prefab.GetComponentsInChildren<MeshFilter>(true);
                if(filters.Length<2 || filters.Any(f=>!f.sharedMesh) || plan.blocks.Length<2)
                    throw new InvalidOperationException("Incomplete harbor model");
                foreach(var mf in filters)
                {
                    var render=mf.GetComponent<MeshRenderer>();
                    var block=new MaterialPropertyBlock();
                    render.GetPropertyBlock(block);
                    block.SetVector("_Residence",new Vector4(plan.width,plan.floor,plan.back,plan.upper));
                    render.SetPropertyBlock(block);
                    render.enabled=!server;
                }
                var lod=prefab.gameObject.AddComponent<LODGroup>();
                var all=prefab.GetComponentsInChildren<Renderer>(true);
                lod.SetLODs(new[]{new LOD(.34f,all),new LOD(.026f,all.Where(r=>r.name.EndsWith("Solid",StringComparison.Ordinal)).ToArray())});
                lod.RecalculateBounds();
                var skirt=Haven("Skirt",a.root,new Vector3(0,-2.67f,(plan.back-6)*.5f));
                skirt.localScale=new Vector3(plan.width*.115f,Mathf.Max(4,b.coast.y-Seafloor.Height(b.coast)),(plan.back+7)*.058f);
                DressRear(a);
                var hull=NewPart("Rooms",a.root,Vector3.zero);
                foreach(var box in plan.blocks)
                {
                    if(box.pitch==0)Block(hull,box.Centre,box.Size);
                    else
                    {
                        var ramp=NewPart("Stair",hull,box.Centre);
                        ramp.localRotation=Quaternion.Euler(box.pitch,0,0);
                        Block(ramp,Vector3.zero,box.Size);
                    }
                }
                a.landing=NewPart("Landing",a.root,new Vector3(0,plan.floor+.195f,-7.45f));
                a.landing.localRotation=Quaternion.Euler(0,180,0);
                BuildDesk(a);
                foreach(var tank in plan.tanks)
                {
                    var frame=NewPart(tank.name,a.root,tank.Centre);
                    Glaze(frame,Vector3.zero,tank.Size,true);
                    if(!server)
                    {
                        var light=NewPart("Reef light",frame,Vector3.up*tank.Size.y*.26f).gameObject.AddComponent<Light>();
                        light.color=new Color(.13f,.799f,1);light.intensity=6.4f;light.range=tank.Size.magnitude*.71f;
                    }
                }
                if(!server)
                {
                    LightLanterns(a.root,plan);
                    var sun=NewPart("Atrium lantern",a.root,new Vector3(0,plan.floor+(plan.tier==4?4.36f:3.42f),plan.width*.25f)).gameObject.AddComponent<Light>();
                    sun.range=12;sun.intensity=11;sun.color=new Color(1,.646f,.332f);
                    foreach(int side in new[]{-1,1})
                    {
                        var lamp=NewPart("Port warm light",a.root,new Vector3(side*2.88f,plan.floor+2.67f,-7.89f)).gameObject.AddComponent<Light>();
                        lamp.range=7.45f;lamp.intensity=9.68f;lamp.color=new Color(1,.577f,.235f);
                    }
                    if(plan.tier>=3)Cascades(a);
                }
                FitWharf(a,b);
                return a;
            }
            catch(Exception e)
            {
                Destroy(a.root.gameObject);
                Debug.LogWarning("Harbor construction cancelled. "+e);
                return null;
            }
        }
        void InstallResidence(Berth b,Island next)
        {
            if(homesArt.TryGetValue(b.id,out var previous))
            {
                previous.root.gameObject.SetActive(false);
                Destroy(previous.root.gameObject);
            }
            homesArt[b.id]=next;
            next.root.gameObject.SetActive(true);
        }
        string UpgradeHouse(Berth b,Peer peer,int requested)
        {
            var p=peer.Diver.Profile;
            var book=p.Harbor;
            if(b.dock!=b.id || b.book!=book || !InsideHome(b,peer.Diver.Body.position))
                return "Go inside your house to upgrade it.";
            if(book.Tier>=4)return "Grand Harbor Estate is the final upgrade.";
            if(requested!=book.Tier+1)return "Review the next upgrade first.";
            var plan=HousePlan.Get(requested);
            if(plan==null)return "Building plans unavailable. Your balance is unchanged.";
            if(p.Balance<plan.price)return $"You need ${plan.price-p.Balance:N0} more.";
            var staged=StageResidence(b,plan);
            if(staged==null)return "House unavailable. Your balance is unchanged.";
            if(!p.BuyHouse(plan))
            {
                Destroy(staged.root.gameObject);
                return "Could not save the upgrade. Your old house is safe.";
            }
            InstallResidence(b,staged);
            b.tankRevision++;
            BuildHome(b);
            Physics.SyncTransforms();
            // The deck and old interior have changed height. Keep crew at the pier
            // in place, bring anyone inside to a clear section of the new entrance.
            int j=0;
            foreach(var person in peers.Values)
            {
                if(person.Harbor.card.dock!=b.id || b.Local(person.Diver.Body.position).z< -10.91f)continue;
                var landing=staged.landing;
                var original=landing.localPosition;
                landing.localPosition+=new Vector3((j%3-1)*1.12f,0,(j/3)*1.22f+.58f);
                MoveDiver(person,landing,false);
                person.Diver.Motor.RestoreLook(b.Rotation,3);
                landing.localPosition=original;
                j++;
            }
            return $"{plan.name} built. {plan.Capacity} fish slots available.";
        }

        Material cascadeMaterial;
        readonly Dictionary<int,Mesh> waterfallMeshes=new();
        void Cascades(Island a)
        {
            var plan=a.plan;
            if(!cascadeMaterial)cascadeMaterial=new Material(Resources.Load<Shader>("Haven/Cascade"));
            if(!waterfallMeshes.TryGetValue(plan.tier,out var mesh))
            {
                var points=new List<Vector3>();
                var uvs=new List<Vector2>();
                var tris=new List<int>();
                foreach(int side in new[]{-1,1})
                for(int k=0;k<(plan.tier==4?2:1);k++)
                {
                    float span=k==0?2.22f:1.48f;
                    float x=side*(plan.width*(k==0?.618f:.383f));
                    float top=plan.floor+.047f+(plan.tier==4 && side==1 && k==0?1.89f:0f);
                    for(int j=0;j<=24;j++)
                    for(int v=0;v<=12;v++)
                    {
                        float t=j/24f,u=v/12f;
                        float fall=Mathf.Min(1,t*1.091f);
                        var p=new Vector3(x+(u-.5f)*span*(1+.17f*t),
                            Mathf.Lerp(top,-1.312f,fall*fall)+.064f*Mathf.Sin(18*u+6*t),
                            -7.82f-2.94f*t-.081f*Mathf.Cos(29*u+3*t));
                        int n=points.Count;
                        points.Add(p);uvs.Add(new Vector2(u,t));
                        if(j>0 && v>0)tris.AddRange(new[]{n-14,n-1,n,n-14,n,n-13});
                    }
                }
                mesh=waterfallMeshes[plan.tier]=new Mesh{name="Spring spillways"};
                mesh.SetVertices(points);mesh.SetUVs(0,uvs);mesh.SetTriangles(tris,0);
            }
            var root=NewPart("Cascades",a.root,Vector3.zero);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=root.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=cascadeMaterial;r.shadowCastingMode=ShadowCastingMode.Off;
        }
    }
}
