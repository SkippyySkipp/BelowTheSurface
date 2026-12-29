using UnityEngine;

namespace BelowTheSurface.Boats
{
    public sealed partial class BoatPrefab
    {
        [Header("Drive slots in shop order, starting with Tidefin")]
        [SerializeField] int[] driveSlots = {1,2,3,4,5,5,5,5,5,5,5,5,6,6,6,6,6,6};
        [SerializeField] int[] screwPrices = {500,1500,3500,6500,10000,15000};
        [SerializeField, Range(0,2)] float extraSpeed = .8f;
        [SerializeField, Min(1)] float speedLimit = 11;
        [SerializeField, Min(1)] float maxRpm = 440;
        BoatController motorController;
        internal int SlotsAt(int tier) => driveSlots.Length==0 ? 0 :
            Mathf.Clamp(driveSlots[Mathf.Min(tier,driveSlots.Length)-1],0,Mathf.Min(6,screwPrices.Length));
        internal int DriveLimit => SlotsAt(HullTier);
        internal int Installed => Mathf.Clamp(Storage.propellers,0,DriveLimit);
        internal int DrivePrice => Installed<DriveLimit ? SharedPrice(screwPrices[Installed]) : 0;
        internal float SpeedAt(int count)
        {
            if (!motorController) motorController=GetComponent<BoatController>();
            return Mathf.Min(speedLimit,motorController.PassageSpeed + extraSpeed * count);
        }
        internal string NextDriveHull()
        {
            for(int n=HullTier+1;n<=HullCount;n++) if(SlotsAt(n)>DriveLimit) return HullName(n);
            return null;
        }

        Transform bank;
        readonly Transform[] screws = new Transform[6];
        readonly Material[] driveFinish = new Material[5];
        AudioSource engine;
        ParticleSystem wash;
        float spin, lastZ;
        int fitted, stern;
        void FitDrives(int count)
        {
            if (bank) { bank.gameObject.SetActive(false); Destroy(bank.gameObject); }
            foreach (var m in driveFinish) if(m) Destroy(m);
            fitted=count;
            stern=HullTier;
            spin=0;
            lastZ=transform.position.z;
            if (count==0) return;
            var prefab=Resources.Load<GameObject>("Fleet/Propeller");
            var shader=Resources.Load<Shader>("DiveBell/Pressure");
            bank = new GameObject("Stern drives").transform;
            bank.SetParent(transform,false);
            float width=HasWorkDeck ? HalfBeam : .84f;
            float size=Mathf.Min(1.32f*width/DriveLimit, HasWorkDeck ? .86f : .47f);
            bank.localPosition=new Vector3(0,(HasWorkDeck ? -.54f : -.32f)-size*.53f,
                HasWorkDeck ? -SternLength-.04f : -2.49f);
            Color[] finish={DockPaint,new Color(.11f,.17f,.23f),DockTrim,new Color(1,.84f,.56f),DockSignal};
            for(int i=0;i<finish.Length;i++)
            {
                driveFinish[i]=new Material(shader);
                driveFinish[i].SetColor("_BaseColor",finish[i]);
                driveFinish[i].SetFloat("_Glow",i==4 ? .42f : 0);
                driveFinish[i].SetFloat("_Drive",i==4 ? 0 : 1);
                driveFinish[i].SetFloat("_Metal",i==2 || i==3 ? 1 : 0);
            }
            for(int i=0;i<count;i++)
            {
                var unit=Instantiate(prefab,bank,false).transform;
                unit.localPosition=Vector3.right*((i-(count-1)*.5f)*size*1.09f);
                unit.localScale=Vector3.one*size;
                screws[i]=unit.Find("Rotor");
                foreach(var renderer in unit.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots=renderer.sharedMaterials;
                    for(int j=0;j<slots.Length;j++)
                    {
                        var n=slots[j].name;
                        slots[j]=driveFinish[n.StartsWith("Iron")?1:n.StartsWith("Brass")?2:
                            n.StartsWith("Edge")?3:n.StartsWith("Seal")?4:0];
                    }
                    renderer.sharedMaterials=slots;
                }
            }
            engine=bank.gameObject.AddComponent<AudioSource>();
            engine.clip=Resources.Load<AudioClip>("Fleet/Screw");
            engine.volume=0;
            engine.loop=true;
            engine.spatialBlend=1;
            engine.minDistance=4;
            engine.maxDistance=30;
            engine.dopplerLevel=0;
            var trail=new GameObject("Propeller wash").transform;
            trail.SetParent(bank,false);
            trail.localPosition=Vector3.back*size*.22f;
            trail.localRotation=Quaternion.Euler(12,180,0);
            wash=trail.gameObject.AddComponent<ParticleSystem>();
            wash.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=wash.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=65;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.24f,.82f);
            main.startSize=new ParticleSystem.MinMaxCurve(.016f,.057f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.5f,2.5f);
            var shape=wash.shape;
            shape.shapeType=ParticleSystemShapeType.Box;
            shape.scale=new Vector3(size*count,.18f,.09f);
            var bubbles=wash.GetComponent<ParticleSystemRenderer>();
            bubbles.renderMode=ParticleSystemRenderMode.Mesh;
            bubbles.mesh=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            bubbles.sharedMaterial=driveFinish[4];
        }

        // Replicas already interpolate translation. No per-blade network messages.
        void LateUpdate()
        {
            if (HeadlessHull) return;
            AnimateHelm();
            int count=Installed;
            if (count!=fitted || stern!=HullTier) FitDrives(count);
            if (fitted==0 || Time.deltaTime<=0) return;
            float z=transform.position.z;
            float speed=(z-lastZ)/Time.deltaTime;
            lastZ=z;
            float load=AnchorDown>0 || Bell.Out || speed<.6f ? 0 : Mathf.Clamp01(speed/speedLimit);
            spin=Mathf.Lerp(spin,load,1-Mathf.Exp(-5*Time.deltaTime));
            if(spin<.015f)
            {
                if(engine.isPlaying) engine.Stop();
                if(wash.isPlaying) wash.Stop();
                return;
            }
            for(int i=0;i<fitted;i++)
                screws[i].Rotate(0,0,(i%2==0 ? 1 : -1)*spin*maxRpm*6*Time.deltaTime);
            engine.volume=Player.DiveAudio.Effects*.24f*spin;
            engine.pitch=.65f+.75f*spin;
            if(!engine.isPlaying) engine.Play();
            var emission=wash.emission;
            emission.rateOverTime=(18+8*count)*spin;
            if(!wash.isPlaying) wash.Play();
        }

        void OnDestroy()
        {
            oarSpray?.Dispose();
            foreach (var m in driveFinish) if(m) Destroy(m);
        }
    }
}
