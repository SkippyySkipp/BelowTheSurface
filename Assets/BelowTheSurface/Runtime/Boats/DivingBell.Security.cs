using UnityEngine;
using UnityEngine.InputSystem;
using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Boats
{
    internal sealed partial class DivingBell
    {
        [System.Serializable]
        internal class Surveillance
        {
            public int owner, channel;
            public int[] aim = new int[10];
            public int[] beam = new int[4];
            public bool dark, under;
        }
        internal Surveillance Security = new();
        float lease;
        readonly Transform[] heads = new Transform[10];
        readonly Light[] spots = new Light[4];
        Light warm, porch, below;
        GameObject screen;
        Camera sensor;
        RenderTexture feed;
        Material video;
        bool watching, exiting;
        internal bool Watching => watching;
        int selected;
        float yaw, tilt, zoom = 66, nextFrame, nextSend;
        PlayerInventory viewerInventory;
        BoatTestPlayer viewerMotor;
        FishingProfile viewerProfile;
        UnderwaterEnvironment environment;
        static readonly string[] Titles = { "ENTRANCE","KEEL","AFT","PORT","STARBOARD","TETHER","LIGHT 1","LIGHT 2","LIGHT 3","LIGHT 4" };
        static readonly Vector3[] Positions = {
            new(0,1.77f,7.13f),new(0,-4.93f,0),new(0,1.76f,-4.45f),
            new(-4.43f,1.79f,0),new(4.43f,1.79f,0),new(0,7.1f,.31f)
        };
        static readonly float[] Bearings = { 0,0,180,-90,90,0,45,135,225,315 };
        static readonly float[] Inclines = { 51,90,16,16,16,26,28,28,28,28 };

        internal void ReleaseMonitor()
        {
            Security.owner = 0;
            Security.channel = 0;
        }

        internal void ValidateMonitor(int id,bool present)
        {
            if (Security.owner == id && (!present || Time.unscaledTime > lease)) ReleaseMonitor();
        }

        internal bool Control(BoatPrefab boat,int id,string action,int value)
        {
            if (!Ready || id <= 0 || !boat.HasBell) return false;
            if (action == "screen")
            {
                if (value == 0 && Security.owner == id) { ReleaseMonitor(); return true; }
                if (value != 1 || Security.owner != 0 && Security.owner != id) return false;
                Security.owner = id;
                lease = Time.unscaledTime + 2;
                return true;
            }
            if (Security.owner != id) return false;
            if (action == "aim")
            {
                if (value < 0) return false;
                int i = value / 1000000, packed = value%1000000;
                if (i >= 10 || (i>=6 ? boat.UnderLevel < 3 : i>=boat.CameraCount) ||
                    packed/1000 > 240 || packed%1000 > 140) return false;
                Security.aim[i] = packed;
                Security.channel = i;
                lease = Time.unscaledTime + 2;
                return true;
            }
            if (action != "relay") return false;
            if (value == 0) Security.dark = !Security.dark;
            else if (value == 1 && boat.UnderLevel > 0) Security.under = !Security.under;
            else if (value >= 2 && value <= 5 && boat.UnderLevel == 3)
                Security.beam[value-2] = (Security.beam[value-2]+1)%3;
            else return false;
            return true;
        }

        Light Lamp(Transform parent,Vector3 at,Color tint,float reach,float gain,float angle=0)
        {
            var light = new GameObject("Nautilus luminaire").AddComponent<Light>();
            light.transform.SetParent(parent,false);
            light.transform.localPosition = at;
            light.color = tint;
            light.type = angle == 0 ? LightType.Point : LightType.Spot;
            if (angle>0) light.spotAngle = angle;
            light.range = reach;
            light.intensity = gain;
            light.shadows = LightShadows.None;
            return light;
        }

        Mesh beamMesh;
        readonly Transform[] cones=new Transform[4];
        void MakeBeams()
        {
            const int sides=14;
            var points=new Vector3[sides*2];
            var uv=new Vector2[sides*2];
            var tris=new int[sides*6];
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                var v=Quaternion.Euler(0,0,i*360f/sides)*Vector3.right;
                points[i]=v*.018f;
                points[i+sides]=v+Vector3.forward;
                uv[i+sides]=Vector2.up;
                int k=i*6;
                tris[k]=i; tris[k+1]=j; tris[k+2]=j+sides;
                tris[k+3]=i; tris[k+4]=j+sides; tris[k+5]=i+sides;
            }
            beamMesh=new Mesh { name="Scattering volume",vertices=points,uv=uv,triangles=tris };
            beamMesh.RecalculateNormals();
            var mat=Finish("Glass_87DFFF");
            mat.SetFloat("_Beam",1);
            for(int i=0;i<4;i++)
            {
                var cone=cones[i]=new GameObject("Shaft",typeof(MeshFilter),typeof(MeshRenderer)).transform;
                cone.SetParent(spots[i].transform,false);
                cone.GetComponent<MeshFilter>().sharedMesh=beamMesh;
                cone.GetComponent<MeshRenderer>().sharedMaterial=mat;
            }
        }

        void InstallSecurity()
        {
            var t=model.transform;
            for(int i=0;i<heads.Length;i++)
            {
                bool projector=i>=6;
                var source=t.Find(projector ? "GEO-Projector" : "GEO-Optic");
                var h=heads[i] = i==0 || i==6 ? source : Object.Instantiate(source,t,false);
                h.name = (projector?"GEO-Projector":"GEO-Optic") + (i==0 || i==6 ? "" : " "+i);
                h.GetComponent<Renderer>().ResetLocalBounds();
                var radial = Quaternion.Euler(0,Bearings[i],0)*Vector3.forward;
                h.localPosition=projector ? radial*4.39f + Vector3.up*2.24f : Positions[i];
                if (projector) spots[i-6]=Lamp(h,Vector3.forward*.29f,new(.72f,.92f,1),20,5,43);
            }
            MakeBeams();
            warm=Lamp(t,new(0,2.8f,0),new(1,.82f,.59f),6,2.8f);
            porch=Lamp(t,new(0,.84f,7.53f),new(.48f,.94f,1),4,1.3f);
            below=Lamp(t,new(0,-4.82f,0),new(.37f,.86f,1),14,5,107);
            below.transform.localRotation=Quaternion.Euler(90,0,0);
            screen=Fitting("Live monitor",PrimitiveType.Quad,new(0,.245f,0),new(1.064f,.652f,1),"Gear_071420");
            screen.transform.localRotation=Quaternion.Euler(0,2.89f*Mathf.Rad2Deg,0);
            screen.transform.localPosition+=screen.transform.forward*3.544f;
            screen.SetActive(false);
        }

        void SecurityPose(BoatPrefab boat)
        {
            int level=boat.UnderLevel;
            for(int i=0;i<heads.Length;i++)
            {
                bool installed=Ready && (i>=6 ? level==3 : i<boat.CameraCount);
                var head=heads[i];
                if (installed!=head.gameObject.activeSelf) head.gameObject.SetActive(installed);
                if (!installed) continue;
                int aim=Security.aim[i];
                float y=aim==0 ? 0 : aim/1000-120;
                float p=aim==0 ? 0 : aim%1000-70;
                if(watching && i==selected) { y=yaw; p=tilt; }
                head.localRotation=Quaternion.Euler(Mathf.Clamp(Inclines[i]+p,-72,112),Bearings[i]+y,0);
                if (i<6) continue;
                int mode=Security.beam[i-6];
                var lamp=spots[i-6];
                lamp.enabled=mode>0;
                cones[i-6].gameObject.SetActive(mode>0 && (!DiveDisplay.Active || DiveDisplay.Active.GraphicsQuality>0));
                cones[i-6].localScale=mode==2 ? new(5.1f,5.1f,24) : new(6.09f,6.09f,14);
                lamp.range=mode==2 ? 39 : 23;
                lamp.spotAngle=mode==2 ? 24 : 47;
                lamp.intensity=boat.searchIntensity*(mode==2 ? 2 : 1);
            }
            warm.enabled=Ready && !Security.dark;
            warm.intensity=boat.cabinIntensity;
            porch.enabled=Ready;
            below.enabled=Ready && Security.under && level>0;
            below.intensity=boat.searchIntensity*(1+.6f*level);
            below.range=10+6*level;
            below.spotAngle=85+17*level;
            float glow=Security.dark ? .05f : 1.32f;
            Finish("Glow_FFF2BA").SetFloat("_Glow",glow);
        }

        void Switch(int i)
        {
            selected=i;
            int aim=Security.aim[i];
            yaw=aim==0 ? 0 : aim/1000-120;
            tilt=aim==0 ? 0 : aim%1000-70;
            nextSend=nextFrame=0;
            DiveAudio.Play("Click",.26f);
        }

        void CloseScreen(bool notify)
        {
            if (!watching) return;
            exiting=notify;
            watching=false;
            if (viewerInventory) viewerInventory.MenuOpen=false;
            if (viewerMotor) viewerMotor.SetMenuOpen(false);
            if (notify && viewerProfile) viewerProfile.RequestEquipment("screen",0);
        }

        internal void Monitor(FishingProfile profile,BoatTestPlayer motor,PlayerInventory inventory,PlayerHealth health)
        {
            if (!model || !Ready || !profile || health.IsDead)
            {
                CloseScreen(false);
                if (screen) screen.SetActive(false);
                return;
            }
            bool owns=motor.CabinSeat>0 && Security.owner==motor.CabinSeat;
            if (watching && (!owns || !profile.AtComputer)) CloseScreen(owns);
            if (!owns) exiting=false;
            if (!watching && !exiting && owns && profile.AtComputer && !inventory.MenuOpen)
            {
                viewerProfile=profile;
                viewerMotor=motor;
                viewerInventory=inventory;
                motor.SetMenuOpen(true);
                inventory.MenuOpen=true;
                watching=true;
                Switch(0);
            }
            if (watching)
            {
                var keys=Keyboard.current;
                var mouse=Mouse.current;
                if (keys?.escapeKey.wasPressedThisFrame==true) { CloseScreen(true); return; }
                int count=profile.Boat.CameraCount;
                if (keys?.aKey.wasPressedThisFrame==true) Switch((selected+count-1)%count);
                if (keys?.dKey.wasPressedThisFrame==true) Switch((selected+1)%count);
                if (mouse!=null)
                {
                    Vector2 delta=mouse.delta.ReadValue();
                    yaw=Mathf.Clamp(yaw+delta.x*.15f,-119,119);
                    tilt=Mathf.Clamp(tilt-delta.y*.15f,-69,69);
                    zoom=Mathf.Clamp(zoom-mouse.scroll.ReadValue().y*.07f,22,84);
                }
                if (Time.unscaledTime>=nextSend)
                {
                    nextSend=Time.unscaledTime+.15f;
                    profile.RequestEquipment("aim",selected*1000000+Mathf.RoundToInt(yaw+120)*1000+Mathf.RoundToInt(tilt+70));
                }
            }
            bool visible=profile.InCabin && Vector3.Dot(motor.View.forward,screen.transform.position-motor.View.position)>0;
            screen.SetActive(visible && !watching);
            if ((!watching && !visible) || Time.unscaledTime<nextFrame) return;
            nextFrame=Time.unscaledTime+(watching ? .033f : .095f);
            if (!sensor)
            {
                environment=Object.FindAnyObjectByType<UnderwaterEnvironment>();
                sensor=new GameObject("Local habitat video").AddComponent<Camera>();
                sensor.enabled=false;
                sensor.transform.SetParent(model.transform,false);
                sensor.nearClipPlane=.057f;
                sensor.farClipPlane=78;
                sensor.clearFlags=CameraClearFlags.SolidColor;
                sensor.backgroundColor=new Color(.027f,.107f,.158f);
                sensor.allowHDR=false;
                sensor.allowMSAA=false;
                video=new Material(shader);
                video.SetFloat("_Monitor",1);
                screen.GetComponent<Renderer>().sharedMaterial=video;
            }
            int width=watching ? (DiveDisplay.Active && DiveDisplay.Active.GraphicsQuality==0 ? 640 : 1024) : 320;
            if (!feed || feed.width!=width)
            {
                if (feed) {sensor.targetTexture=null; feed.Release(); Object.Destroy(feed);}
                feed=new RenderTexture(width,width*9/16,24);
                sensor.targetTexture=feed;
                video.SetTexture("_Video",feed);
            }
            var source=heads[watching ? selected : 0];
            sensor.transform.SetPositionAndRotation(source.position+source.forward*.35f,source.rotation);
            sensor.fieldOfView=watching ? zoom : 74;
            // Restrict underwater haze to this rendering pass even in a dry habitat.
            bool fog=RenderSettings.fog;
            var oldColor=RenderSettings.fogColor;
            float density=RenderSettings.fogDensity;
            var mode=RenderSettings.fogMode;
            try
            {
                RenderSettings.fog=true;
                RenderSettings.fogMode=FogMode.ExponentialSquared;
                RenderSettings.fogColor=sensor.backgroundColor;
                RenderSettings.fogDensity=.047f;
                sensor.Render();
            }
            finally
            {
                RenderSettings.fog=fog;
                RenderSettings.fogMode=mode;
                RenderSettings.fogDensity=density;
                RenderSettings.fogColor=oldColor;
            }
        }

        internal void DrawSecurity(BoatPrefab boat)
        {
            if (!watching || !feed || !viewerProfile) return;
            float w=Screen.width, h=Screen.height;
            var previous=GUI.color;
            if (Time.time<shockUntil) GUI.color=new Color(.64f,.72f,.81f,.84f);
            GUI.DrawTexture(new Rect(0,0,w,h),feed,ScaleMode.ScaleAndCrop);
            var loss=boat.Condition.loss;
            GUI.Label(new Rect(24,71,w-48,26),$"GLASS    01  {100-loss[0]}%      02  {100-loss[1]}%      03  {100-loss[2]}%      04  {100-loss[3]}%");
            GUI.color=new Color(.005f,.032f,.057f,.91f);
            GUI.DrawTexture(new Rect(0,0,w,64),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0,h-78,w,78),Texture2D.whiteTexture);
            GUI.color=new Color(.22f,1,.86f);
            GUI.DrawTexture(new Rect(0,63,w,2),Texture2D.whiteTexture);
            GUI.Label(new Rect(24,11,w-240,26),$"NAUTILUS    /    {Titles[selected]}      {Depth:0} m       LOCK  {(Lock.Busy?"BUSY":"CLEAR")}       {Status(boat)}");
            GUI.Label(new Rect(24,34,w-80,24),$"LIVE     {(environment ? environment.HabitatClock : "")}      A / D switch     Mouse to aim     Scroll to zoom     Esc to close");
            GUI.color=Color.white;
            if (GUI.Button(new Rect(w-122,13,100,36),"Exit")) CloseScreen(true);
            int count=boat.CameraCount;
            float width=Mathf.Min(142,(w-40)/Mathf.Max(6,count));
            for(int i=0;i<count;i++)
                if(GUI.Button(new Rect(16+i*width,h-70,width-4,28),$"{i+1:00}   {Titles[i]}")) Switch(i);
            if(GUI.Button(new Rect(16,h-37,width-4,28),Security.dark ? "Cabin on" : "Cabin off")) viewerProfile.RequestEquipment("relay",0);
            if (boat.UnderLevel>0 && GUI.Button(new Rect(16+width,h-37,width-4,28),Security.under ? "Glow off" : "Glow on")) viewerProfile.RequestEquipment("relay",1);
            if (boat.UnderLevel==3)
                for(int i=0;i<4;i++)
                {
                    string mode=Security.beam[i] switch {1=>"On",2=>"High",_=>"Off"};
                    if(GUI.Button(new Rect(16+width*(i+2),h-37,width-4,28),$"Lamp {i+1}   {mode}"))
                    {
                        Switch(6+i);
                        viewerProfile.RequestEquipment("relay",i+2);
                    }
                }
            GUI.color=previous;
        }

        void DisposeSecurity()
        {
            CloseScreen(false);
            if(sensor) sensor.targetTexture=null;
            if(feed) { feed.Release(); Object.Destroy(feed); }
            if(video) Object.Destroy(video);
            if(beamMesh) Object.Destroy(beamMesh);
        }
    }
}
