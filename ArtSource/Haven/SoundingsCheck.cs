#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEngine;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
public partial class HousingCheck
{
    // -executeMethod HousingCheck.Run -quayRoute -soundings -settleEditor -diveStudy
    void VerifySoundings()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Use a disposable QA copy.");
        var sea=OceanRenderer.Active;
        var light=FindAnyObjectByType<UnderwaterEnvironment>();
        var bed=FindAnyObjectByType<Seafloor>();
        var boat=p.Boat;
        Debug.Log($"SOUNDINGS seed={sea.FloorSeed} home={b.coast:F3} heading={b.heading} pier={b.pierDepth} boat={boat.transform.position} mark={boat.FirstDiveSite}");
        sea.FreezeSun(true);
        int baked=0;
        void CheckBaked(string name)
        {
            var model=CoastMesh.Load(name);
            var pigments=model.colors32;
            var normals=model.normals;
            int dark=0,lighted=0,invalid=0;
            for(int i=0;i<normals.Length;i++)
            {
                if(!(Mathf.Abs(normals[i].sqrMagnitude-1)<.002f))invalid++;
                if(pigments[i].a<240)dark++;
                if(pigments[i].a>=240)lighted++;
            }
            if(model.vertexCount!=normals.Length || normals.Length!=pigments.Length ||
                dark==0 || lighted==0 || invalid>0)
                Check(false,$"model {name}, AO dark {dark}, clear {lighted}, bad normals {invalid}");
            else baked++;
        }
        for(int id=0;id<PassageAtlas.BankOffset+OffshoreBank.Shapes;id++)CheckBaked("Cay"+id.ToString("00"));
        foreach(string site in new[]{"IceSaddle","DrownedBell","EmberWell","LastWatch"})CheckBaked(site);
        var summits=new System.Collections.Generic.HashSet<string>();
        foreach(var isle in PassageAtlas.Islands)
            if(isle.Ridge && summits.Add(isle.Summit))CheckBaked(isle.Summit);
        Check(summits.Count==8,"eight ridge models");
        Debug.Log($"SOUNDINGS BAKES {baked} imported with occlusion and normals");
        foreach(string map in new[]{"FoldedSlate","LittoralSand"})
        {
            var relief=Resources.Load<Texture2D>("Haven/Soundings/"+map);
            Check(relief && relief.width==2048 && relief.height==2048 && relief.mipmapCount>1 &&
                !relief.isDataSRGB && relief.wrapMode==TextureWrapMode.Repeat,"linear tiled relief "+map);
        }
        for(int id=0;id<OffshoreBank.Shapes;id++)
        {
            var model=CoastMesh.Load("Skerry"+id);
            var vertices=model.vertices;
            var faces=model.triangles;
            var shoreline=new System.Collections.Generic.HashSet<int>();
            float overshoot=0f;
            void Inspect(Vector3 v)
            {
                float angle=Mathf.Atan2(v.z,v.x);
                float radius=new Vector2(v.x,v.z).magnitude;
                float delta=radius-OffshoreBank.Radius(id,angle);
                overshoot=Mathf.Max(overshoot,delta);
                // A buried toe may cross the water plane inside the bank.
                // Only an exact contour vertex counts as a boundary sample.
                if(Mathf.Abs(delta)<.001f)
                    shoreline.Add((Mathf.RoundToInt(angle*128f/(Mathf.PI*2))+128)%128);
            }
            foreach(var v in vertices)
                if(Mathf.Abs(v.y)<.0001f)Inspect(v);
            for(int t=0;t<faces.Length;t+=3)
            for(int j=0;j<3;j++)
            {
                var v=vertices[faces[t+j]];
                var w=vertices[faces[t+(j+1)%3]];
                if(v.y*w.y<0)Inspect(Vector3.Lerp(v,w,v.y/(v.y-w.y)));
            }
            Check(shoreline.Count==128 && overshoot<.001f,$"shore {id} waterline {shoreline.Count} samples overshoot {overshoot:F5}");
        }
        var proofs=new Texture2D(1440,1080,TextureFormat.RGB24,false);
        var view=RenderTexture.GetTemporary(480,270,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        int shotIndex=0;
        var beacon=new PassageBuoys();
        void Photo(string key,Vector3 position,Vector3 aim,float angle=58)
        {
            cam.transform.position=position;
            cam.transform.LookAt(aim);
            cam.fieldOfView=angle;
            cam.aspect=16f/9;
            cam.targetTexture=rt;
            Call(sea,"LateUpdate");
            Call(light,"LateUpdate");
            bed.RenderTiles(cam,true);
            beacon.Render(cam,boat,sea);
            cam.Render();
            var previous=RenderTexture.active;
            RenderTexture.active=rt;
            var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            pixels.Apply();
            File.WriteAllBytes("Soundings"+key+".png",pixels.EncodeToPNG());
            if(shotIndex>=12)
            {
                RenderTexture.active=previous;
                Destroy(pixels);
                return;
            }
            Graphics.Blit(rt,view);
            RenderTexture.active=view;
            proofs.ReadPixels(new Rect(0,0,480,270),shotIndex%3*480,(3-shotIndex/3)*270);
            shotIndex++;
            RenderTexture.active=previous;
            Destroy(pixels);
        }
        // Hold the sun and the wave clock for repeatable surface comparisons.
        float timeOffset=sea.NetworkTimeOffset,weatherStart=sea.WeatherStart,sunTime=sea.SolarOffset;
        sea.NetworkTimeOffset=37.5f-Time.time;
        sea.SolarOffset=0;
        sea.SetGale(false);
        CheckWaterline(sea);
        float end=18.38f+b.pierDepth;
        Photo("North",b.World(new(0,1.75f,-end+1)),b.World(new(0,-3,-end-41)),62);
        var preview=new IslandCourse();
        preview.Plot(sea.FloorSeed,boat.transform.position,Soundings.Position(8));
        var station=b.World(new Vector3(0,1.75f,-end+1));
        var bearing=preview.Next-station;
        bearing.y=-.11f*bearing.magnitude;
        Photo("Course",station,station+bearing,62);
        Photo("Shore",b.World(new Vector3(24,2,-12)),b.World(new Vector3(12,-.2f,1)),64);
        Photo("Home",b.World(new(21,10,-34)),b.World(new(0,1,1)),51);
        var mark=boat.FirstDiveSite??b.World(new Vector3(0,-1.32f,-95));
        var forward=b.Rotation*Vector3.back;
        Photo("Sand",mark-4*forward-Vector3.up*5.9f,mark+4*forward-Vector3.up*7.7f);
        void SeabedView(string key,Vector3 eye,Vector3 direction)
        {
            eye.y=Seafloor.Height(eye)+.89f;
            Photo(key,eye,eye+direction*5-Vector3.up*1.07f,61);
        }
        SeabedView("PierIn",b.World(new(0,0,-23)),-forward);
        SeabedView("PierOut",b.World(new(0,0,-14)),forward);
        SeabedView("BankIn",b.World(new(43,0,5)),b.Rotation*Vector3.left);
        SeabedView("BuoyIn",mark+forward*9,-forward);
        SeabedView("BuoyOut",mark-forward*8,forward);
        var cay=PassageAtlas.Islands[50];
        var toward=cay.Rotation*Vector3.forward;
        float coast=0;
        for(int k=0;k<18;k++)
            coast+=PassageAtlas.Distance(cay.centre-toward*coast)<0?cay.b/Mathf.Pow(2,k):-cay.b/Mathf.Pow(2,k);
        SeabedView("CayIn",cay.centre-toward*(coast+16),toward);
        SeabedView("CayOut",cay.centre-toward*(coast+8),-toward);
        foreach(int id in new[]{0,10,23,34,47,50,59})
        {
            var island=PassageAtlas.Islands[id];
            var dir=island.Rotation*Vector3.back;
            var lip=island.centre+dir*(island.Radius(-Mathf.PI/2)*island.b);
            var eye=lip+dir*6;
            eye.y=Seafloor.Height(eye)+.98f;
            Photo("SandJoin"+id,eye,lip+dir*1.2f+Vector3.up*(sea.Settings.waterLevel-.78f),64);
            // Look across the former 12 m mesh boundary along both axes.
            var edge=lip+dir*12;
            edge.y=Seafloor.Height(edge);
            var across=island.Rotation*Vector3.right;
            Photo("SandEdge"+id,edge+dir*3.4f+Vector3.up*.81f,edge-dir*3.2f+Vector3.up*.23f,60);
            Photo("SandAlong"+id,edge-across*3+Vector3.up*1.46f,edge+across*2.6f,62);
        }
        Check(boat.FirstDiveSite.HasValue,"first dive has its own light");
        var settings=sea.Settings;
        Check(Mathf.Approximately(settings.detailNormalStrength,.135f) &&
            Mathf.Approximately(settings.shallowColor.g,.61f) && Mathf.Approximately(settings.deepColor.b,.235f),
            "original Coastal Shelf tones and surface normals");
        float top=float.NegativeInfinity,trough=float.PositiveInfinity;
        for(int f=0;f<600;f++)
        {
            var sample=OceanWaveMath.Sample(settings,b.coast,f/30f,1);
            top=Mathf.Max(top,sample.height);trough=Mathf.Min(trough,sample.height);
        }
        Check(top-trough>.31f,"original wave travel at home "+(top-trough));
        Check(Shader.Find("BelowTheSurface/Littoral")?.isSupported==true,"shore shader");
        foreach(int id in new[]{1,2,7,9,10,11})
        {
            Vector3 at=Soundings.Position(id)+new Vector3(id==2?3.3f:0,.27f+sea.Settings.waterLevel-Soundings.TargetDepth(id),-4);
            for(int j=0;j<105;j++)
                at+=Seafloor.SwimMotion(at,Vector3.forward*.16f,1.72f);
            Check(at.z>Soundings.Position(id).z+12.3f,"clear opening in "+Soundings.Landmark(id));
        }
        var lander=Soundings.Position(8)+new Vector3(.4f,1-Soundings.TargetDepth(8)+sea.Settings.waterLevel,1.69f);
        Check(Soundings.Slide(lander,Vector3.forward*.18f,1.7f,sea.Settings.waterLevel).z<.05f &&
            Soundings.Slide(lander,Vector3.back*.18f,1.7f,sea.Settings.waterLevel).z<-.17f,"lander blocks entry and lets divers back away");
        for(int id=0;id<Soundings.Count;id++)
        {
            var point=Soundings.Position(id,boat.FirstDiveSite);
            float bottom=Seafloor.Height(point);
            float depth=sea.Settings.waterLevel-bottom;
            var suit=p.Catalog.suits[Soundings.Suit(id)];
            Check(Mathf.Abs(depth-Soundings.TargetDepth(id))<(id==0?6:.12f) &&
                BelowTheSurface.Inventory.FishingProfile.LimitFor(suit)>depth,
                $"site {id} at {depth:F2} m, {suit.displayName}");
            if(id==0)continue;
            var cell=new Vector3Int(Mathf.FloorToInt(point.x/24),0,Mathf.FloorToInt(point.z/24)+1);
            var site=sea.Discoveries.Get(sea,cell);
            Check(site.entry?.id==Soundings.Relic(id) && Mathf.Abs(Seafloor.Height(site.position)-bottom)<.15f,
                $"site {id} reachable {Soundings.Relic(id)} cache");
            point.y=bottom;
            if(id>=9)
                Photo("Study"+id,point+(id==10?new Vector3(-1.22f,2.18f,-1.39f):id==12?
                        new Vector3(3.46f,2.51f,-2.85f):new Vector3(-.15f,1.31f,-4.67f)),
                    point+(id==10?new Vector3(.98f,4.23f,4.07f):id==12?
                        new Vector3(.31f,1.98f,3):new Vector3(-.31f,2.57f,1.2f)),54);
            if(id==3)Photo("Dive3",point+new Vector3(-5.64f,2.57f,-8.11f),point+new Vector3(-1.74f,2.74f,-.85f),59);
            else Photo("Dive"+id,point+(id==8?new Vector3(4.42f,3.66f,-6.86f):new Vector3(-1,3.65f,-10.5f)),
                point+(id==8?new Vector3(2.19f,2.94f,6.64f):new Vector3(0,2.45f,2)),id==8?51:61);
        }
        // Position the observer on a real approach. Both the full-size rig
        // and the two banks must stream through the normal play-mode path.
        var wreck=QuayWreck();
        b.book.petrel=sea.vault=wreck;
        Set(session,"chartCheck",0f);
        Call(session,"ChartSound",wreck);
        var rig=wreck.sound.derrick;
        Check(rig!=default,"chart contains Kestrel");
        if(rig!=default)
        {
            var old=motor.transform.position;
            var origin=rig-6*Vector3.up;
            Move(b.Local(origin+new Vector3(-18,0,-13)));
            Call(session,"ChartSound",wreck);
            Physics.SyncTransforms();
            Check(Get(session,"rigChannel") is RigChannel && Get(session,"derrickView")!=null,"reef and rig resident");
            Check(RigChannel.Clearance(new(-12,0,5),true)>3 &&
                RigChannel.Clearance(new(-25,0,-4.9f),true)<0 &&
                RigChannel.Clearance(new(3.6f,0,-7.9f),false)>5,"waterway, landing and ladder clearance");
            foreach(var pump in new[]{FarSound.PumpTargets[0],FarSound.PumpTargets[1]})
                Check(RigChannel.Clearance(pump+Vector3.up*6,false)>5,"open approach to "+pump);
            Photo("Channel",origin+new Vector3(-21,2.07f,-19.76f),origin+new Vector3(-14.13f,5.77f,3.25f),62);
            Photo("Landing",origin+new Vector3(-21.7f,2.86f,-7.35f),origin+new Vector3(-25.32f,2.62f,.73f),53);
            Move(b.Local(old-.09f*Vector3.up));
        }
        foreach(int index in new[]{0,7,10,23,30,44})
        {
            var island=PassageAtlas.Islands[index];
            var along=island.Rotation*Vector3.forward;
            var shore=island.centre+sea.Settings.waterLevel*Vector3.up;
            var look=shore+Vector3.up*(island.b*.17f);
            var eye=shore+Vector3.up*2.35f-along*(island.b*2.44f);
            Photo("Island"+index,eye,look,65);
        }
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-islandPhotos")>=0)
        {
            // The approved board uses these sight lines. Include the four
            // mountains around home that lie outside the 50 landing shots.
            var pier=b.World(new Vector3(-1.48f,1.63f,-8.88f-b.pierDepth));
            var axis=Quaternion.Euler(0,-4.32f,0)*b.Rotation*Vector3.back+Vector3.up*.023f;
            Photo("RidgePier",pier,pier+axis,90);
            var falls=PassageAtlas.Islands[50].centre;
            Photo("RidgeFalls",Vector3.Lerp(pier,falls,.36f)+Vector3.up,falls+Vector3.up*36,60);
            void RidgePhoto(int id,float side,float reach,float lens)
            {
                var isle=PassageAtlas.Islands[id];
                var centre=isle.centre+Vector3.up*sea.Settings.waterLevel;
                var eye=centre+isle.Rotation*new Vector3(side*isle.b,2.4f,reach*isle.b);
                Photo("Ridge"+id,eye,centre+Vector3.up*isle.b*.39f,lens);
            }
            RidgePhoto(54,.4f,-3.2f,41);
            RidgePhoto(55,-.39f,2.95f,43);
            RidgePhoto(57,-1.15f,-3.06f,45);
            RidgePhoto(58,.38f,3.2f,42);
            RidgePhoto(15,-.66f,-3.05f,44);
            RidgePhoto(9,2.45f,2.02f,45);
            RidgePhoto(44,-.68f,3.19f,42);
            float start=(float)Get(light,"startHour");
            float cycle=(float)Get(light,"dayMinutes")*60;
            for(int j=0;j<PassageAtlas.NewIslands;j++)
            {
                ref readonly var isle=ref PassageAtlas.Islands[j];
                float hour=j/10==1?17.58f:10.5f;
                sea.SolarOffset=(hour-start)*cycle/24;
                var centre=isle.centre+Vector3.up*sea.Settings.waterLevel;
                var direction=isle.Rotation*Quaternion.Euler(0,j%2==0?32:-42,0);
                var side=direction*Vector3.right;
                var eye=centre-direction*Vector3.forward*isle.b*1.81f+Vector3.up*2.13f;
                Photo("Approach"+j.ToString("00"),eye,centre+Vector3.up*(.22f*isle.b)+side*isle.a*.15f,60);
                if(j%10!=0)continue;
                var front=isle.Rotation*Vector3.forward;
                float shore=0;
                for(int k=0;k<18;k++)
                    shore+=isle.Distance(centre.x-front.x*shore,centre.z-front.z*shore)<0?
                        isle.b/Mathf.Pow(2,k):-isle.b/Mathf.Pow(2,k);
                var feet=centre-front*(shore-2);
                Photo("Beach"+j,feet+Vector3.up*1.87f,feet+side*14+front*6+Vector3.up*3,65);
            }
            sea.SolarOffset=0;
        }
        var oceanView=new Vector3(15,sea.Settings.waterLevel+2.4f,464);
        Photo("Swell",oceanView,oceanView+new Vector3(.46f,-.23f,1),68);
        sea.SetGale(true);
        Photo("Gale",oceanView,oceanView+new Vector3(.46f,-.23f,1),68);
        sea.SetGale(false);
        var garden=Soundings.Position(1);
        var graveyard=Soundings.Position(3);
        Photo("DistantBuoy",graveyard+new Vector3(0,2.5f,-230),graveyard+Vector3.up,40);
        Photo("GardenBuoy",garden+new Vector3(4,1.86f,-7),garden+Vector3.up*1.26f,50);
        beacon.Dispose();
        sea.NetworkTimeOffset=timeOffset;
        sea.WeatherStart=weatherStart;
        sea.SolarOffset=sunTime;
        proofs.Apply();
        File.WriteAllBytes("SoundingsProof.png",proofs.EncodeToPNG());
        Destroy(proofs);
        RenderTexture.ReleaseTemporary(view);
        foreach(float z in new[]{6f,65f,120f,780f})
        {
            cam.transform.position=new Vector3(-25,-z,300);
            p.SetOptics(1,2,1,false);
            Call(light,"LateUpdate");
            float baseline=RenderSettings.fogDensity;
            for(int g=1;g<=2;g++)
            {
                p.SetOptics(1,2,-g,true);
                Call(light,"LateUpdate");
                Check((int)Get(light,"vision")==g && RenderSettings.fogDensity<=baseline+.0001f,
                    $"optic {g} at {z}m fog {RenderSettings.fogDensity:F4} <= {baseline:F4}");
            }
        }
        p.SetOptics(1,0,1,false);
        var rift=Soundings.Position(8)+Vector3.forward*130;
        Check(Seafloor.Height(rift)<=-2880 && Seafloor.Height(rift+Vector3.forward*630)>-1100,"rift has a far wall");
        cam.transform.position=b.World(new Vector3(0,2,-6));
        cam.targetTexture=null;
        Call(light,"LateUpdate");
        CheckStrands(sea);
        TrialMountains(sea);
        TrialCoasts(sea);
        TrialRoutes(sea);
        StartCoroutine(CheckDiveChart());
    }

