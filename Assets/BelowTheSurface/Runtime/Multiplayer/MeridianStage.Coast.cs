using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class MeridianStage
    {
        MeridianHarbor harbor;
        Transform coast, boat, rotor;
        AudioSource engine;
        float power,steer;
        MeshRenderer ocean;
        Material clouds, islands;
        readonly MaterialPropertyBlock waves = new();
        readonly Vector4[] shapes = new Vector4[OceanWaveMath.ShaderWaveCount];
        readonly Vector4[] motions = new Vector4[OceanWaveMath.ShaderWaveCount];
        readonly OceanWaveMath.GerstnerWave[] trains = new OceanWaveMath.GerstnerWave[OceanWaveMath.ShaderWaveCount];

        void BuildCoast()
        {
            harbor=Resources.Load<MeridianHarbor>("LastSignal/Harbor");
            coast=Child("Coastal shelf",root.transform).transform;
            var sea=Child("Coastal Shelf • surface",coast);
            Mesh grid=OceanRenderer.SurfaceMesh(241,true,8,2.15f,1900);
            meshes.Add(grid);
            sea.AddComponent<MeshFilter>().sharedMesh=grid;
            ocean=sea.AddComponent<MeshRenderer>();
            ocean.sharedMaterial=harbor.sea;
            ocean.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var banks=Resources.Load<Texture2D>("Cumulus");
            waves.SetTexture("_BreakerFoam",Resources.Load<Texture2D>("BreakerFoam"));
            waves.SetTexture("_BTS_Banks",banks);
            waves.SetVector("_PelagicWeather",Vector4.zero);
            waves.SetFloat("_BTS_Underwater",0);
            waves.SetFloat("_TwoVessels",0);
            waves.SetVector("_FleetHull",Vector4.zero);
            lens.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
            clouds=new Material(Resources.Load<Shader>("TradeSky"));
            clouds.SetTexture("_Banks",banks);
            clouds.SetVector("_PelagicWeather",Vector4.zero);
            lens.gameObject.AddComponent<Skybox>().material=clouds;
            islands=new Material(Resources.Load<Shader>("OuterIsles"));
            islands.SetTexture("_Estuary",Resources.Load<Texture2D>("Haven/Soundings/Estuary"));
            var kit=new OuterIsles.Builder();
            void Land(Mesh mesh,Vector3 at,Vector3 size,float degrees,bool shore)
            {
                if(!meshes.Contains(mesh))meshes.Add(mesh);
                var go=Child(mesh.name,coast);
                go.transform.localPosition=at;
                go.transform.localRotation=Quaternion.Euler(0,degrees,0);
                go.transform.localScale=size;
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();
                r.sharedMaterial=islands;
                var block=new MaterialPropertyBlock();
                block.SetVector("_Island",new Vector4(shore?2:0,.26f,1,.32f));
                r.SetPropertyBlock(block);
            }
            var range=kit.Range(1);
            var peaks=kit.Range(4);
            for(int i=0;i<6;i++)
            {
                float angle=60*i+18;
                Land(i%2==0?range:peaks,Quaternion.Euler(0,angle,0)*Vector3.forward*648,
                    V(173,125+31*(i%3),454),angle-90,false);
            }
            Land(kit.Headland(0),V(94,0,137),Vector3.one*.46f,-21,true);
            Land(kit.Headland(2),V(-117,0,87),Vector3.one*.57f,24,true);
            Land(kit.Headland(3),V(137,0,-77),Vector3.one*.49f,57,true);

            // Departure retains the Tidefin atlas and water seal, with both oars stowed.
            // The imported FBX has no gameplay controller, collider or network identity.
            var hull=Object.Instantiate(harbor.tidefin,coast,false);
            foreach(var tr in hull.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=Layer;
            if(props.TryGetValue("Wheel",out var wheel))
            {
                wheel.SetParent(hull.transform,false);
                props["Binnacle"].SetParent(hull.transform,false);
            }
            boat=hull.transform;
            boat.localScale=Vector3.one*1.3f;
            var drive=Object.Instantiate(Resources.Load<GameObject>("Fleet/Propeller"),boat,false).transform;
            drive.localPosition=V(0,-.57f,-2.49f);
            drive.localScale=Vector3.one*.47f;
            rotor=drive.Find("Rotor");
            foreach(var tr in drive.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=Layer;
            foreach(var renderer in drive.GetComponentsInChildren<MeshRenderer>())
            {
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    string n=slots[i].name;
                    slots[i]=Paint(n.StartsWith("Iron")?"Ink":n.StartsWith("Brass")?"Gold":
                        n.StartsWith("Edge")?"Wax":n.StartsWith("Seal")?"Ice":"Sea");
                }
                renderer.sharedMaterials=slots;
            }
            engine=root.AddComponent<AudioSource>();
            engine.clip=Resources.Load<AudioClip>("Fleet/Screw");
            engine.volume=0;
            engine.loop=true;
        }

        // Smooth acceleration integrated analytically so seeking/pausing never changes the wake.
        static float Run(float elapsed)
        {
            float u=Clamp01(elapsed/4);
            return 4.6f*(4*u*u*u*(1-.5f*u)+Max(0,elapsed-4));
        }

        void Sail(int chapter,float t,bool surface,bool desk)
        {
            lens.clearFlags=surface?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
            lens.farClipPlane=surface?1640:155;
            power=0;
            if(!coast)return;
            coast.gameObject.SetActive(surface);
            if(!surface)return;
            bool home=chapter==5;
            float elapsed=home?(t-155)*.44f+4:chapter==0?(t<55?t-47:t-115):0;
            float distance=Run(elapsed);
            float throttle=SmoothStep(0,1,Clamp01(elapsed/4));
            power=desk?0:throttle;
            engine.pitch=.65f+.75f*power;
            if(rotor)rotor.localRotation=Quaternion.Euler(0,0,430*distance);
            // Clear the pier first. Integrate the same lateral slope that sets hull heading.
            float u=Clamp01((distance-7)/10);
            float turn=SmoothStep(0,1,u);
            float yaw=Atan(.344f*turn)*Rad2Deg;
            float offset=.344f*(10*u*u*u*(1-.5f*u)+Max(0,distance-17));
            var p=V(4.39f+offset,0,.28f+distance);
            var q=Quaternion.Euler(0,yaw,0);
            float clock=t+12;
            var shelf=harbor.shelf;
            float Level(float x,float z)=>OceanWaveMath.Sample(shelf,p+q*V(x,0,z),clock,1).height;
            float fore=Level(0,2.64f), aft=Level(0,-2.64f);
            float left=Level(-1,0), right=Level(1,0);
            p.y=(fore+aft+left+right+Level(0,0))*.2f+.058f;
            float pitch=Atan2(aft-fore,5.28f)*Rad2Deg*.74f-1.7f*throttle;
            float roll=Atan2(right-left,2)*Rad2Deg*.56f+1.7f*Sin(turn*PI);
            boat.localPosition=p;
            boat.localRotation=q*Quaternion.Euler(pitch,0,roll);
            boat.gameObject.SetActive(!desk);
            steer=25*Sin(turn*PI)+3*Sin(.84f*t);
            bool pilot=chapter==0 && (t>=115 || t>=48 && t<55) || home;
            var axle=V(0,.81f,.475f);
            Place("Binnacle",pilot,axle);
            Place("Wheel",pilot,axle);
            if(pilot)props["Wheel"].localRotation=Quaternion.Euler(0,0,-steer);
            ocean.transform.localPosition=V(Round(p.x/8)*8,shelf.waterLevel,Round(p.z/8)*8);
            OceanRenderer.BindSurface(shelf,waves,true,clock,0,trains,shapes,motions,1);
            waves.SetMatrix("_CockpitWorldToLocal",desk?Matrix4x4.zero:boat.worldToLocalMatrix);
            waves.SetVector("_DepartureWake",new Vector4(throttle,distance,0,0));
            float twilight=chapter==4?.92f:chapter==1?.37f:home?.46f:.23f;
            var horizon=Color.Lerp(new Color(.51f,.85f,1),new Color(1.15f,.48f,.24f),twilight);
            var zenith=Color.Lerp(new Color(.016f,.21f,.66f),new Color(.094f,.11f,.32f),twilight);
            var light=new Vector4(1-.22f*twilight,twilight,0,1);
            clouds.SetVector("_SkyClock",new Vector4(clock,light.x,light.y,0));
            clouds.SetVector("_ToSun",V(-.32f,.19f,1).normalized);
            clouds.SetVector("_Horizon",horizon);
            clouds.SetVector("_Zenith",zenith);
            islands.SetVector("_BTS_SurfaceLight",light);
            islands.SetVector("_BTS_SkyTint",horizon);
            waves.SetVector("_BTS_SurfaceLight",light);
            waves.SetVector("_BTS_SkyTint",horizon);
            ocean.SetPropertyBlock(waves);
        }
    }
}
