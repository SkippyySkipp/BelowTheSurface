#if UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.LowLevel;
using Unity.Profiling;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

// Same source for the original and the candidate. Run sequentially with
// -batchmode -force-d3d11 -screen-width 1600 -screen-height 900.
public sealed class PassageBench : MonoBehaviour
{
    const string Only="UnchartedIsolatedQA",Flag="Uncharted.Performance";
    const int Key=-1499002291;
    const BindingFlags Any=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Get(object o,string name)=>o.GetType().GetField(name,Any).GetValue(o);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Any).SetValue(o,value);
    static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Any).Invoke(o,args);
    public static void Run()
    {
        if(!Application.isBatchMode || PlayerSettings.companyName!=Only)
            throw new InvalidOperationException("Expected isolated batch project.");
        EditorApplication.delayCall+=()=>EditorApplication.delayCall+=StartScene;
    }
    static void StartScene()
    {
        SessionState.SetBool(Flag,true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Slot()
    {
        if(!SessionState.GetBool(Flag,false))return;
        if(Application.companyName!=Only || !Application.isBatchMode)throw new InvalidOperationException();
        DiveDisplay.SaveSlot=-UnityEngine.Random.Range(1500000000,1800000000);
        string prefix=DiveDisplay.SlotKey(DiveDisplay.SaveSlot);
        if(DiveDisplay.HasWorld(DiveDisplay.SaveSlot))throw new InvalidOperationException("Occupied slot");
        PlayerPrefs.SetInt(prefix+".shelfSeed",Key);
    }
    [RuntimeInitializeOnLoadMethod]
    static void Setup()
    {
        if(!SessionState.GetBool(Flag,false))return;
        SessionState.EraseBool(Flag);
        new GameObject("Passage benchmark").AddComponent<PassageBench>();
    }

    Camera lens;
    RenderTexture output,overlay;
    const int Size=128;
    readonly double[] times=new double[Size];
    double timeout;
    void Update()
    {
        if(timeout>0 && Time.realtimeSinceStartupAsDouble>timeout)
        {
            Debug.LogError("BENCH timeout");EditorApplication.Exit(2);
        }
    }
    void FromSeat(string name)
    {
        var prior=RenderTexture.active;
        var snap=new Texture2D(output.width,output.height,TextureFormat.RGB24,false);
        try
        {
            RenderTexture.active=output;
            snap.ReadPixels(new Rect(0,0,output.width,output.height),0,0);
            snap.Apply();
            System.IO.File.WriteAllBytes("HouseSeat"+name+".png",snap.EncodeToPNG());
        }
        finally{RenderTexture.active=prior;Destroy(snap);}
    }
    // Opt-in diagnosis in the isolated editor only. Bracket each native
    // player-loop stage. Record into fixed storage, then print after the turn.
    sealed class Intervals : IDisposable
    {
        readonly PlayerLoopSystem original;
        readonly double[] elapsed=new double[2048];
        readonly string[] labels=new string[2048];
        readonly int[] sample=new int[2048];
        public int tick=-1;
        int n;
        double last;
        string stage;
        void CanvasStart()=>Stamp("preWillRender");
        void CanvasFinish()=>Stamp("willRender");
        static string[] Watch()
        {
            var widgets=FindObjectsByType<UnityEngine.UI.Text>()
                .Where(w=>w.isActiveAndEnabled && w.text.Length>0)
                .Select(w=>w.name+" "+w.font?.name+" "+w.text.Replace('\n',' ').Substring(0,Math.Min(w.text.Length,60))).ToList();
            foreach(var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>())
            {
                if(!doc.isActiveAndEnabled || doc.rootVisualElement==null)continue;
                var labels=UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.TextElement>(doc.rootVisualElement).ToList();
                foreach(var element in labels)
                {
                    var text=element.text;
                    if(string.IsNullOrEmpty(text) || element.worldBound.width<=0 || element.worldBound.height<=0)continue;
                    widgets.Add(doc.name+" "+element.name+" "+text.Replace('\n',' ').Substring(0,Math.Min(text.Length,60)));
                }
            }
            return widgets.ToArray();
        }
        string[] before;
        public Intervals()
        {
            original=PlayerLoop.GetCurrentPlayerLoop();
            var tree=original;
            tree.subSystemList=tree.subSystemList.Select(group=>
            {
                if(group.subSystemList==null)return group;
                group.subSystemList=group.subSystemList.SelectMany(part=>
                {
                    string name=part.type?.Name??"custom";
                    return new[]{new PlayerLoopSystem{type=typeof(Intervals),updateDelegate=()=>Stamp(name)},part};
                }).ToArray();
                return group;
            }).ToArray();
            PlayerLoop.SetPlayerLoop(tree);
            before=Watch();
            Canvas.preWillRenderCanvases+=CanvasStart;
            Canvas.willRenderCanvases+=CanvasFinish;
        }
        public void Stamp(string next)
        {
            double now=Time.realtimeSinceStartupAsDouble;
            if(stage!=null && now-last>.001 && n<elapsed.Length)
            {
                labels[n]=stage;sample[n]=tick;elapsed[n++]=(now-last)*1000;
            }
            stage=next;last=now;
        }
        public void Dispose()
        {
            PlayerLoop.SetPlayerLoop(original);
            Canvas.preWillRenderCanvases-=CanvasStart;
            Canvas.willRenderCanvases-=CanvasFinish;
            var after=Watch();
            foreach(var item in after.Except(before).Take(12))Debug.Log("ADDED WIDGET "+item);
            foreach(var item in before.Except(after).Take(12))Debug.Log("OLD WIDGET "+item);
            for(int i=0;i<n;i++)
            {
                if(sample[i]<0)Debug.Log($"SLICE {labels[i]} {elapsed[i]:F3} ms");
                else if(elapsed[i]>=4 || sample[i] is >=220 and <=226)
                    Debug.Log($"PORT frame={sample[i]} distance={128-.5f*sample[i]:F1}m {labels[i]} {elapsed[i]:F3} ms");
            }
        }
    }
    IEnumerator Measure(string task)
    {
        var durations=new double[70+Size];
        var renders=new double[70+Size];
        double slow=0;
        int arrival=0;
        double last=Time.realtimeSinceStartupAsDouble;
        double submit=0,remaining=0;
        for(int i=0;i<70;i++)
        {
            lens.Render();
            double drawn=Time.realtimeSinceStartupAsDouble;
            yield return null;
            double now=Time.realtimeSinceStartupAsDouble;
            durations[i]=(now-last)*1000;
            renders[i]=(drawn-last)*1000;
            if(i==0){submit=1000*(drawn-last);remaining=1000*(now-drawn);}
            if(now-last>slow){slow=now-last;arrival=i;}
            last=now;
        }
        long used=Profiler.GetMonoUsedSizeLong();
        using var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",Size);
        using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",Size);
        long initial=GC.GetAllocatedBytesForCurrentThread();
        long marker=initial;
        var guard=new byte[4096];
        GC.KeepAlive(guard);
        bool counts=GC.GetAllocatedBytesForCurrentThread()-marker>=4096;
        initial=GC.GetAllocatedBytesForCurrentThread();
        int first=GC.CollectionCount(0);
        double prior=Time.realtimeSinceStartupAsDouble;
        for(int i=0;i<Size;i++)
        {
            lens.Render();
            renders[70+i]=(Time.realtimeSinceStartupAsDouble-prior)*1000;
            yield return null;
            double next=Time.realtimeSinceStartupAsDouble;
            durations[70+i]=times[i]=(next-prior)*1000;
            prior=next;
        }
        long bytes=(GC.GetAllocatedBytesForCurrentThread()-initial)/Size;
        int cycles=GC.CollectionCount(0)-first;
        long mem=Profiler.GetTotalAllocatedMemoryLong()/1048576;
        long managed=Profiler.GetMonoUsedSizeLong()-used;
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "WARM {0} peak={1:F1} at={2} managedDeltaKiB={3}",task,slow*1000,arrival,managed/1024));
        gc.Stop();draws.Stop();
        if(Environment.GetCommandLineArgs().Contains("-passageTimes"))
        {
            string Values(double[] data)=>string.Join(",",data.Select(x=>x.ToString("F3",CultureInfo.InvariantCulture)));
            Debug.Log($"TIMES {task} {Values(durations)}");
            Debug.Log($"RENDERS {task} {Values(renders)}");
        }
        Array.Sort(times);
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "BENCH {0} frames={1} p50={2:F2} p95={3:F2} peak={4:F2} BPerFrame={5} collections={6} allocatedMiB={7}",
            task,Size,times[Size/2],times[121],times[Size-1],counts?bytes:-1,cycles,mem));
        Debug.Log($"SEAT {task} firstRender={submit:F2} firstRest={remaining:F2}");
        if(task is "migration" or "helm" or "mooring")FromSeat(task);
        var meshes=Resources.FindObjectsOfTypeAll<Mesh>();
        var textures=Resources.FindObjectsOfTypeAll<Texture>();
        var renderers=FindObjectsByType<Renderer>();
        string Counter(ProfilerRecorder source)
        {
            if(!source.Valid || source.Count<Size-1)return "n/a";
            var samples=source.ToArray().Select(x=>x.Value).OrderBy(v=>v).ToArray();
            return samples[^1]<=0?"n/a":$"{samples[64]}/{samples[121]}/{samples[^1]}";
        }
        Debug.Log($"CENSUS {task} GC={Counter(gc)} draws={Counter(draws)} renderers={renderers.Length} visible={renderers.Count(r=>r.isVisible)} meshes={meshes.Length}/{meshes.Sum(m=>Profiler.GetRuntimeMemorySizeLong(m))/1048576}MiB textures={textures.Length}/{textures.Sum(t=>Profiler.GetRuntimeMemorySizeLong(t))/1048576}MiB");
        if(task=="anchored" || task=="shore")
            foreach(var group in renderers.GroupBy(r=>r.transform.parent && r.transform.parent.parent?r.transform.parent.parent.name:r.name).OrderByDescending(g=>g.Count()).Take(16))
                Debug.Log($"CLUSTER {task} {group.Key} {group.Count()} visible={group.Count(r=>r.isVisible)} distance={Vector3.Distance(lens.transform.position,group.First().transform.position):0}");
    }
    // This part runs on the candidate only. Keep the same harness
    // compilable against a control from before the new voyage types.
    IEnumerator MeasureDeck(CoopSession session,object host,BoatTestPlayer motor,FishingProfile profile,OceanRenderer sea)
    {
        var hull=profile.Boat;
        hull.AnchorDown=1;hull.Underway=false;
        void OnDeck()
        {
            motor.Board(hull.PlayerSpawns[0]);
            motor.SetNetworkState(false,true,0);
            motor.AcceptReplicaPose(motor.transform.position,Vector3.zero,0,hull.GetComponent<Rigidbody>());
            motor.GetComponent<PlayerVitals>().ApplyNetworkState(90,0);
            Physics.SyncTransforms();
        }
        void Face(Vector3 point)
        {
            var aim=Quaternion.LookRotation(point-motor.View.position).eulerAngles;
            motor.RestoreLook(Quaternion.Euler(0,aim.y,0),Mathf.DeltaAngle(0,aim.x));
        }
        OnDeck();
        Set(session,"nextPass",0f);
        bool detail=Environment.GetCommandLineArgs().Contains("-firstLight");
        if(detail)Set(session,"lookAtRun",float.MaxValue);
        var start=Time.realtimeSinceStartupAsDouble;
        Call(session,"SimulateMigration");
        double plot=(Time.realtimeSinceStartupAsDouble-start)*1000;
        var run=Get(session,"migration");
        if((string)Get(run,"id")=="PetrelLights")
        {
            var water=typeof(Seafloor).Assembly.GetType("BelowTheSurface.Ocean.MidnightShoal");
            var point=(Vector3)water.GetMethod("Water",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new[]{run,(object).48f});
            if(detail)
            {
                // Keep the authoritative fish, observer and clock unchanged.
                // First submit only the light effect, then turn the camera.
                Set(run,"start",Time.time-42);
                Call(Get(session,"lanternRun"),"Draw",run,Time.time,motor.View.position);
                yield return Measure("lanterns");
                var defer=Environment.GetCommandLineArgs().Contains("-deferPrompt");
                var prompt=(UnityEngine.UI.Text)Get(motor.GetComponent<DiveInteraction>(),"prompt");
                if(defer)prompt.enabled=false;
                if(Environment.GetCommandLineArgs().Contains("-slices"))
                {
                    using var watch=new Intervals();
                    yield return null;
                    watch.Stamp("face");
                    Face(point);
                    for(int i=0;i<4;i++)
                    {
                        watch.Stamp("sightline");
                        lens.Render();
                        watch.Stamp("after manual submission");
                        yield return null;
                        watch.Stamp("next frame");
                    }
                }
                Face(point);
                yield return Measure("turn");
                if(Environment.GetCommandLineArgs().Contains("-slices"))
                {
                    Face(motor.View.position*2-point);
                    yield return Measure("away");
                    Face(point);
                    yield return Measure("again");
                    if(defer)
                    {
                        using var watch=new Intervals();
                        yield return null;
                        watch.Stamp("enable prompt");
                        prompt.enabled=true;
                        for(int i=0;i<6;i++){lens.Render();yield return null;}
                    }
                }
                Set(run,"start",Time.time-42);
                Set(session,"migration",run);
                Call(session,"DisplayMigration");
                Call(session,"SimulateMigration");
                yield return Measure("surface");
                Debug.Log($"SEAT before sight={Get(profile.Harbor,"sawMidnight")}");
            }
            Set(run,"start",Time.time-42);
            Set(session,"migration",run);
            Face(point);
            start=Time.realtimeSinceStartupAsDouble;
            Call(session,"DisplayMigration");
            double draw=(Time.realtimeSinceStartupAsDouble-start)*1000;
            Set(session,"lookAtRun",0f);
            start=Time.realtimeSinceStartupAsDouble;
            Call(session,"SimulateMigration");
            double sight=(Time.realtimeSinceStartupAsDouble-start)*1000;
            Debug.Log($"SEAT plot={plot:F2} draw={draw:F2} sight={sight:F2} credited={Get(profile.Harbor,"sawMidnight")} range={Vector3.Distance(point,motor.View.position):F1}");
            yield return Measure("migration");
            Debug.Log($"SEAT alignment={Vector3.Dot(motor.View.forward,(point-motor.View.position).normalized):F3} credited={Get(profile.Harbor,"sawMidnight")}");
            if(Environment.GetCommandLineArgs().Contains("-rail"))
            {
                // Test the same tide again from both rail and bow, keeping
                // the first camera at the actual deck spawn as a control.
                foreach(float tide in new[]{.4f,.59f})
                {
                    string spot=tide<.5f?"rail":"bow";
                    Set(run,"start",Time.time-tide*84);
                    Set(session,"migration",run);
                    var crest=(Vector3)water.GetMethod("Water",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new[]{run,(object)tide});
                    var seat=hull.transform.InverseTransformPoint(hull.PlayerSpawns[0].position);
                    var local=hull.transform.InverseTransformPoint(crest);
                    if(tide<.5f)
                    {
                        seat.x=local.x>0?.424f:-.424f;seat.z=.394f;
                        var feet=hull.transform.TransformPoint(hull.SafeDeckPoint(seat,.297f));
                        motor.AcceptReplicaPose(feet,Vector3.zero,0,hull.GetComponent<Rigidbody>());
                    }
                    else
                    {
                        // Walk the actual capsule forward from the rail. An
                        // earlier warp on the stem lost ground contact.
                        var cc=motor.GetComponent<CharacterController>();
                        var here=hull.transform.InverseTransformPoint(motor.transform.position);
                        for(int step=0;step<38;step++)
                        {
                            var p=hull.transform.InverseTransformPoint(motor.transform.position);
                            var goal=hull.SafeDeckPoint(new Vector3(.04f,p.y,1.223f),.31f);
                            var stride=Vector3.ClampMagnitude(hull.transform.TransformVector(goal-p),.049f);
                            cc.Move(stride-.013f*hull.transform.up);
                            yield return null;
                        }
                        var there=hull.transform.InverseTransformPoint(motor.transform.position);
                        Debug.Log($"SEAT walk start={here} end={there} aboard={motor.Aboard}");
                    }
                    Physics.SyncTransforms();
                    Face(new Vector3(crest.x,sea.Settings.waterLevel-.24f,crest.z));
                    Call(session,"DisplayMigration");
                    yield return Measure(spot);
                    FromSeat(spot);
                    Debug.Log($"SEAT {spot} attached={motor.Aboard} alignment={Vector3.Dot(motor.View.forward,(crest-motor.View.position).normalized):F3}");
                }
            }
            Set(run,"start",Time.time-92);
            Set(session,"migration",run);
            Call(session,"SimulateMigration");
        }
        else Debug.LogError("BENCH missing night run");
        var home=((IDictionary)Get(session,"berths"))[1];
        void Market(int command)
        {
            Set(Get(host,"Harbor"),"orderAt",0f);
            Call(session,"HarborOrder",1,host,new CoopInput{slot=121,specimen=command,aquarium=0,revision=(int)Get(home,"packSerial")});
        }
        OnDeck();Market(100);
        if(Get(home,"pack")!=null)
        {
            Call(session,"RenderMarket");
            var body=(Transform)Get(session,"marketFrame");
            if(!body){Debug.LogError("BENCH no town");yield break;}
            yield return null;
            Face(body.position);
            yield return Measure("mooring");
            Call(session,"OpenChapter",8,0);
            Set(session,"listingGroup",8);
            Call(session,"FillLedger");
            Call(session,"BoardPack");
            var page=FindObjectsByType<UnityEngine.UIElements.UIDocument>().Single(x=>x.rootVisualElement==Get(session,"ledger"));
            page.panelSettings.targetTexture=overlay;
            if(Get(session,"production")==null)Debug.LogError("BENCH station closed");
            else yield return Measure("stations");
            page.panelSettings.targetTexture=null;
            Call(session,"CloseLedger");Market(-1);
            yield return null;
        }
        else Debug.LogError("BENCH missing market");
        OnDeck();
        var record=profile.Harbor;
        Set(record,"fleet",(int)Get(record,"fleet")|16);
        Set(record,"recorder",3);Set(record,"railPass",4);
        Call(session,"PressureOrder",1,host,new CoopInput{slot=1,revision=(int)Get(session,"pressureNumber")});
        if(Get(session,"capsule")==null){Debug.LogError("BENCH missing tender");yield break;}
        yield return null;
        yield return Measure("helm");
        Call(session,"DockPressure",true);
        yield return null;
    }
    IEnumerator Start()
    {
        timeout=Time.realtimeSinceStartupAsDouble+360;
        Application.targetFrameRate=-1;
        QualitySettings.vSyncCount=0;
        for(int i=0;i<40;i++)yield return null;
        var session=FindAnyObjectByType<CoopSession>();
        var motor=FindAnyObjectByType<BoatTestPlayer>();
        var profile=motor.GetComponent<FishingProfile>();
        var sea=OceanRenderer.Active;
        var scene=FindAnyObjectByType<UnderwaterEnvironment>();
        if(!profile.AtHarbor || !sea || sea.FloorSeed!=Key)
        {
            Debug.LogError("BENCH wrong initial scene or map");EditorApplication.Exit(3);yield break;
        }
        scene.SetHour(sea,14.2f);
        sea.ClimateOverrides=66;sea.SetGale(false);
        // Batch editor game view can ignore -screen-width. Render the active
        // player camera exactly once into the same target in both copies.
        lens=Camera.main;
        output=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        output.Create();
        overlay=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        overlay.Create();
        lens.enabled=false;lens.targetTexture=output;lens.aspect=16f/9;
        Debug.Log($"BENCH CONFIG {lens.pixelWidth}x{lens.pixelHeight} quality={QualitySettings.GetQualityLevel()} seed={sea.FloorSeed} position={motor.transform.position}");
        yield return Measure("shore");
        Call(session,"ShowLedger");
        var sheet=FindObjectsByType<UnityEngine.UIElements.UIDocument>().Single(x=>x.rootVisualElement==Get(session,"ledger"));
        sheet.panelSettings.targetTexture=overlay;
        yield return Measure("ledger");
        sheet.panelSettings.targetTexture=null;
        Call(session,"CloseLedger");
        var host=((IDictionary)Get(session,"peers"))[1];
        Call(session,"LeavePier",Get(session,"primary"));
        Call(session,"SetSail",host);
        Physics.SyncTransforms();
        if(profile.AtHarbor){Debug.LogError("BENCH moored");EditorApplication.Exit(4);yield break;}
        scene.SetHour(sea,14.2f);
        yield return Measure("anchored");
        sea.ClimateOverrides=36;sea.SetGale(true);
        yield return Measure("frozen");
        sea.ClimateOverrides=66;sea.SetGale(false);
        scene.SetHour(sea,23.85f);
        yield return Measure("night");
        var path=Environment.GetCommandLineArgs();
        if(path.Contains("-nearPetrel"))
        {
            var field=profile.Harbor.GetType().GetField("petrel",Any);
            if(field!=null && field.GetValue(profile.Harbor) is object site)
            {
                if(path.Contains("-deck"))yield return MeasureDeck(session,host,motor,profile,sea);
                var point=(Vector3)Get(site,"origin");
                motor.ServerControlled=true;
                motor.RestoreMotion(point+Vector3.back*5,Vector3.zero,0,1,1,null);
                motor.SetNetworkState(true,false,0);
                motor.View.LookAt(point+Vector3.up);
                motor.GetComponent<PlayerVitals>().ApplyNetworkState(100,7);
                yield return Measure("petrel");
                scene.SetHour(sea,14.2f);
                IEnumerator Visit(object place,string fieldName,string label,Vector3 offset,Vector3 focus)
                {
                    if(place==null || Get(place,fieldName) is not Vector3 mark || mark==default)
                    {
                        Debug.Log("WARM skipped "+label);
                        yield break;
                    }
                    var vitals=motor.GetComponent<PlayerVitals>();
                    void Pose(Vector3 at)
                    {
                        motor.RestoreMotion(at,Vector3.zero,0,1,1,null);
                        motor.SetNetworkState(true,false,0);
                        motor.View.LookAt(mark+focus);
                        vitals.ApplyNetworkState(100,Mathf.Max(0,profile.SeaLevel-motor.View.position.y));
                    }
                    // Retain the abrupt jump as the default stress case. This
                    // additional route samples the actual distance thresholds
                    // with the diver and camera advancing 15 cm per frame.
                    if(label=="cavern" && path.Contains("-glideMorrow"))
                    {
                        var from=motor.transform.position;
                        float length=Vector3.Distance(from,mark+offset);
                        int steps=Mathf.Max(2,Mathf.CeilToInt(length/.15f));
                        var route=new double[steps];
                        double previous=Time.realtimeSinceStartupAsDouble;
                        int worst=0;
                        for(int k=0;k<steps;k++)
                        {
                            Pose(Vector3.Lerp(from,mark+offset,(k+1f)/steps));
                            lens.Render();
                            yield return null;
                            double now=Time.realtimeSinceStartupAsDouble;
                            route[k]=(now-previous)*1000;
                            previous=now;
                            if(route[k]>route[worst])worst=k;
                        }
                        double peak=route[worst];
                        Array.Sort(route);
                        Debug.Log($"SWIM cavern length={length:F1} frames={steps} p50={route[steps/2]:F2} p95={route[Mathf.CeilToInt(steps*.95f)-1]:F2} peak={peak:F2} frame={worst}");
                    }
                    Pose(mark+offset);
                    yield return Measure(label);
                }
                yield return Visit(Get(site,"morrow"),"center","cavern",new Vector3(0,.1f,-4),Vector3.up*1.45f);
                yield return Visit(Get(site,"gannet"),"crossing","mines",new Vector3(0,.15f,-4),Vector3.up*1.4f);
                yield return Visit(Get(site,"reef"),"origin","reef",new Vector3(-2,2,-6),Vector3.up);
                var sound=Get(site,"sound");
                yield return Visit(sound,"derrick","rig",new Vector3(-10,1,-16),Vector3.up*3);
                if(path.Contains("-glide") && sound!=null)
                {
                    var town=(Vector3)Get(sound,"quay");
                    var referencePoint=town+new Vector3(0,1,-16.5f);
                    Debug.Log($"BANKS port={town} railway={Vector3.Distance(referencePoint,(Vector3)Get(sound,"railway")):F2} rig={Vector3.Distance(referencePoint,(Vector3)Get(sound,"derrick")):F2}");
                    // Measure the submission and the following game frame separately.
                    // Install the observer before the approach and log only afterwards.
                    using var breakdown=path.Contains("-glideProfile")?new Intervals():null;
                    var submits=new double[237];
                    var frames=new double[237];
                    var memory=new long[237];
                    double prior=Time.realtimeSinceStartupAsDouble;
                    int worst=0,late=0;
                    double peak=0,after=0;
                    for(int i=0;i<=236;i++)
                    {
                        if(breakdown!=null){breakdown.tick=i;breakdown.Stamp("approach pose");}
                        motor.RestoreMotion(town+new Vector3(0,1,-128+.5f*i),Vector3.zero,0,1,1,null);
                        motor.SetNetworkState(true,false,0);
                        motor.View.LookAt(town+Vector3.up*2);
                        breakdown?.Stamp("approach render");
                        lens.Render();
                        double submitted=Time.realtimeSinceStartupAsDouble;
                        submits[i]=(submitted-prior)*1000;
                        breakdown?.Stamp("approach resume");
                        yield return null;
                        breakdown?.Stamp("approach results");
                        frames[i]=(Time.realtimeSinceStartupAsDouble-submitted)*1000;
                        memory[i]=GC.GetTotalMemory(false);
                        double next=Time.realtimeSinceStartupAsDouble;
                        double lapse=(next-prior)*1000;
                        if(lapse>peak){peak=lapse;worst=i;}
                        if(i>5 && lapse>after){after=lapse;late=i;}
                        prior=next;
                    }
                    for(int i=1;i<=236;i++)
                    {
                        if(frames[i]+submits[i]<14 && i!=late && i!=worst)continue;
                        Debug.Log($"APPROACH distance={128-.5f*i:F1}m render={submits[i]:F2} ms next={frames[i]:F2} ms managedDeltaKiB={(memory[i]-memory[i-1])/1024}");
                    }
                    Debug.Log($"GLIDE starts at 128 m, peak={peak:F2} at={128-.5f*worst:F1}m after first six={after:F2} at={128-.5f*late:F1}m");
                }
                yield return Visit(sound,"quay","port",new Vector3(-5,1,-13),Vector3.up*1.3f);
                yield return Visit(sound,"quay","rotunda",new Vector3(0,.1f,16.3f),new Vector3(0,1.7f,19.48f));
                for(int turn=1;turn<=2;turn++)
                {
                    yield return Visit(sound,"quay","far"+turn,new Vector3(0,2,-108),Vector3.up);
                    yield return Visit(sound,"quay","near"+turn,new Vector3(-5,1,-13),Vector3.up*1.3f);
                }
            }
        }
        lens.targetTexture=null;lens.enabled=true;
        output.Release();overlay.Release();
        Destroy(output);Destroy(overlay);
        Debug.Log("BENCH DONE");
        EditorApplication.Exit(0);
    }
}
#endif
