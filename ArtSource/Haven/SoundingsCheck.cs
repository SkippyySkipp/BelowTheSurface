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
            var beacon=new PassageBuoys();
            beacon.FirstStop(cam,boat);
            cam.Render();
            beacon.Dispose();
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
        float end=18.38f+b.pierDepth;
        Photo("North",b.World(new(0,1.75f,-end+1)),b.World(new(0,-3,-end-41)),62);
        Photo("Shore",b.World(new Vector3(24,2,-12)),b.World(new Vector3(12,-.2f,1)),64);
        Photo("Home",b.World(new(21,10,-34)),b.World(new(0,1,1)),51);
        var mark=boat.FirstDiveSite??b.World(new Vector3(0,-1.32f,-95));
        var forward=b.Rotation*Vector3.back;
        Photo("Sand",mark-4*forward-Vector3.up*5.9f,mark+4*forward-Vector3.up*7.7f);
        Check(boat.FirstDiveSite.HasValue,"first dive has its own light");
        var cove=new Vector2(b.coast.x,b.coast.z);
        Check(sea.WaveExposure(cove)<.15f && sea.WaveExposure(new(0,1120))>.99f,"lee water eases into full swell");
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
        TrialCoasts(sea);
        TrialRoutes(sea);
        StartCoroutine(CheckDiveChart());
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
        background.LoadImage(File.ReadAllBytes("SoundingsNorth.png"));
        backing.style.backgroundImage=background;
        backing.style.position=Position.Absolute;
        backing.style.left=backing.style.top=backing.style.right=backing.style.bottom=0;
        doc.rootVisualElement.Insert(0,backing);
        session.TrackSounding(8);
        for(int f=0;f<8;f++){ motor.HelmBoat=p.Boat;session.RefreshHelmChart();yield return null; }
        EndUI("Helm");
        File.Copy("HouseHelm.png","SoundingsHelm.png",true);
        backing.RemoveFromHierarchy();
        Destroy(background);
        session.TrackSounding(-1);
        doc.panelSettings.targetTexture=null;
        Destroy(ui);
        motor.HelmBoat=null;
        session.RefreshHelmChart();
        Check(!session.HelmChartVisible && !motor.MenuOpen && !bag.MenuOpen,"leave the helm without menu");
        Debug.Log("SOUNDINGS "+(failures==0?"PASS":"FAIL")+" issues "+failures);
        EditorApplication.Exit(failures==0?0:1);
    }
}
#endif