    // Compare the ocean grid at its displaced vertices to the samplers used
    // by the floats. Read the actual shader uniforms, not the sampler's wave list.
    void CheckWaterline(OceanRenderer sea)
    {
        var points=new System.Collections.Generic.List<string>();
        var block=new MaterialPropertyBlock();
        float worst=0;
        for(int i=0;i<2;i++)
        {
            cam.transform.position=Soundings.Position(i==0?0:8,p.Boat.FirstDiveSite)+Vector3.up*2;
            Call(sea,"LateUpdate");
            sea.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            var shape=block.GetVectorArray("_WaveShape");
            var motion=block.GetVectorArray("_WaveMotion");
            var mesh=sea.GetComponent<MeshFilter>().sharedMesh;
            var grid=mesh.vertices;
            var spacing=mesh.uv;
            int stride=Mathf.RoundToInt(Mathf.Sqrt(grid.Length));
            float low=float.MaxValue,high=float.MinValue;
            for(int a=-16;a<=16;a+=4)
            for(int b=-16;b<=16;b+=4)
            {
                int at=grid.Length/2+a*stride+b;
                var basePoint=sea.transform.TransformPoint(grid[at]);
                var v=basePoint;
                for(int n=0;n<shape.Length;n++)
                {
                    var w=shape[n];var m=motion[n];
                    var step=Vector2.Scale(spacing[at],new Vector2(w.x,w.y)).magnitude*w.w;
                    float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.25f,2.65f,step));
                    float phase=(w.x*basePoint.x+w.y*basePoint.z)*w.w+m.x;
                    float lateral=m.y*weight*weight*Mathf.Cos(phase);
                    v+=new Vector3(w.x*lateral,w.z*weight*Mathf.Sin(phase),w.y*lateral);
                }
                float sampled=WaterHeightSampler.Sample(v).height;
                low=Mathf.Min(low,v.y);
                high=Mathf.Max(high,v.y);
                worst=Mathf.Max(worst,Mathf.Abs(v.y-sampled));
                points.Add(FormattableString.Invariant($"[\"{i}/{v.x:F2}/{v.z:F2}\",{sea.WaveTime:R},{v.y:R},{sampled:R}]"));
            }
            Check(low<sea.Settings.waterLevel && high>sea.Settings.waterLevel,$"wave sample {i} {low:F3} to {high:F3}");
        }
        File.WriteAllText("SoundingsWaterline.json","{\"points\":["+string.Join(",",points)+"],\"tolerance_m\":0.05}");
        Check(worst<=.05f,$"float calm waterline {points.Count} samples max {worst:F5} m");
    }

    void CheckStrands(OceanRenderer sea)
    {
        int checkedEdges=0,checkedModels=0;
        float least=float.PositiveInfinity;
        void InspectRim(int id,Vector3 origin,Quaternion rotation)
        {
            var mesh=CoastMesh.Load("Cay"+id.ToString("00"));
            var vertices=mesh.vertices;
            var uv=mesh.uv;
            var triangles=mesh.triangles;
            int edges=0;
            float cover=float.PositiveInfinity;
            // All points on the outer contour are below -2 m. Sample
            // between the vertices too, over the actual streamed diagonals.
            for(int k=0;k<triangles.Length;k+=3)
            for(int j=0;j<3;j++)
            {
                int f=triangles[k+j],g=triangles[k+(j+1)%3];
                if(uv[f].x<10.5f || uv[g].x<10.5f || vertices[f].y>-2 || vertices[g].y>-2)continue;
                var a=origin+rotation*vertices[f]+Vector3.up*sea.Settings.waterLevel;
                var b=origin+rotation*vertices[g]+Vector3.up*sea.Settings.waterLevel;
                int samples=Mathf.CeilToInt((a-b).magnitude/.35f);
                for(int i=0;i<=samples;i++)
                {
                    var p=Vector3.Lerp(a,b,(float)i/samples);
                    cover=Mathf.Min(cover,Seafloor.Height(p)-p.y);
                }
                edges++;
            }
            Check(edges==(id<PassageAtlas.BankOffset?224:144) && cover>.12f,
                $"shore {id} rim segments {edges} minimum cover {cover:F3}");
            least=Mathf.Min(least,cover);
            checkedModels++;
            checkedEdges+=edges;
        }
        foreach(var island in PassageAtlas.Islands)InspectRim(island.id,island.centre,island.Rotation);
        int banks=0;
        for(int x=-ReturnCurrent.Sectors;x<ReturnCurrent.Sectors;x++)
        for(int z=-ReturnCurrent.Sectors;z<ReturnCurrent.Sectors;z++)
        {
            var bank=OffshoreBank.Sector(sea.FloorSeed,x,z);
            if(!bank.Exposed)continue;
            banks|=1<<bank.shape;
            InspectRim(PassageAtlas.BankOffset+bank.shape,bank.centre,Quaternion.Euler(0,bank.turn,0));
        }
        Check(banks==(1<<OffshoreBank.Shapes)-1,"all small bank shapes present "+banks);
        Debug.Log($"SOUNDINGS SAND {checkedModels} shores, {checkedEdges} rim segments, minimum burial {least:F3} m");
    }

    // Test the actual streamed collider. Boat and player share the tide line,
    // but the protected area only starts inland, at the base of a mountain.
    void TrialMountains(OceanRenderer sea)
    {
        float water=sea.Settings.waterLevel;
        int total=0, rays=0, walks=0;
        var origin=motor.transform.position;
        float narrowest=float.PositiveInfinity;
        foreach(var isle in PassageAtlas.Islands)
        {
            if(!isle.Ridge)continue;
            total++;
            var centre=isle.centre+Vector3.up*water;
            motor.RestoreMotion(centre+Vector3.up*26,Vector3.zero,0,10,10,null);
            motor.SetNetworkState(false,false,0);
            motor.StepNetworkInput(Vector2.zero,0,0,0,false,1f/60);
            var rescue=motor.transform.position;
            Check(isle.Distance(rescue.x,rescue.z)>0 && Mathf.Abs(rescue.y-water)<.2f,
                "old mountain position returns to surf "+isle.id);
            var land=GameObject.Find("Landing "+isle.id);
            var foot=Array.Find(land.GetComponents<MeshCollider>(),m=>m.sharedMesh.name.StartsWith("Mountain foot "));
            Check(foot && !foot.isTrigger && !foot.GetComponent<Renderer>(),"invisible mountain foot "+isle.id);
            if(!foot)continue;
            var summit=land.transform.Find(isle.Summit).GetComponent<MeshCollider>().sharedMesh;
            Check(summit==CoastMesh.Load(isle.Summit) && isle.Summit.StartsWith(isle.Northwind?"Crown":"Folded"),
                "charted mountain and physics "+isle.id);
            Physics.SyncTransforms();
            for(int k=0;k<320;k++)
            {
                float angle=(k+.23f)*2*Mathf.PI/320;
                var dir=isle.Rotation*new Vector3(isle.a*Mathf.Cos(angle),0,isle.b*Mathf.Sin(angle));
                var sand=centre+dir*isle.Radius(angle);
                bool hit=foot.Raycast(new Ray(sand+Vector3.up*(k%2==0?.3f:6),-dir.normalized),out var contact,dir.magnitude*1.5f);
                if(hit)narrowest=Mathf.Min(narrowest,contact.distance);
                if(hit && contact.distance>1.25f && Mathf.Abs(contact.normal.y)<.001f)rays++;
                else Check(false,$"foot gap {isle.id} angle {angle} distance {contact.distance}");
            }
            foreach(float sign in new[]{-1f,1f})
            {
                var away=isle.Rotation*Vector3.forward*sign;
                var edge=centre+away*(isle.b*isle.Radius(sign*Mathf.PI*.5f));
                if(!foot.Raycast(new Ray(edge+Vector3.up*2,-away),out var hit,isle.b))continue;
                var start=hit.point+away*3.5f;
                motor.RestoreMotion(start,Vector3.zero,0,10,10,null);
                motor.SetNetworkState(false,false,0);
                Physics.SyncTransforms();
                float yaw=Quaternion.LookRotation(-away).eulerAngles.y;
                bool escaped=false, jumped=false;
                float closest=float.PositiveInfinity;
                for(int f=0;f<158;f++)
                {
                    motor.StepNetworkInput(Vector2.up,0,yaw,0,f==41 || f==112,1f/60);
                    var feet=motor.transform.position;
                    jumped|=motor.FallSpeed>1;
                    var radial=Vector3.ProjectOnPlane(feet-centre,Vector3.up);
                    var probe=centre+Vector3.up*3+radial.normalized*(isle.a*1.6f);
                    if(!foot.Raycast(new Ray(probe,-radial.normalized),out var here,isle.a*2)){escaped=true;break;}
                    float clearance=radial.magnitude-(isle.a*1.6f-here.distance);
                    closest=Mathf.Min(closest,clearance);
                    if(clearance<-.025f || (feet-start).sqrMagnitude>15*15){escaped=true;break;}
                }
                var stop=motor.transform.position;
                for(int f=0;f<49;f++)motor.StepNetworkInput(Vector2.up,0,yaw+180,0,false,1f/60);
                bool left=Vector3.Dot(motor.transform.position-stop,away)>.7f;
                if(!escaped && jumped && closest<.85f && left)walks++;
                else Check(false,$"mountain {isle.id} side {sign} crossed={escaped} jump={jumped} gap={closest:F2} retreat={left}");
            }
            Call(sea,"TrimLand",true);
        }
        Check(total==10 && walks==total*2 && rays==total*320,"all protected mountain islands");
        Debug.Log($"SOUNDINGS MOUNTAINS {total} islands, {rays} rays, {walks} jump approaches, narrowest beach {narrowest:F2} m");
        motor.RestoreMotion(origin,Vector3.zero,0,10,10,null);
    }

    void TrialCoasts(OceanRenderer sea)
    {
        var origin=motor.transform.position;
        var driver=p.Boat.GetComponent<BelowTheSurface.Boats.BoatController>();
        int walked=0;
        for(int j=0;j<PassageAtlas.Islands.Length;j++)
        {
            var island=PassageAtlas.Islands[j];
            var ahead=island.Rotation*Vector3.forward;
            var at=island.centre+Vector3.up*sea.Settings.waterLevel;
            float coast=0;
            for(int i=0;i<18;i++)coast+=PassageAtlas.Distance(at-ahead*coast)<0 ? island.b/Mathf.Pow(2,i):-island.b/Mathf.Pow(2,i);
            Vector3 lip=at-ahead*coast;
            float wet=driver.UnderKeel(lip-ahead*14,island.Rotation,out _);
            float dry=driver.UnderKeel(lip,island.Rotation,out var normal);
            Check(island.id==j && Mathf.Abs(island.Distance(lip.x,lip.z))<.02f && wet>0 && dry<0 &&
                Vector3.Dot(normal,-ahead)>0,"keel clears sand then grounds "+j+" "+wet+" "+dry);
            if(j>=PassageAtlas.NewIslands)continue;
            var start=lip-ahead*5.1f-Vector3.up*1.03f;
            sea.TouchLand(start);
            Move(b.Local(start));
            motor.SetNetworkState(true,false,0);
            bool swam=false,landed=false,returned=false;
            for(int f=0;f<190;f++)
            {
                motor.StepNetworkInput(Vector2.up,0,island.angle,0,false,1f/60);
                swam|=motor.IsSwimming;
                if(swam && !motor.IsSwimming && motor.IsGrounded && Vector3.Dot(motor.transform.position-lip,ahead)>1f)
                {landed=true;break;}
            }
            if(landed)for(int f=0;f<150;f++)
            {
                motor.StepNetworkInput(Vector2.up,0,island.angle+180,0,false,1f/60);
                if(motor.IsSwimming && Vector3.Dot(motor.transform.position-lip,ahead)<-3.2f){returned=true;break;}
            }
            if(returned)walked++;
            Check(swam && landed && returned,$"landing {j} swim={swam} walk={landed} leave={returned} end={motor.transform.position-lip:F2}");
            Call(sea,"TrimLand",true);
        }
        Debug.Log($"SOUNDINGS LANDINGS {walked}/{PassageAtlas.NewIslands}");
        Move(b.Local(origin-Vector3.up*.09f));
        for(int id=8;id<Soundings.Count;id++)
        {
            var at=Soundings.Position(id);
            bool blocks=false;
            for(float r=200;r<at.magnitude-200;r+=8)
                if(PassageAtlas.Distance(at.normalized*r)<0){blocks=true;break;}
            Check(blocks && Soundings.DepthAt(sea,at.x,at.z+660)<115,"obstructed straight run then shallow shelf "+id);
        }
    }

    void TrialRoutes(OceanRenderer sea)
    {
        // Capture water at 48 m intervals, reserving a complete swept hull
        // plus half a cell on each side for the independent four-way flood.
        var course=new IslandCourse();
        int voyages=0;
        using var writer=new StreamWriter("IslandRoutes.json");
        writer.Write("{\"maps\":{");
        for(int i=0;i<12;i++)
        {
            int seed=unchecked(sea.FloorSeed+i*73856093);
            if(i>0)writer.Write(',');
            writer.Write($"\"{seed}\":[");
            for(int id=1;id<Soundings.Count;id++)
            {
                var target=Soundings.Position(id);
                var start=p.Boat.transform.position;start.y=0;
                course.Plot(seed,start,target);
                bool ok=course.Found && (id<8 || course.turns.Count>0);
                foreach(var turn in course.turns)
                {
                    ok&=IslandCourse.Clear(seed,start,turn);
                    start=turn;
                }
                ok&=IslandCourse.Clear(seed,start,target);
                if(!ok)Check(false,$"route {id} seed={seed} turns={course.turns.Count}");
                else voyages++;
            }
            for(int z=151;z>=-151;z--)
            {
                if(z<151)writer.Write(',');
                var row=new char[303];
                for(int x=-151;x<=151;x++)
                {
                    float room=IslandCourse.Room(seed,new Vector3(x*48,0,z*48));
                    row[x+151]=room<49?'#':'.';
                }
                for(int j=0;j<Soundings.Count;j++)
                {
                    var point=Soundings.Position(j,p.Boat.FirstDiveSite);
                    if(Mathf.RoundToInt(point.z/48)!=z)continue;
                    int k=151+Mathf.RoundToInt(point.x/48);
                    if(row[k]=='#')Check(false,"blocked dive approach "+j);
                    row[k]=j==0?'E':'*';
                }
                if(z==0)row[151]='S';
                writer.Write('"');writer.Write(row);writer.Write('"');
            }
            writer.Write(']');
        }
        writer.Write("}}");
        Debug.Log($"SOUNDINGS COURSES {voyages}/{12*(Soundings.Count-1)}");
    }

    // Fixed-camera sequence with the real skiff, lamp, particles and ocean.
    IEnumerator RecordBuoyStrike()
    {
        var sea=OceanRenderer.Active;
        var boat=p.Boat;
        var rig=motor.GetComponent<DiveInteraction>();
        var light=FindAnyObjectByType<UnderwaterEnvironment>();
        var at=boat.FirstDiveSite.Value;
        var saved=new Pose(boat.transform.position,boat.transform.rotation);
        var time=Time.captureDeltaTime;
        var floats=new PassageBuoys();
        var weather=sea.NetworkTimeOffset;
        var clouds=sea.WeatherStart;
        var driver=boat.GetComponent<BelowTheSurface.Boats.BoatController>();
        bool replay=Array.IndexOf(Environment.GetCommandLineArgs(),"-buoyReplay")>=0;
        var controls=(boat.PassagePoint,boat.Manual,boat.Underway,boat.Driver,boat.AllAboard,boat.Uncrewed,boat.Throttle);
        var rgb=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        rig.enabled=false;
        Time.captureDeltaTime=1f/30;
        try
        {
            boat.SailingSize(out float beam,out float bow,out _);
            boat.PassagePoint=null;
            boat.Manual=boat.Underway=boat.AllAboard=true;
            boat.Uncrewed=false;
            boat.Driver=1;
            boat.Throttle=1;
            sea.BuoyImpact=default;
            driver.PlaceMoored(at+new Vector3(-beam*.49f,0,-bow-6.6f),Quaternion.identity);
            driver.SetSimulation(true,boat.SpeedAt(boat.Installed));
            for(int f=0;f<144;f++)
            {
                yield return null;
                sea.NetworkTimeOffset=37.5f+f/30f-Time.time;
                sea.SetGale(false);
                cam.transform.position=at+new Vector3(12,4.3f,-5);
                cam.transform.LookAt(at+Vector3.up*1.24f-Vector3.forward*.63f);
                cam.fieldOfView=47;
                cam.aspect=16f/9;
                cam.targetTexture=rt;
                Call(sea,"LateUpdate");
                Call(light,"LateUpdate");
                floats.Render(cam,boat,sea);
                if(!replay && f is not (1 or 27 or 32 or 41 or 54 or 89))continue;
                cam.Render();
                var old=RenderTexture.active;
                RenderTexture.active=rt;
                rgb.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                rgb.Apply();
                RenderTexture.active=old;
                if(replay)File.WriteAllBytes($"BuoyReplay{f:000}.png",rgb.EncodeToPNG());
                else File.WriteAllBytes($"SoundingsContact{f:00}.png",rgb.EncodeToPNG());
            }
            Check(boat.FirstDiveSite==at && sea.BuoyImpact.w>.25f && boat.transform.position.z>at.z+8,
                $"skiff hit, clear passage and fixed first dive mark {sea.BuoyImpact} {boat.transform.position}");
        }
        finally
        {
            Destroy(rgb);
            floats.Dispose();
            (boat.PassagePoint,boat.Manual,boat.Underway,boat.Driver,boat.AllAboard,boat.Uncrewed,boat.Throttle)=controls;
            driver.PlaceMoored(saved.position,saved.rotation);
            Time.captureDeltaTime=time;
            sea.NetworkTimeOffset=weather;
            sea.WeatherStart=clouds;
            cam.targetTexture=null;
            rig.enabled=true;
        }
    }

    IEnumerator CheckDiveChart()
    {
        if(session.OpenSoundingsChart())
        {
            var sheet=Get(session,"soundingSheet");
            BeginUI((VisualElement)Get(sheet,"root"));
            for(int i=0;i<600 && !session.ChartDepthReady;i++)session.RefreshSoundingsChart();
            Check(session.ChartDepthReady,"chart plotted from bedrock");
            for(int id=0;id<Soundings.Count;id++)
            {
                session.SelectSounding(id);
                session.TrackSounding(id);
                Check(session.SelectedSounding==id && session.TrackedSounding==id,"chart track "+id);
                if(id!=0 && id!=8 && id!=10 && id!=12)continue;
                for(int f=0;!session.ChartDepthReady && f<600;f++)session.RefreshSoundingsChart();
                Check(session.ChartDepthReady,"ready chart "+id);
                for(int i=0;i<9;i++)yield return null;
                EndUI("Soundings"+id);
                File.Copy("HouseSoundings"+id+".png","SoundingsChart"+id+".png",true);
            }
            session.TrackSounding(-1);
            doc.panelSettings.targetTexture=null;
            Destroy(ui);
            session.CloseSoundingsChart();
            Check(!session.SoundingsChartOpen && session.TrackedSounding<0 && !motor.MenuOpen && !bag.MenuOpen,"chart returns input");
        }
        else Check(false,"open chart from lodge");
        session.RefreshHelmChart();
        Check(!session.HelmChartVisible,"walking has no helm chart");
        motor.HelmBoat=p.Boat;
        session.RefreshHelmChart();
        Check(session.HelmChartVisible && !session.OpenSoundingsChart() && !motor.MenuOpen && !bag.MenuOpen,
            "wheel opens a chart without stealing helm input");
        session.ToggleHelmChart();
        Check(!session.HelmChartVisible,"hide while driving");
        motor.HelmBoat=null;
        session.RefreshHelmChart();
        motor.HelmBoat=p.Boat;
        session.RefreshHelmChart();
        var compass=Get(session,"helmChart");
        Check(session.HelmChartVisible,"reboarding restores chart");
        BeginUI((VisualElement)Get(compass,"root"));
        for(int f=0;f<240;f++)
        {
            session.RefreshHelmChart();
            if((bool)Get(compass,"ready"))break;
        }
        Check((bool)Get(compass,"ready"),"helm contours sampled");
        var backing=new VisualElement{pickingMode=PickingMode.Ignore};
        var background=new Texture2D(2,2);
        background.LoadImage(File.ReadAllBytes("SoundingsCourse.png"));
        backing.style.backgroundImage=background;
        backing.style.position=Position.Absolute;
        backing.style.left=backing.style.top=backing.style.right=backing.style.bottom=0;
        doc.rootVisualElement.Insert(0,backing);
        // Hold the same optical axis as each background during this isolated
        // UI capture. The fleet tests drive the live player cameras separately.
        session.enabled=false;
        session.TrackSounding(8);
        var leg=(IslandCourse)Get(session,"islandTrack");
        var house=b.World(new Vector3(0,1.75f,-17.38f-b.pierDepth));
        var target=doc.rootVisualElement.Q<VisualElement>("helm-target");
        void Aim(Vector3 look)
        {
            motor.HelmBoat=p.Boat;
            cam.transform.position=house;
            look.y=-.11f*look.magnitude;
            cam.transform.rotation=Quaternion.LookRotation(look);
            cam.fieldOfView=62;
            cam.aspect=16f/9;
            session.RefreshHelmChart();
        }
        var originalSuit=p.Suit.id;
        var depthLine=target.Q<Label>("helm-depth");
        var distanceLine=target.Q<Label>("helm-distance");
        int pairs=0;
        for(int id=0;id<Soundings.Count;id++)
        {
            session.TrackSounding(id);
            var bottom=Soundings.Position(id,p.Boat.FirstDiveSite);
            bottom.y=Seafloor.Height(bottom);
            float depth=p.SeaLevel-bottom.y;
            string expected=id==0?$"{depth:#,0.#} m deep":$"{depth:N0} m deep";
            foreach(var suit in p.Catalog.suits)
            {
                // Change the suit with the same heading and distance. This
                // must refresh even when a crewmate buys the upgrade for us.
                p.EquipSuit(suit.id);
                Aim(leg.Next-house);
                bool possible=p.CanReach(bottom);
                bool correct=depthLine.text.StartsWith(expected) &&
                    depthLine.text.Contains(possible?"Suit OK":"Upgrade suit");
                if(!correct)Check(false,$"site {id} suit {suit.id} expected {expected}, got {depthLine.text}");
                else pairs++;
            }
        }
        Debug.Log($"SOUNDINGS SKY {pairs}/{Soundings.Count*p.Catalog.suits.Length} dive and suit pairs");
        session.TrackSounding(8);
        p.EquipSuit(p.Catalog.suits[2].id);
        for(int f=0;f<8;f++){Aim(leg.Next-house);yield return null;}
        Check(distanceLine.text.Contains("Next turn") && depthLine.text.Contains("Upgrade suit") &&
            depthLine.text.Contains($"{Soundings.TargetDepth(8):N0} m deep"),"leg distance and final dive depth stay separate");
        Check(leg.turns.Count>0 && target.resolvedStyle.display==DisplayStyle.Flex &&
            Mathf.Abs(target.worldBound.center.x-doc.rootVisualElement.worldBound.center.x)<6 &&
            target.Q<Label>().text==Soundings.Name(8),"sky pin on safe first leg of tracked course");
        void CheckLabels()
        {
            var markers=doc.rootVisualElement.Query<VisualElement>("helm-site").ToList();
            markers.Add(target);
            foreach(var marker in markers)
            {
                if(marker.resolvedStyle.display==DisplayStyle.None)continue;
                var rows=marker.Query<Label>().ToList();
                bool tracked=marker==target;
                Check(marker.worldBound.width<=(tracked?159:153) && marker.worldBound.height<=(tracked?45:33) &&
                    rows.Count==(tracked?3:2),"compact sky marker "+rows[0].text);
                foreach(var line in rows)
                {
                    var extent=line.MeasureTextSize(line.text,0,VisualElement.MeasureMode.Undefined,
                        0,VisualElement.MeasureMode.Undefined);
                    Check(extent.x<=line.contentRect.width-5 && line.resolvedStyle.fontSize<=13,
                        $"sky type {line.text} width {extent.x:F1}/{line.contentRect.width:F1}");
                }
            }
        }
        CheckLabels();
        EndUI("Helm");
        File.Copy("HouseHelm.png","SoundingsHelm.png",true);
        p.EquipSuit(p.Catalog.suits[6].id);
        for(int f=0;f<5;f++){Aim(leg.Next-house);yield return null;}
        Check(depthLine.text.Contains("Suit OK"),"pressure-balanced suit can reach the rift");
        EndUI("Rated");
        File.Copy("HouseRated.png","SoundingsRated.png",true);
        p.EquipSuit(p.Catalog.suits[2].id);
        Aim(house-leg.Next);
        Check(target.style.left.value.value<300 || target.style.left.value.value>800,"offscreen leg points to edge");
        session.TrackSounding(-1);
        background.LoadImage(File.ReadAllBytes("SoundingsNorth.png"));
        backing.style.backgroundImage=background;
        for(int f=0;f<8;f++){Aim(b.Rotation*Vector3.back);yield return null;}
        Check(target.resolvedStyle.display==DisplayStyle.None &&
            doc.rootVisualElement.Query<VisualElement>("helm-site").ToList().Exists(pin=>pin.resolvedStyle.display==DisplayStyle.Flex),
            "untracked deep water names in sky");
        CheckLabels();
        EndUI("Depths");
        File.Copy("HouseDepths.png","SoundingsDepths.png",true);
        var berth=p.Boat.transform.position;
        try
        {
            p.Boat.transform.position=Soundings.Position(8);
            session.TrackSounding(8);
            Aim(Vector3.forward);
            Check(distanceLine.text=="On site" && depthLine.text.Contains("Upgrade suit"),
                "no instruction to dive beyond pressure rating");
            p.EquipSuit(p.Catalog.suits[7].id);
            Aim(Vector3.forward);
            Check(distanceLine.text=="Dive here" && depthLine.text.Contains("Suit OK"),
                "instruction to dive returns on upgrade");
        }
        finally
        {
            p.Boat.transform.position=berth;
            p.EquipSuit(originalSuit);
        }
        session.TrackSounding(8);
        Aim(leg.Next-house);
        session.ToggleHelmChart();
        Check(doc.rootVisualElement.style.display.value==DisplayStyle.None,"chart shortcut also hides sky");
        backing.RemoveFromHierarchy();
        Destroy(background);
        doc.panelSettings.targetTexture=null;
        Destroy(ui);
        motor.HelmBoat=null;
        session.RefreshHelmChart();
        Check(!session.HelmChartVisible && session.TrackedSounding==8 && !motor.MenuOpen && !bag.MenuOpen,
            "leave the helm with route stored and no sky or menu");
        session.TrackSounding(-1);
        yield return RecordBuoyStrike();
        session.enabled=true;
        Debug.Log("SOUNDINGS "+(failures==0?"PASS":"FAIL")+" issues "+failures);
        EditorApplication.Exit(failures==0?0:1);
    }
}
#endif
