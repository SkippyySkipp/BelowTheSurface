using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    internal sealed partial class DivingBell
    {
        GameObject model, cable, water;
        Transform innerPull, outerPull;
        AnimationClip innerRunner, outerRunner, cradle;
        MeshRenderer[] surfaces;
        BoxCollider innerDoor, outerDoor;
        Collider[] solids;
        Renderer[] indicators;
        readonly Dictionary<string, Material> palette = new();
        MaterialPropertyBlock block;
        Shader shader;
        Material hullPaint;
        float displayedDepth, previousPack = -1, innerZip, outerZip;
        bool missing;
        static bool Headless => SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        static readonly int Pack = Shader.PropertyToID("_Pack"), Zip = Shader.PropertyToID("_Zip");

        Material Finish(string name)
        {
            if (palette.TryGetValue(name, out var existing)) return existing;
            var mat = new Material(shader) { name = name };
            ColorUtility.TryParseHtmlString("#" + name.Substring(name.LastIndexOf('_') + 1), out Color tint);
            if (name.StartsWith("Glass") || name.StartsWith("Water"))
            {
                bool surface = name.StartsWith("Water");
                tint.a = surface ? .63f : .22f;
                if (name == "Glass_174B61") mat.SetFloat("_Pane",1);
                mat.SetFloat("_Write", 0);
                mat.SetFloat("_Water", surface ? 1 : 0);
                mat.renderQueue = surface ? 3001 : 3000;
            }
            mat.SetColor("_BaseColor", tint);
            if (name.StartsWith("Paint") && hullPaint)
            {
                mat.SetFloat("_Paint",1);
                mat.SetTexture("_BaseMap",hullPaint.GetTexture("_BaseMap"));
                mat.SetTexture("_BumpMap",hullPaint.GetTexture("_BumpMap"));
            }
            mat.SetFloat("_Weave",name.Contains("Weave") ? 1 : 0);
            mat.SetFloat("_Timber",name.Contains("Timber") ? 1 : 0);
            mat.SetFloat("_Metal",name.Contains("Brass") ? 1 : 0);
            mat.SetFloat("_Line",name.StartsWith("Line") ? 1 : 0);
            mat.SetFloat("_Monitor",name.StartsWith("Monitor") ? 1 : 0);
            mat.SetFloat("_Bulb",name.StartsWith("Lens") ? 1 : name.StartsWith("Keel") || name=="Glow_FFF2BA" ? 2 : 0);
            mat.SetFloat("_Glow", name.StartsWith("Lens") ? 2.4f : name.StartsWith("Glow") ? 1.32f : 0);
            palette.Add(name, mat);
            return mat;
        }

        BoxCollider Solid(Vector3 center, Vector3 size, float yaw = 0)
        {
            var t = new GameObject("Habitat boundary").transform;
            t.SetParent(model.transform, false);
            t.localPosition = center;
            t.localRotation = Quaternion.Euler(0,yaw,0);
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.size = size;
            return c;
        }

        GameObject Fitting(string name, PrimitiveType type, Vector3 at, Vector3 size, string finish)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.GetComponent<Collider>().enabled = false;
            obj.transform.SetParent(model.transform, false);
            obj.transform.localPosition = at;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = Finish(finish);
            return obj;
        }

        Transform sleeve, mount;
        AudioSource zipper, winch;
        ParticleSystem bubbles;
        int lastPump, lastDirection;
        internal bool PullingTab(int id, out Vector3 target)
        {
            target = default;
            if (id <= 0 || !model || id != Lock.owner || !(Lock.inner > 0 && Lock.inner < 1 || Lock.outer > 0 && Lock.outer < 1)) return false;
            var tab = Lock.inner > 0 ? innerPull : outerPull;
            target = tab.TransformPoint(0,-.12f,0);
            return true;
        }

        void Equip()
        {
            sleeve = model.transform.Find("GEO-Sleeve");
            mount = model.transform.Find("GEO-Mount");
            AudioSource Loop(string clip)
            {
                var source = new GameObject(clip).AddComponent<AudioSource>();
                source.transform.SetParent(model.transform,false);
                source.clip = Resources.Load<AudioClip>("DiveSounds/"+clip);
                source.spatialBlend = 1;
                source.playOnAwake = false;
                source.minDistance = 2;
                source.maxDistance = 16;
                source.dopplerLevel = 0;
                source.loop = true;
                source.rolloffMode = AudioRolloffMode.Linear;
                return source;
            }
            zipper = Loop("SealZip");
            winch = Loop("LiftRatchet");
            bubbles = new GameObject("Equalization vents").AddComponent<ParticleSystem>();
            bubbles.transform.SetParent(model.transform,false);
            bubbles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = bubbles.main;
            main.playOnAwake = false;
            main.startLifetime = .93f;
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.018f,.064f);
            main.maxParticles = 44;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = bubbles.emission;
            emission.enabled = false;
            var shape = bubbles.shape;
            shape.enabled = false;
            var renderer = bubbles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.sharedMaterial = Finish("Glass_9BEAFF");
        }

        float nextBubble;
        void Effects(BoatPrefab boat)
        {
            float gain = Player.DiveAudio.Effects;
            bool zip = PullingTab(Lock.owner,out var pos);
            if (zip)
            {
                zipper.transform.position = pos;
                zipper.volume = gain * (Lock.water == 1 ? .26f : .54f);
                zipper.pitch = Mathf.Clamp(1.55f / boat.unzipSeconds,.5f,2);
                if (!zipper.isPlaying && gain > 0) zipper.Play();
            }
            else if (zipper.isPlaying) zipper.Stop();
            winch.transform.position = mount.position;
            winch.volume = .38f*gain;
            if (Direction != lastDirection)
            {
                lastDirection = Direction;
                if (Direction == 0) winch.Stop();
                else if (gain > 0) winch.Play();
                Player.DiveAudio.Play("PressureVent",.36f,model.transform.position);
            }
            if (lastPump != Lock.pump)
            {
                lastPump = Lock.pump;
                Player.DiveAudio.Play(lastPump != 0 ? "PressureVent" : "Breaker",.5f,water.transform.position);
                if (lastPump != 0) Player.DiveAudio.Play("Bubbles",.29f,water.transform.position);
            }
            if (Lock.pump != 0 && Time.time >= nextBubble)
            {
                nextBubble = Time.time+.082f;
                for (int i=0;i<4;i++)
                {
                    var e = new ParticleSystem.EmitParams {
                        position = new Vector3((i%2==0 ? -.94f : .94f)+.08f*Mathf.Sin(i+Time.time*7),-1.12f,i<2 ? 4.88f : 6.69f),
                        velocity = new Vector3(-.26f*Mathf.Cos(i+Time.time*10),1.37f,.14f),
                        startLifetime = Mathf.Min(.98f,1.5f*Lock.water)
                    };
                    bubbles.Emit(e,1);
                }
            }
        }

        GameObject floodPlane;
        readonly Renderer[] ports = new Renderer[4];
        readonly int[] losses = {-1,-1,-1,-1};
        float shockUntil, nextJet, nextAlarm, nextTap;
        static readonly int Loss = Shader.PropertyToID("_Loss");

        void InstallDamage()
        {
            floodPlane=Fitting("Pressure surge",PrimitiveType.Cylinder,Vector3.zero,Vector3.one,"Water_38BED9");
            floodPlane.SetActive(false);
            for(int i=0;i<4;i++) ports[i]=model.transform.Find("GEO-Window"+i).GetComponent<Renderer>();
        }

        void DamageEffects(BoatPrefab boat,float pack)
        {
            var shell=boat.Condition;
            if (Repairer>0 && RepairWindow>=0 && Time.time>=nextTap)
            {
                nextTap=Time.time+.68f;
                Player.DiveAudio.Play("Click",.48f,Window(boat,RepairWindow));
            }
            for(int i=0;i<4;i++)
            {
                int amount=shell.loss[i];
                if (amount!=losses[i])
                {
                    if (losses[i]>=0 && amount>losses[i])
                    {
                        shockUntil=Time.time+1.2f;
                        Player.DiveAudio.Play(amount==100 ? "GlassFail" : amount>=50 ? "GlassSplit" : "GlassCraze",.79f,Window(boat,i));
                        Player.DiveAudio.Play(amount==100?"Implosion":"HullStress",.69f,Window(boat,i));
                    }
                    losses[i]=amount;
                }
                if(pack==0)
                {
                    ports[i].enabled=amount<100;
                    if (amount>=74 && amount<100 && Time.time>=nextJet && !Wreck)
                    {
                        var origin=model.transform.InverseTransformPoint(Window(boat,i));
                        var e=new ParticleSystem.EmitParams {
                            position=origin*.97f,
                            velocity=-origin*.63f+Vector3.up*Mathf.Sin(Time.time*13),
                            startLifetime=.52f
                        };
                        bubbles.Emit(e,2);
                    }
                }
                block.Clear();
                block.SetFloat(Pack,pack);
                block.SetFloat(Loss,amount*.01f);
                ports[i].SetPropertyBlock(block);
            }
            block.Clear();
            if (Time.time>=nextJet) nextJet=Time.time+.075f;
            if (Wreck || shell.Worst>=75 || Time.time<shockUntil)
            {
                warm.enabled=pack==0;
                warm.color=new Color(1,.09f,.015f);
                warm.intensity=boat.cabinIntensity*(.86f+.68f*Mathf.Sin(Time.time*11));
                if (Time.time>=nextAlarm && pack==0)
                {
                    nextAlarm=Time.time+2.3f;
                    Player.DiveAudio.Play("Pulse",.83f,model.transform.position);
                    Player.DiveAudio.Play("Bubbles",.4f,Window(boat,shell.breach));
                }
            }
            else warm.color=new Color(1,.82f,.59f);
            bool show=Wreck && Ingress>0 && Ingress<1 && pack==0;
            if (show!=floodPlane.activeSelf) floodPlane.SetActive(show);
            if (show)
            {
                float height=Mathf.Lerp(-1.29f,4.39f,Ingress);
                float diameter=2*Mathf.Sqrt(Mathf.Max(.01f,4.41f*4.41f-height*height));
                floodPlane.transform.localPosition=Vector3.up*height;
                floodPlane.transform.localScale=new(diameter,.009f,diameter);
            }
        }

        MeshCollider envelope;
        BoxCollider plug;

        // Same 16 gores and latitudes as DiveBell/build.py, including the glass.
        // A shared grid seals the pole and sector seams. Only the zipper throat is open.
        void FitShell()
        {
            const int slices=64, rows=28;
            var points=new Vector3[slices*(rows-1)+2];
            var faces=new System.Collections.Generic.List<int>(slices*rows*12);
            int Index(int x,int y) => y==0 ? 0 : y==rows ? points.Length-1 : 1+(y-1)*slices+x%slices;
            void Triangle(int a,int b,int c)
            {
                if(a==b || b==c || a==c) return;
                faces.Add(a);faces.Add(b);faces.Add(c);
                faces.Add(c);faces.Add(b);faces.Add(a);
            }
            const float radius=4.485f;
            float low=Mathf.Asin(-1.3f/radius), high=Mathf.Asin(1.32f/radius);
            for(int y=0;y<=rows;y++)
            {
                float lat=y<=11 ? Mathf.Lerp(-Mathf.PI/2,low,y/11f) :
                    y<17 ? Mathf.Lerp(low,high,(y-11)/6f) : Mathf.Lerp(high,Mathf.PI/2,(y-17)/11f);
                for(int x=0;x<slices;x++)
                {
                    float a=(x-2)*2*Mathf.PI/slices;
                    points[Index(x,y)] = radius * new Vector3(Mathf.Sin(a)*Mathf.Cos(lat),Mathf.Sin(lat),Mathf.Cos(a)*Mathf.Cos(lat));
                    if(y==rows || x<4 && y>=11 && y<17) continue;
                    int i=Index(x,y),j=Index(x+1,y),k=Index(x,y+1),l=Index(x+1,y+1);
                    Triangle(i,j,k);
                    Triangle(j,l,k);
                }
            }
            var mesh=new Mesh{name="Nautilus pressure shell",vertices=points};
            mesh.SetTriangles(faces,0);
            var shell=new GameObject("Glass and envelope").transform;
            shell.SetParent(model.transform,false);
            envelope=shell.gameObject.AddComponent<MeshCollider>();
            envelope.sharedMesh=mesh;
            plug=Solid(new(0,0,4.31f),new(1.94f,2.78f,.32f));
            plug.transform.SetParent(shell,false);
            plug.enabled=false;
        }

        // Columns correspond to pressure, lowering, retrieval and illumination.
        // Cache the authored mesh roots once. Folding still updates inactive renderers.
        readonly Transform[,] modules = new Transform[4,3];
        readonly int[] installedTiers = new int[4];
        void InstallModules(Transform root)
        {
            string[] shells = { "Belt","Ballast","Crown" };
            for (int i=0;i<3;i++)
            {
                modules[0,i]=root.Find("GEO-"+shells[i]);
                modules[1,i]=root.Find("GEO-Pump"+(i+1));
                modules[2,i]=root.Find("GEO-Reel"+(i+1));
                modules[3,i]=root.Find("GEO-Optic"+(i+1));
            }
            System.Array.Fill(installedTiers,-1);
        }

        void FitModules(BoatPrefab boat)
        {
            for (int track=0;track<4;track++)
            {
                int count=track==3 ? boat.UnderLevel : boat.HabitatTier(track)-1;
                if (installedTiers[track]==count) continue;
                for (int i=0;i<3;i++) modules[track,i].gameObject.SetActive(i<count);
                installedTiers[track]=count;
                if (track==0)
                {
                    block.Clear();
                    block.SetFloat("_Grade",count+1);
                    sleeve.GetComponent<Renderer>().SetPropertyBlock(block);
                    block.Clear();
                }
            }
        }

        void Assemble(BoatPrefab boat)
        {
            var source = boat.RiggingSource;
            hullPaint = source ? source.sharedMaterial : null;
            var asset = Resources.Load<GameObject>("DiveBell/Nautilus");
            shader = Resources.Load<Shader>("DiveBell/Pressure");
            innerRunner = Resources.Load<AnimationClip>("DiveBell/InnerRunner");
            outerRunner = Resources.Load<AnimationClip>("DiveBell/OuterRunner");
            cradle = Resources.Load<AnimationClip>("DiveBell/Cradle");
            if (!asset || (!Headless && (!shader || !innerRunner || !outerRunner || !cradle)))
            {
                missing = true;
                Debug.LogError("Missing Nautilus mesh, motion clip, or pressure shader.");
                return;
            }
            model = Object.Instantiate(asset);
            model.name = "Nautilus • inflatable habitat";
            var t = model.transform;
            if (!cabins.Contains(this)) cabins.Add(this);
            if (!Headless)
            {
                block = new MaterialPropertyBlock();
                surfaces = model.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var renderer in surfaces)
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = Finish(materials[i].name);
                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.localBounds = new Bounds(Vector3.up, Vector3.one*18);
                }
            }
            FitShell();
            // Independent kinematic body, never part of the boat's mass or deck contacts.
            var body = model.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            if (!Headless)
            {
                Equip();
                InstallModules(t);
                InstallLighting();
                InstallDamage();
            }
            innerPull = t.Find("GEO-InnerPull");
            outerPull = t.Find("GEO-OuterPull");
            innerDoor = Solid(new(0,-.1f,CabinLock.Inner), new(1.98f,2.7f,.086f));
            outerDoor = Solid(new(0,-.1f,CabinLock.Outer), new(1.98f,2.7f,.086f));
            Solid(new(0,-1.39f,5.64f),new(2.51f,.18f,3.46f));
            Solid(new(0,1.18f,5.65f),new(2.4f,.28f,3.44f));
            foreach (float side in new[]{-1f,1f})
                Solid(new(1.07f*side,-.08f,5.65f),new(.43f,2.7f,3.44f));
            // Inscribed strips keep the collision floor inside the round shell.
            for (int i = -8; i <= 8; i++)
            {
                float z = i*.5f;
                Solid(new(0,-1.39f,z),new(2*Mathf.Sqrt(18.42f-z*z),.18f,.504f));
            }
            foreach (float a in new[]{1.73f,-1.73f,2.89f,-.63f,-2.94f})
            {
                bool med = a == -2.94f;
                Solid(new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(med?3.21f:3.51f)-Vector3.up*.63f,
                    med ? new(1,1,2.11f) : new(1.24f,1.42f,.84f),a*Mathf.Rad2Deg);
            }
            solids = System.Array.FindAll(model.GetComponentsInChildren<Collider>(),c=>c.enabled);
            if (Headless)
            {
                displayedDepth = Depth;
                return;
            }
            cable = Fitting("Lift cable",PrimitiveType.Cylinder,Vector3.zero,Vector3.one,"Line_192737");
            water = Fitting("Lock waterline",PrimitiveType.Cube,Vector3.zero,new(2.24f,.017f,2.96f),"Water_38BED9");
            indicators = new Renderer[4];
            for(int i=0;i<4;i++)
            {
                float z = (i<2 ? CabinLock.Inner : CabinLock.Outer) + (i%2==0 ? -.16f : .16f);
                indicators[i] = Fitting("Seal indicator",PrimitiveType.Cube,new(0,1.267f,z),new(.43f,.071f,.019f),"Glow_42FFEC").GetComponent<Renderer>();
            }
            displayedDepth = Depth;
        }

        internal void Display(BoatPrefab boat)
        {
            if (!boat.HasBell)
            {
                if (model) Dispose();
                return;
            }
            if (!model && !missing) Assemble(boat);
            if (!model) return;
            Panel(boat);
            displayedDepth = Direction == 0 ? Depth : Mathf.Lerp(displayedDepth, Depth, 1-Mathf.Exp(-22*Time.deltaTime));
            Vector3 center = Center(boat, displayedDepth);
            model.transform.SetPositionAndRotation(center,Heading(boat));
            float pack = 1 - Mathf.InverseLerp(Dock, Deployed, displayedDepth);
            if (Headless)
            {
                float span = Span(boat, displayedDepth);
                model.transform.localScale = new Vector3(span, 1, span);
                float speed = Time.deltaTime * Mathf.Max(2, 2 / boat.unzipSeconds);
                innerZip = Mathf.MoveTowards(innerZip, Lock.inner, speed);
                outerZip = Mathf.MoveTowards(outerZip, Lock.outer, speed);
                if (innerRunner) innerRunner.SampleAnimation(innerPull.gameObject, innerZip);
                if (outerRunner) outerRunner.SampleAnimation(outerPull.gameObject, outerZip);
                UpdateCabinCollision(pack);
                return;
            }
            FitModules(boat);
            float width = Span(boat,displayedDepth);
            var scale = new Vector3(width,1,width);
            if (model.transform.localScale != scale)
            {
                model.transform.localScale=scale;
                mount.localScale=new Vector3(1/width,1,1/width);
            }
            mount.position = boat.transform.position - Vector3.up*.48f;
            Effects(boat);
            if (previousPack != pack || innerZip != Lock.inner || outerZip != Lock.outer)
            {
                float speed = Time.deltaTime * Mathf.Max(2, 2/boat.unzipSeconds);
                innerZip = Mathf.MoveTowards(innerZip,Lock.inner,speed);
                outerZip = Mathf.MoveTowards(outerZip,Lock.outer,speed);
                foreach (var surface in surfaces)
                {
                    if (surface.transform == mount || surface.transform == heads[0]) continue;
                    if (surface.transform == sleeve)
                    {
                        surface.enabled = pack > .78f;
                        cradle.SampleAnimation(sleeve.gameObject,pack);
                        continue;
                    }
                    if (surface.name != "GEO-Rig") surface.enabled = pack < .978f;
                    if (surface.transform == innerPull || surface.transform == outerPull) continue;
                    block.SetFloat(Pack,pack);
                    block.SetFloat(Zip,surface.name == "GEO-OuterZip" ? outerZip : surface.name == "GEO-InnerZip" ? innerZip : 0);
                    surface.SetPropertyBlock(block);
                }
                previousPack = pack;
                // Drive local animation by lock travel, including holds and reversals.
                innerRunner.SampleAnimation(innerPull.gameObject,innerZip);
                outerRunner.SampleAnimation(outerPull.gameObject,outerZip);
            }
            bool expanded = pack == 0;
            UpdateCabinCollision(pack);
            UpdateLighting(boat);
            DamageEffects(boat,pack);
            water.SetActive(expanded && Lock.water > 0 && Lock.water < 1);
            water.transform.localPosition = new(0,Lock.Surface,5.745f);
            for(int i=0;i<4;i++)
            {
                indicators[i].enabled = expanded;
                bool safe = Ready && Lock.pump == 0 && (i<2 ? Lock.water == 0 : Lock.water == 1);
                indicators[i].sharedMaterial = Finish(safe ? "Glow_42FFEC" : "Glow_F43536");
            }
            var eye = center + Vector3.up * (7.9f*Mathf.Lerp(1,.092f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,1,pack))));
            var top = mount.position - Vector3.up*.32f;
            cable.transform.SetPositionAndRotation((top+eye)*.5f,Quaternion.FromToRotation(Vector3.up,top-eye));
            cable.transform.localScale = new Vector3(.076f/width, Vector3.Distance(top,eye)*.5f,.076f/width);
        }

        private void UpdateCabinCollision(float pack)
        {
            bool expanded = pack == 0;
            float fold = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,1,pack));
            float span = Mathf.Lerp(1,.25f,fold);
            envelope.transform.localScale = new Vector3(span,Mathf.Lerp(1,.092f,fold),span);
            if (innerPull.gameObject.activeSelf != expanded)
            {
                foreach (var solid in solids) solid.enabled = expanded;
                innerPull.gameObject.SetActive(expanded);
                outerPull.gameObject.SetActive(expanded);
            }
            // Pressure.shader collapses the airlock first. Keep the shell solid throughout travel.
            envelope.enabled = pack < .978f;
            plug.enabled = !expanded && envelope.enabled;
            innerDoor.enabled = expanded && (!Ready || Lock.inner < 1 || Lock.closing);
            outerDoor.enabled = expanded && !Wreck && (!Ready || Lock.outer < 1 || Lock.closing);
        }

        internal void Dispose()
        {
            if (envelope) Object.Destroy(envelope.sharedMesh);
            cabins.Remove(this);
            if (model) Object.Destroy(model);
            if (station) Object.Destroy(station.gameObject);
            previousHull = 0;
            foreach (var mat in palette.Values) Object.Destroy(mat);
            palette.Clear();
            previousPack = -1;
        }
    }
}
