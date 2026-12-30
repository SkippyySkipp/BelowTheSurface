using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class Island
        {
            public Transform root,landing,props,ship,wharf,museum;
            public Transform gangway;
            public float gangwayDepth;
            public int lastInlay;
            public readonly Transform[] glassRim=new Transform[3];
            public Vector2 pierSize;
            public bool pierLit;
            public int layout=int.MinValue;
            public int? visibilityVersion;
            public bool concealed;
            public HousePlan plan;
            public Transform exhibits;
            public Transform desk;
            public KeepsakeTray box;
            public GalleySet kitchen;
            public Locker wardrobe;
            public Windwatch weather;
            public PierSwallow bird;
            public LanternCourse lanterns;
            public Drifter shelter;
            public MoonTank night;
            public int reefLayout;
            public RectTransform deskSign,collection,ownerSign;
            public UnityEngine.UI.Text ownerName;
            public Transform leftGate,rightGate,bridge;
            public int bridgeTo;
            public float nextSwim;
            public readonly Dictionary<int,(Transform model,string species,ushort appearance)> models=new();
            public readonly List<(Transform model,Transform tail,float length,string label,int tank,int lane)> fish=new();
        }
        readonly Dictionary<int,Island> homesArt=new();
        readonly Dictionary<int,(Vector3 point,GameObject root)> stationsArt=new();
        readonly List<int> expiredArt=new();
        Material glass;
        bool ViewingHarbor
        {
            get
            {
                if(server || local==null || OwnBerth==null)return false;
                if(OwnBerth.dock>0)return true;
                foreach(var port in berths.Values)
                    if(port.planted && (local.Body.position-port.coast).sqrMagnitude<285*285)return true;
                return false;
            }
        }

        // Solo and replica clients can suspend the entire plot. A hosting diver
        // must keep the authoritative floors active while a guest is ashore.
        void ShowPlots(bool visible)
        {
            bool occupied=visible;
            if(!occupied && !school.Replica)
                foreach(var b in berths.Values)
                    if(b.dock!=0){occupied=true;break;}
            foreach(var a in homesArt.Values)
            {
                if(a.root.gameObject.activeSelf!=occupied)a.root.gameObject.SetActive(occupied);
                if(!occupied)continue;
                int version=System.HashCode.Combine(a.layout,a.wharf,a.bridge,a.leftGate,a.rightGate);
                bool conceal=!visible && !server;
                if(a.visibilityVersion==version && a.concealed==conceal)continue;
                if(a.visibilityVersion!=version)
                {
                    int layer=LayerMask.NameToLayer("Harbor");
                    if(layer>=0)
                        foreach(var floor in a.root.GetComponentsInChildren<Collider>(true))
                            floor.gameObject.layer=layer;
                    a.visibilityVersion=version;
                }
                if(!conceal && !a.concealed)continue;
                a.concealed=conceal;
                foreach(var mesh in a.root.GetComponentsInChildren<Renderer>(true))mesh.forceRenderingOff=conceal;
                foreach(var lamp in a.root.GetComponentsInChildren<Light>(true))lamp.enabled=!conceal;
                foreach(var sign in a.root.GetComponentsInChildren<Canvas>(true))sign.enabled=!conceal;
            }
        }
        // The precipitation volume follows the local camera. Islands are spaced at
        // least 74 m apart. Use the visited island even when it belongs to a guest.
        internal Vector4 WeatherShelter(Vector3 eye)=>WeatherShelter(eye,out _);
        internal Vector4 WeatherShelter(Vector3 eye,out Vector4 axis)
        {
            var shelter=Vector4.zero;
            axis=new Vector4(1,0,0,0);
            if(!ViewingHarbor)return shelter;
            float closest=54*54;
            foreach(var island in homesArt.Values)
            {
                Vector3 origin=island.root.position;
                float distance=(eye-origin).sqrMagnitude;
                if(distance>=closest)continue;
                shelter=new Vector4(origin.x,origin.y,origin.z,island.plan?.tier??1);
                closest=distance;
                var right=island.root.right;
                axis=new Vector4(right.x,right.z,0,0);
            }
            return shelter;
        }
        static Transform NewPart(string name,Transform parent,Vector3 at)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);t.localPosition=at;
            return t;
        }
        static Transform Haven(string name,Transform parent,Vector3 pos,float scale=1,bool collide=false)
        {
            var model=Instantiate(Resources.Load<GameObject>("Haven/"+name),parent,false);
            var t=model.transform;
            t.localRotation=Quaternion.Euler(0,180,0);
            t.localPosition=pos;t.localScale=Vector3.one*scale;
            bool offshore=name is "TideKey" or "SeaPalm" or "OldLight" or "Breakwater";
            bool pier=name is "WharfLight" or "WharfDeck" or "WharfPost" or "WharfRail" or "SkiffGangway" or "WorkGangway";
            bool lodge=offshore || pier || name.StartsWith("Lagoon",System.StringComparison.Ordinal) || name.StartsWith("Marine",System.StringComparison.Ordinal) || name is "Cove" or "Gallery" or "Outcrop" or "Windrose" or "Seaward" or "HarborDesk" or "FishLectern" or "Pavilion" or "Manor" or "Estate";
            var skin=Resources.Load<Material>(lodge ? "Haven/Saltglass" : "Haven/Harbor");
            // These exports keep stone and its attached marine growth in the
            // Harbor slot. Leave the timber, bronze, glass and moving props alone.
            Material cliff=name is "MarineGannetGallery" or "MarineGannetCrossing" or "MarineGannetRubble" or
                "MarineMorrowCut" or "MarineHarpSpan" or "MarineHarpSeal" or "MarineHarpShelf" or
                "MarineHarpStone" or "MarineSoundingSpring" or
                "MarineVaultGrotto" or "MarineVaultRibs" or "Skirt" ? Seafloor.BedMaterial : null;
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots=r.sharedMaterials;
                for(int j=0;j<slots.Length;j++)
                {
                    string role=slots[j]?slots[j].name:"";
                    slots[j]=cliff && role=="Harbor" ? cliff : lodge ? skin : role switch
                    {
                        "FleetLacquer"=>Resources.Load<Material>("Fleet/FleetLacquer"),
                        "FleetGlass"=>Resources.Load<Material>("Fleet/FleetGlass"),
                        _=>skin
                    };
                }
                r.sharedMaterials=slots;
                var livery=new MaterialPropertyBlock();
                livery.SetColor("_Paint",name switch
                {
                    "Survey"=>new Color(.19f,.47f,.7f),
                    "Nautilus"=>new Color(.86f,.35f,.05f),
                    "Cup"=>new Color(.08f,.62f,.64f),
                    _=>new Color(.09f,.5f,.49f)
                });
                if(cliff)
                {
                    var stone=Seafloor.BedColor(t.position);
                    if(name=="Skirt")stone.a=2; // Wave-cut column below the landing.
                    livery.SetVector("_BTS_RockTint",stone);
                    livery.SetTexture("_Footprint",Texture2D.blackTexture);
                }
                livery.SetColor("_Brightwork",new Color(.99f,.69f,.31f));
                livery.SetFloat("_Power",1);
                // The modular pier uses its own pivot, outside the lodge's eave shadow.
                if(pier)livery.SetFloat("_Offshore",4);
                else if(offshore || name=="Outcrop")
                    livery.SetFloat("_Offshore",name switch{"Breakwater"=>2,"OldLight"=>3,_=>1});
                if(lodge)livery.SetVector("_ShoreRight",parent.right);
                if(lodge)livery.SetVector("_CoralCentre",name=="Gallery"?CoralCentre:Vector3.down*100);
                r.SetPropertyBlock(livery);
                if(collide && r.name.EndsWith("Solid",System.StringComparison.Ordinal))
                    r.gameObject.AddComponent<MeshCollider>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
            }
            return t;
        }
        static void Block(Transform root,Vector3 pos,Vector3 size)
        {
            var box=root.gameObject.AddComponent<BoxCollider>();
            box.center=pos;box.size=size;
        }
        void Glaze(Transform parent,Vector3 at,Vector3 size,bool bubbles=false)
        {
            if(server)return;
            if(!glass)glass=new Material(Resources.Load<Shader>("Haven/Glazing"));
            var pane=GameObject.CreatePrimitive(PrimitiveType.Cube);
            pane.name="Saltwater";
            pane.transform.SetParent(parent,false);
            pane.transform.localPosition=at;
            pane.transform.localScale=size;
            Destroy(pane.GetComponent<BoxCollider>());
            var mesh=pane.GetComponent<MeshRenderer>();
            mesh.sharedMaterial=glass;
            if(bubbles)
            {
                var props=new MaterialPropertyBlock();props.SetFloat("_ShowBubbles",1);
                mesh.SetPropertyBlock(props);
            }
            mesh.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        [System.Serializable]
        sealed class Wick { public float x=0,y=0,z=0,size=1; }
        [System.Serializable]
        sealed class Lamps { public Wick[] lamps=System.Array.Empty<Wick>(); }
        Material lanternGlow;
        const int PierGlow=5;
        const float PierWick=.71f+.301f*1.03f;
        readonly Mesh[] housingGlow=new Mesh[PierGlow+1];
        void WharfLight(Transform parent,Vector3 at)
        {
            var post=Haven("WharfLight",parent,at);
            if(!server)LightLanterns(post,fixture:PierGlow);
        }
        void LightLanterns(Transform parent,HousePlan plan=null,int fixture=0)
        {
            // The lodge and each repeated fitting share a depth-tested mesh
            // across islands. Positions are local to the exported fixture.
            int index=fixture!=0 ? fixture : plan?.tier??1;
            var lanternMesh=housingGlow[index];
            if(!lanternMesh)
            {
                Wick[] wicks;
                if(index==PierGlow)wicks=new[]{new Wick{y=PierWick,size=1.03f}};
                else wicks=JsonUtility.FromJson<Lamps>(Resources.Load<TextAsset>(plan==null?"Haven/Lanterns":"Haven/"+plan.asset+"Plan").text).lamps;
                lanternMesh=LanternBatch.Build(wicks.Select(p=>new Vector4(p.x,p.y,p.z,p.size)).ToArray());
                housingGlow[index]=lanternMesh;
                if(!lanternGlow)lanternGlow=new Material(Resources.Load<Shader>("Haven/LanternGlow"));
            }
            LanternBatch.Attach(parent,lanternMesh,lanternGlow);
        }
        void FitWharf(Island a,Berth b)
        {
            var size=new Vector2(b.pierWidth,b.pierDepth);
            bool lit=b.book.Owns(2);
            if(a.pierSize==size && a.pierLit==lit)return;
            a.pierSize=size;a.pierLit=lit;
            if(a.wharf)
            {
                a.wharf.gameObject.SetActive(false);
                Destroy(a.wharf.gameObject);
            }
            if(size.x<=0 || size.y<=0)return;
            float half=size.x*.5f,depth=size.y;
            var root=a.wharf=NewPart("Work pier",a.root,Vector3.back*PierEnd);
            // A single flat collider bridges the joins between the plank bays.
            Block(root,new Vector3(0,.011f,-depth*.5f),new Vector3(size.x,.19f,depth+.016f));
            int columns=Mathf.RoundToInt(size.x/3.7f);
            int rows=Mathf.RoundToInt(depth/3.7f);
            float dx=size.x/columns,dz=depth/rows;
            for(int j=0;j<rows;j++)
            for(int k=0;k<columns;k++)
            {
                var bay=Haven("WharfDeck",root,new Vector3(-half+(k+.5f)*dx,0,-(j+.5f)*dz));
                bay.localScale=new Vector3(dx/3.7f,1,dz/3.7f);
            }

            void RailRun(Vector3 start,Vector3 end)
            {
                var step=end-start;
                int count=Mathf.Max(1,Mathf.RoundToInt(step.magnitude/3.4f));
                step/=count;
                for(int i=0;i<count;i++)
                {
                    if(i>0)Haven("WharfPost",root,start+step*i);
                    var rail=Haven("WharfRail",root,start+step*(i+.5f));
                    rail.localRotation=Quaternion.Euler(0,-Mathf.Atan2(step.z,step.x)*Mathf.Rad2Deg,0);
                    rail.localScale=new Vector3(step.magnitude/3.7f,1,1);
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                var rear=new Vector3((half-.18f)*side,0,-.18f);
                var front=new Vector3(rear.x,0,.18f-depth);
                var cleat=new Vector3(MooringX(b)*side,0,front.z);
                WharfLight(root,rear);
                WharfLight(root,front);
                Haven("WharfPost",root,cleat);
                RailRun(new Vector3(1.71f*side,0,.18f),rear);
                RailRun(rear,front);
                RailRun(front,cleat);
                // Keep both the shore approach and the middle of the boarding edge open.
                if(lit && !server)
                {
                    var glow=NewPart("Berth light",root,front+Vector3.up*PierWick).gameObject.AddComponent<Light>();
                    glow.range=6.7f;glow.intensity=4.8f;glow.color=new Color(1,.62f,.24f);
                }
            }
            if(!server)PierFootings.Gangway(root);
        }

        // Seat the keel on a sloping crest of basalt. Each outlying
        // rock has its own seabed sample. The tower, palms and waterline are
        // kept in place when a different coast rolls under them.
        static void SinkReef(Transform model,Vector3 socket,float x,float z,float yaw=0,bool channel=false)
        {
            if(!Seafloor.BedMaterial)return;
            var top=model.TransformPoint(socket);
            var turn=Quaternion.Euler(0,yaw,0);
            var source=Resources.Load<GameObject>("Haven/KeelReef").GetComponentInChildren<MeshFilter>();
            if(channel)
            {
                // Account for the model's bearing AND the asymmetric toe of
                // the reef. Limit only its underwater footprint. The mast,
                // palms and deck stay at the original network coordinates.
                var bounds=source.sharedMesh.bounds;
                var center=model.localPosition+model.localRotation*Vector3.Scale(model.localScale,socket);
                float fit=1;
                for(int k=0;k<4;k++)
                {
                    float u=(k%2==0?bounds.min.x:bounds.max.x)*x;
                    float v=(k<2?bounds.min.z:bounds.max.z)*z;
                    var reach=model.localRotation*Vector3.Scale(model.localScale,turn*new Vector3(u,0,v));
                    float edge=11.68f-Mathf.Sign(reach.x)*center.x;
                    if(Mathf.Abs(reach.x)>.001f)fit=Mathf.Min(fit,edge/Mathf.Abs(reach.x));
                    if(center.z*reach.z<0)fit=Mathf.Min(fit,(Mathf.Abs(center.z)-2.12f)/Mathf.Abs(reach.z));
                }
                if(fit<=0)return;
                x*=fit;z*=fit;
            }
            float floor=Seafloor.Height(top);
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI*.25f;
                var shoulder=new Vector3(x*Mathf.Cos(a),0,z*Mathf.Sin(a));
                floor=Mathf.Min(floor,Seafloor.Height(model.TransformPoint(socket+turn*shoulder)));
            }
            if(!float.IsFinite(floor) || floor>=top.y)return;
            var foot=NewPart("Reef foot",model,socket);
            foot.localRotation=turn;
            foot.localScale=new Vector3(x,(top.y-floor+.72f)/model.lossyScale.y,z);
            foot.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            var renderer=foot.gameObject.AddComponent<MeshRenderer>();
            Seafloor.UseBedMaterial(renderer);
            var block=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            var color=Seafloor.BedColor(top);
            color.a=2;
            block.SetVector("_BTS_RockTint",color);
            renderer.SetPropertyBlock(block);
        }

        void DressRear(Island island)
        {
            var plan=island.plan;
            bool starter=plan.tier==1;
            float back=starter?7.435f:plan.back+.128f;
            var at=new Vector3(0,starter?.106f:plan.floor,back);
            float span=starter?1:(plan.tanks[0].Size.x+.45f)/13;
            // The Pavilion and Manor share a 4.72 m gable sill. Keep the
            // brass arches below it even when the aquarium behind grows taller.
            float height=starter?1:Mathf.Min(plan.tanks[0].Size.y+1.29f,5.33f+plan.upper)/4.12f;
            var screen=Haven("Seaward",island.root,at);
            void Bank(float x,float z,float y,float scale,float turn)
            {
                var ledge=Haven("Outcrop",island.root,new Vector3(x,y,z),scale,true);
                ledge.localRotation=Quaternion.Euler(0,turn,0);
                ledge.localScale=new Vector3(scale,Mathf.Max(1,scale),scale);
                if(!server)SinkReef(ledge,Vector3.down*.74f,4.22f,3.93f);
            }
            if(starter)
            {
                Bank(-5.36f,9.19f,-.077f,.719f,3);
                Bank(4.87f,9.71f,-.089f,.76f,91);
            }
            else
            {
                // Give the two optional side buildings foundations down to the waterline.
                Bank(-plan.width-2.44f,plan.back-3,0,1.078f,74);
                Bank( plan.width+2.32f,plan.back-3,0,1.081f,203);
                Bank(-plan.width*.922f,back+3.25f,plan.floor-.322f,1.162f,187);
                Bank(-plan.width*.568f,back+2.51f,plan.floor-.34f,.788f,90);
                Bank(-plan.width*.19f,back+2.64f,plan.floor-.31f,.841f,49);
                Bank( plan.width*.312f,back+2.84f,plan.floor-.316f,.966f,179);
                Bank( plan.width*.792f,back+3.71f,plan.floor-.43f,1.297f,270);
            }
            screen.localScale=new Vector3(span,height,1);
            Haven("Windrose",island.root,at+new Vector3(0,1.939f*height,.487f),span);
            Block(island.root,at+new Vector3(0,2*height,.21f),new Vector3(12.91f*span,4*height,.47f));
        }

        static readonly Vector3 CoralCentre=new(-5.72f,1.44f,-3.79f);
        static readonly Vector3 ChartTable=new(3.34f,.193f,-3.425f);

        void BuildHome(Berth b)
        {
            if(!b.planted || b.book==null)return;
            var plan=b.book.Plan;
            homesArt.TryGetValue(b.id,out var a);
            if(plan.tier>1 && a?.plan?.tier!=plan.tier)
            {
                var stage=StageResidence(b,plan);
                if(stage!=null){InstallResidence(b,stage);a=stage;}
                else if(a!=null)return;
            }
            if(a==null)
            {
                a=homesArt[b.id]=new Island{plan=HousePlan.Get(1,b.book.Owns(3))};
                a.root=NewPart("Saltglass • "+b.name,transform,b.coast);
                a.root.rotation=b.Rotation;
                Haven("Cove",a.root,Vector3.zero,1,true);
                if(!server)PierFootings.Approach(a.root);
                var skirt=Haven("Skirt",a.root,Vector3.down*2.67f,1,true);
                skirt.localScale=new Vector3(1.32f,Mathf.Max(3,b.coast.y-Seafloor.Height(b.coast)),1.32f);
                Haven("Gallery",a.root,Vector3.zero,1,true);
                DressRear(a);
                BelowTheSurface.Ocean.Tidebank.Attach(a.root,plan.width,plan.back,server);
                BuildDesk(a);
                Block(a.root,new Vector3(0,2.14f,5.37f),new Vector3(9.46f,3.5f,3.15f));
                Block(a.root,new Vector3(0,-.08f,-11.67f),new Vector3(3.62f,.27f,1.1f));
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Block(a.root,new Vector3(sign*6.34f,2,.8f),new Vector3(.13f,4,12.5f));
                    Block(a.root,new Vector3(sign*4.32f,2,-5.35f),new Vector3(4.19f,4,.11f));
                }
                if(!server)
                    foreach(int x in new[]{-1,1})
                    {
                        var sconce=NewPart("Port sconce",a.root,new Vector3(x*2.21f,2.22f,-7.48f)).gameObject.AddComponent<Light>();
                        sconce.range=5.7f;sconce.intensity=5.1f;sconce.color=new Color(1,.57f,.22f);
                    }
                a.landing=NewPart("Landing",a.root,new Vector3(0,.38f,-7.45f));
                a.landing.localRotation=Quaternion.Euler(0,180,0);
                Block(a.root,CoralCentre,new Vector3(.764f,.86f,1.69f));
                Glaze(a.root,CoralCentre,new Vector3(.753f,.835f,1.68f));
                Glaze(a.root,new Vector3(0,2.15f,5.38f),new Vector3(9.37f,3.22f,3.13f));
                if(!server)
                {
                    LightLanterns(a.root);
                    var pendant=NewPart("Wheel light",a.root,new Vector3(0,2.78f,-.58f)).gameObject.AddComponent<Light>();
                    pendant.range=9.6f;pendant.intensity=7.2f;pendant.color=new Color(1,.72f,.42f);
                    var nursery=NewPart("Coral vivarium",a.root,CoralCentre+new Vector3(.13f,.32f,0)).gameObject.AddComponent<Light>();
                    nursery.range=1.78f;nursery.intensity=3.57f;nursery.color=new Color(.16f,.77f,1);
                    var pool=NewPart("Lagoon glow",a.root,new Vector3(0,3.48f,4.8f)).gameObject.AddComponent<Light>();
                    pool.range=6.7f;pool.intensity=3.2f;pool.color=new Color(.42f,.94f,1);
                }
            }
            if(a.plan.tier==1 && plan.tier==1)a.plan=plan;
            FitWharf(a,b);
            FitGangway(a,b);
            var h=b.book;
            int key=System.HashCode.Combine(h.decor,h.vessel,h.crowns,h.events,h.cups,h.tank.Count,h.openings,b.tankRevision);
            key=System.HashCode.Combine(key,h.Lab.artVersion,h.Cabinet.installed,h.Cabinet.pattern,h.museumRevision,h.petrelChart,h.returnPlan);
            key=System.HashCode.Combine(key,h.poolStage,h.stationStage,h.museum==0?0:h.Service.Honors,h.reefLayout,b.loanLayout);
            if(!Race && !server && (a.shelter==null || a.shelter.kind!=h.pet))
            {
                if(a.shelter!=null){a.shelter.bed.gameObject.SetActive(false);Destroy(a.shelter.bed.gameObject);}
                a.shelter=new Drifter(a.root,a.plan,h.pet);
            }
            if(a.layout==key)return;
            if(a.night!=null)EndMoonTank();
            a.layout=key;
            if(a.props){a.props.gameObject.SetActive(false);Destroy(a.props.gameObject);}
            a.props=NewPart("Collection",a.root,Vector3.zero);
            if(!Race)
            {
                a.wardrobe??=new Locker(a.root,a.plan,server);
                a.wardrobe.root.localPosition=LockerAnchor(a.plan);
            }
            if(!Race && a.kitchen==null)a.kitchen=new GalleySet(a.root,a.plan,server);
            if(!Race)
            {
                Tidepool(a,h.poolStage);
                a.weather=new Windwatch(a.props,a.plan,h.stationStage,server);
            }
            a.museum=null;
            if(h.museum is 1 or 2)a.museum=MuseumAt(a.props,h,h.museum,false);
            else PlaceCabinet(a,h);
            if(!server && h.Tier>=2)
            {
                foreach(var basin in a.plan.tanks)
                    Garden(a.props,basin.Centre,basin.Size,h.Lab.habitat,basin.Size.z>basin.Size.x);
                PaintHabitat(a.root,h.Lab.habitat);
            }
            a.reefLayout=h.reefLayout|b.loanLayout;
            if(!server)DressAquariums(a,b);
            bool original=a.plan.tier==1;
            var watch=original?new Vector3(-9.18f,0,3):new Vector3(-plan.width-2.44f,0,plan.back-3);
            var garden=original?new Vector3(9.32f,0,2.6f):new Vector3(plan.width+2.32f,0,plan.back-3);
            var table=original?ChartTable:new Vector3(3.48f,plan.floor,-3.48f);
            var trophies=original?Vector3.zero:new Vector3(0,plan.floor-.185f,plan.face-3.77f);
            if(h.Owns(0))Haven("Beacon",a.props,watch,1,true);
            if(h.Owns(1))Haven("Grove",a.props,garden,1,true);
            if(h.Owns(4))Haven("Table",a.props,table,.61f,true);
            if(server)return;
            if(h.Owns(0))
            {
                var beacon=NewPart("Amber watch",a.props,watch+Vector3.up*7.68f).gameObject.AddComponent<Light>();
                beacon.color=new Color(1,.68f,.3f);beacon.range=7;beacon.intensity=6;
            }
            if(h.Owns(2))
            {
                foreach(int s in new[]{-1,1})
                {
                    var light=NewPart("Quay light",a.props,new Vector3(s*1.64f,1.4f,-15)).gameObject.AddComponent<Light>();
                    light.range=6.7f;light.intensity=4.8f;light.color=new Color(1,.62f,.24f);
                }
            }
            if(h.Owns(4))Haven("Survey",a.props,table+Vector3.up*.577f,.092f);
            if(h.Lab.honor is >=1 and <=3)
            {
                var prize=Haven("MarineHonor"+(h.Lab.honor-1),a.props,
                    a.desk.localPosition+DeskRotation*DeskHonor(h),PikeOnDesk(h)?.64f:.84f);
                prize.localRotation=DeskRotation*prize.localRotation;
            }
            if(h.cups>0 || h.openings>0)
            {
                var award=Haven("Cup",a.props,a.desk.localPosition+DeskRotation*new Vector3(.094f,.946f,-.303f),.32f);
                award.localRotation=DeskRotation*award.localRotation;
            }
            for(int i=0;i<7;i++)
            {
                if((h.events&(1<<i))!=0)Haven("Cup",a.props,trophies+new Vector3(-3.75f+i*1.25f,.56f,3.49f),.41f);
            }
            a.ship=h.vessel>0?Haven(HarborLog.fleetNames[h.vessel-1],a.props,b.Local(Dock(b))):null;
            a.lastInlay=0;
            if(!a.exhibits)a.exhibits=NewPart("Exhibits",a.root,Vector3.zero);
            a.fish.Clear();
            h.Arrange();
            var unused=new HashSet<int>(a.models.Keys);
            // Legacy catches that need a bigger tank have aquarium zero.
            int outdoors=0;
            int[] lanes=new int[a.plan.tanks.Length];
            // Lay the broadest swimming circuits first, leaving the smaller
            // gaps to the shoal. The saved entry order and IDs stay unchanged.
            foreach(var jar in h.tank.OrderByDescending(e=>HarborLog.Spaces(e.fish.length)))
            {
                if(h.Lab.Nursing(jar.fish.exhibitId))continue;
                var kind=Resolve(jar.species);
                int tank=jar.aquarium-1;
                if(!kind || !kind.HasModel || (uint)tank>=lanes.Length)continue;
                var id=jar.fish.exhibitId;
                var appearance=jar.fish.Appearance;
                if(!a.models.TryGetValue(id,out var cached) || cached.species!=jar.species || cached.appearance!=appearance)
                {
                    if(cached.model)Destroy(cached.model.gameObject);
                    var spawned=kind.SpawnModel(a.exhibits).transform;
                    foreach(var collider in spawned.GetComponentsInChildren<Collider>())collider.enabled=false;
                    CatchAppearance.Apply(spawned,appearance);
                    cached=a.models[id]=(spawned,jar.species,appearance);
                }
                unused.Remove(id);
                var model=cached.model;
                float shown=jar.fish.length;
                model.localScale=Vector3.one*FishSchool.ModelScale(shown);
                var label=$"{kind.DisplayName}   ·   {jar.DisplayType(kind)}   ·   {jar.fish.length*100:0} cm";
                if(!Race && jar.outdoors && outdoors<HarborLog.PoolLimit && h.PondCandidate(jar,kind))
                    a.fish.Add((model,model.Find("Tail"),shown,label+"   ·   Tidepool",-1,outdoors++));
                else
                {
                    a.fish.Add((model,model.Find("Tail"),shown,label,tank,lanes[tank]));
                    lanes[tank]+=HarborLog.Spaces(shown);
                }
            }
            foreach(var id in unused)
            {
                Destroy(a.models[id].model.gameObject);
                a.models.Remove(id);
            }
            SwimTank(a,Time.time);
        }
        static readonly string[] ReefArt={null,"LagoonPearl","LagoonLight","LagoonCutter","LagoonRuins"};
        static void DressAquariums(Island a,Berth b)
        {
            for(int i=0;i<a.plan.tanks.Length;i++)
            {
                int style=b.ReefStyle(i+1);
                if(style==0)continue;
                var tank=a.plan.tanks[i];
                bool side=tank.Size.z>tank.Size.x;
                Vector3 forward=side?Vector3.left*Mathf.Sign(tank.Centre.x):Vector3.forward;
                float depth=side?tank.Size.x:tank.Size.z;
                float width=side?tank.Size.z:tank.Size.x;
                // The sand stops just inside the brass rail. Place low foreground
                // reefs away from the built-in fans and from the swim circuit.
                float scale=Mathf.Min(width*.145f,depth*.32f,tank.Size.y*.291f);
                var floor=tank.Centre+Vector3.up*((a.plan.tier==1?.021f:.029f)-tank.Size.y*.5f);
                var piece=Haven(ReefArt[style],a.props,floor-forward*(depth*.294f),scale);
                piece.localRotation=Quaternion.LookRotation(-forward)*Quaternion.Euler(0,-11,0);
            }
        }
        static void SwimTank(Island a,float t)
        {
            for(int i=0;i<a.fish.Count;i++)
            {
                var f=a.fish[i];
                int j=f.lane;
                if(f.tank<0){GardenSwim(a.plan,f.model,f.tail,t,j);continue;}
                if(a.night!=null && a.night.Swim(i,t))continue;
                var tank=a.plan.tanks[f.tank];
                // Fish in the same horizontal lane keep their spacing through the
                // turns. Adjacent lanes swim at different rates and offsets.
                int rows=tank.slots>=24?4:tank.slots>=10?3:2;
                bool school=a.plan.tier==1 && tank.slots==18;
                // The Estate panorama has four courses of eight spaces.
                // Two full-grown giants get the upper and lower halves.
                bool panorama=tank.slots==32;
                int row=panorama?j/8:j%rows;
                int count=(tank.slots+rows-1-row)/rows;
                float phase=t*(.173f+.025f*row+.004f*f.tank)+
                    (2*Mathf.PI/count)*(panorama?j%8:j/rows)+row*2.39996f+f.tank;
                // A shared pulse keeps the school together. Individual coasting and
                // tail beats vary with size without resetting the orbit on retrieval.
                float breath=t*.71f+row*2.4f;
                phase+=.129f*Mathf.Sin(breath)+.046f*Mathf.Sin(.81f*t+j);
                float beat=t*Mathf.Lerp(7.4f,3.25f,Mathf.Clamp01(f.length*.68f))+i*2.12f;
                float effort=Mathf.Clamp01(.58f+.34f*Mathf.Cos(breath)+.14f*Mathf.Cos(.81f*t+j));
                var margin=tank.Size*.5f-Vector3.one*(f.length*.54f+.031f);
                bool side=tank.Size.z>tank.Size.x;
                float span=(side?margin.z:margin.x)*(.917f+.026f*(j%3));
                float depth=(side?margin.x:margin.z)*(.68f+.059f*row);
                float layer=Mathf.Lerp(-.498f,.771f,(float)row/(rows-1));
                float y=margin.y*(layer+.067f*Mathf.Sin(phase*1.74f+j));
                if(school)
                {
                    // Move faster through the tight ends of the oval. Keep
                    // neighbouring schools on separate levels at the glass.
                    phase-=.243f*Mathf.Sin(phase*2);
                    span=Mathf.Min(margin.x*.964f,3.72f);
                    depth=margin.z*.91f;
                    y=margin.y*((row-1)*.817f+.063f*Mathf.Sin(phase*1.74f+j));
                }
                if(panorama && f.length>3.6f)
                {
                    // These fish turn about the vertical axis. Reserve extra
                    // length at the glass, and use their slimmer profile for
                    // vertical separation instead of a length-sized sphere.
                    float band=f.length>4.2f?(row==0?-.98f:1.31f):(-1.47f+row*1.05f);
                    y=band+.059f*Mathf.Sin(phase*1.47f);
                }
                float dx=span*Mathf.Sin(phase),dz=depth*Mathf.Cos(phase);
                // Lift the circuit only as it passes a foreground ornament.
                // Keep turns, surface clearance and bare tanks intact.
                if(f.length<=3.6f && ((a.reefLayout>>(4*f.tank))&15)!=0)
                {
                    float towards=side?dz*Mathf.Sign(tank.Centre.x):-dz;
                    float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.52f,.25f,towards))*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,.32f,Mathf.Abs(dx)/span));
                    y=Mathf.Lerp(y,Mathf.Max(y,-margin.y*.165f),rise);
                }
                var forward=new Vector3(span*Mathf.Cos(phase),margin.y*.117f*Mathf.Cos(phase*1.74f+j),-depth*Mathf.Sin(phase));
                f.model.localPosition=tank.Centre+(side?new Vector3(dz,y,dx):new Vector3(dx,y,dz));
                if(side)forward=new Vector3(forward.z,forward.y,forward.x);
                f.model.localRotation=Quaternion.LookRotation(forward)*Quaternion.Euler(0,(2+4*effort)*Mathf.Sin(beat),0);
                if(f.tail)f.tail.localRotation=Quaternion.Euler(0,(8+21*effort)*Mathf.Sin(beat-.84f),0);
            }
        }
        string FocusedExhibit(Transform eye)
        {
            if(!ViewingHarbor)return null;
            string label=null;
            float best=1;
            foreach(var island in homesArt.Values)
            {
                var pos=island.root.InverseTransformPoint(eye.position);
                if(Mathf.Abs(pos.x)>island.plan.width || pos.z< -5.35f || pos.z>island.plan.back || pos.y<0 || pos.y>12)continue;
                foreach(var f in island.fish)
                {
                    var delta=f.model.position-eye.position;
                    float along=Vector3.Dot(eye.forward,delta);
                    if(along<=0 || along>(island.plan.tier>1?11:6))continue;
                    float radius=Mathf.Clamp(f.length*.3f,.16f,.48f);
                    float score=(delta-eye.forward*along).sqrMagnitude/(radius*radius);
                    if(score>=best)continue;
                    best=score;
                    label=f.label+(island.night?.Activity(f.model)??"");
                }
            }
            return label??moonTank?.Hint(eye);
        }

        static readonly int RoomLight=Shader.PropertyToID("_BTS_LodgeOrigin");
        static readonly int RoomRight=Shader.PropertyToID("_BTS_LodgeRight");
        static readonly int RoomFoot=Shader.PropertyToID("_BTS_LockerFoot");
        void HarborArt()
        {
            var sea=OceanRenderer.Active;
            float time=sea.WaveTime;
            sea.ClearLodges();
            bool visible=ViewingHarbor;
            if(moonTank!=null)UpdateMoonTank(visible);
            if(!server)
            {
                Shader.SetGlobalVector(LanternCourse.Area,Vector4.zero);
                var centre=Vector4.zero;
                if(visible && berths.TryGetValue(OwnBerth.dock,out var visited) && visited.book?.Plan is HousePlan plan)
                {
                    Vector3 o=visited.coast;
                    centre=new Vector4(o.x,o.y+plan.floor,o.z,plan.width);
                    Shader.SetGlobalVector(RoomRight,visited.Rotation*Vector3.right);
                    var at=LockerAnchor(plan);
                    Shader.SetGlobalVector(RoomFoot,new Vector4(at.x,at.z,plan.back,Race?0:1));
                }
                Shader.SetGlobalVector(RoomLight,centre);
            }
            foreach(var b in berths.Values)
            {
                if(!server && b.seat%Seats==0 && CrewFor(b.seat/Seats)?.boat is Boats.BoatPrefab vessel && vessel)
                {
                    vessel.HarborPaint(b.book.paint,b.keelDesign);
                    SetProw(vessel,b.book.Owns(5));
                    SetWayfinder(vessel,b.wayfinder);
                }
                if(b.planted)
                {
                    sea.RegisterLodge(b);
                    BuildHome(b);
                    if(visible && homesArt.TryGetValue(b.id,out var home))ShowHomeMarkers(b,home);
                    var a=homesArt[b.id];
                    SetGangway(a,b);
                    if(visible && !Race && b.id==OwnBerth.dock && b.book.loft?.regatta is >0 and <=27 &&
                       (local.Body.position-b.coast).sqrMagnitude<60*60)
                    {
                        a.lanterns??=new LanternCourse(a.root);
                        a.lanterns.Read(b.book.loft.regatta-1,time);
                    }
                    else a.lanterns?.Hide();
                    if(visible && (b.pilot || Vector3.SqrMagnitude(local.Body.position-b.coast)<10000))
                    {
                        if(!Race && a.kitchen!=null)
                        {
                            a.box?.Sort(b.book.Keepsakes);
                            a.wardrobe?.Show(this,b,Time.deltaTime);
                            var cook=GalleyView(b);
                            a.kitchen.Pose(cook,time,Time.deltaTime);
                            a.kitchen.Stock(cook,this);
                        }
                        int recipe=Race?0:b.book.loft?.cam??0;
                        if(recipe is >0 and <=27)
                        {
                            a.bird??=new PierSwallow(a.root);
                            a.bird.Read(recipe-1,time);
                        }
                        else a.bird?.Hide();
                        if(a.nextSwim<=time || a.nextSwim>time+.3f)
                        {
                            SwimTank(a,time);
                            a.weather?.Read(time);
                            a.shelter?.Act(OceanRenderer.Active.WaveTime,local.Body.position,b.greetUntil);
                            a.nextSwim=time+((local.Body.position-b.coast).sqrMagnitude>45*45?.16f:0);
                        }
                        if(legendArt!=null)
                            for(int k=0;k<7;k++)if((b.book.crowns&(1<<k))!=0)
                                legendArt.Relic(b.World(new Vector3(-3.9f+1.3f*k,a.plan.tier==1?4.48f:a.plan.floor+a.plan.tanks[0].Size.y+1.13f,a.plan.tier==1?3.39f:a.plan.face-.23f)),local.Motor.View.position,time,k,(Legend)k);
                        if(a.ship)
                        {
                            if(!server && a.lastInlay!=b.keelDesign)
                            {
                                var block=new MaterialPropertyBlock();
                                foreach(var surface in a.ship.GetComponentsInChildren<MeshRenderer>(true))
                                {
                                    surface.GetPropertyBlock(block);
                                    Boats.BoatPrefab.Stamp(block,b.keelDesign,0,b.book.vessel);
                                    surface.SetPropertyBlock(block);
                                }
                                a.lastInlay=b.keelDesign;
                            }
                            AnimateLaunch(b,a.ship,time);
                        }
                    }
                }
                if(b.active<=0 || stationsArt.TryGetValue(b.id,out var old) && old.point==b.goal)continue;
                if(old.root)Destroy(old.root);
                var site=Ruin(b);
                var prefab=site.variations[b.routeSeed%site.variations.Length];
                var landmark=Instantiate(prefab,b.goal,Quaternion.Euler(0,Heading(b)*Mathf.Rad2Deg,0),transform);
                var cache=MermaidCourt.Create("Hoard",landmark.transform);
                cache.transform.position=RelicAt(b);
                stationsArt[b.id]=(b.goal,landmark);
            }
            LinkPiers();
            expiredArt.Clear();
            foreach(var id in homesArt.Keys)
                if(!berths.ContainsKey(id))expiredArt.Add(id);
            foreach(var id in expiredArt){Destroy(homesArt[id].root.gameObject);homesArt.Remove(id);}
            ShowPlots(visible);
            if(!server)DisplayMoorings();
            expiredArt.Clear();
            foreach(var id in stationsArt.Keys)
                if(!berths.TryGetValue(id,out var b) || b.active==0)expiredArt.Add(id);
            foreach(var id in expiredArt){Destroy(stationsArt[id].root);stationsArt.Remove(id);}
        }
    }
}
