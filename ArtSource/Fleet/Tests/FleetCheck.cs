#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections;
using System.Reflection;
using System.IO;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Boats;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;
using BelowTheSurface.Multiplayer;
using Station = BelowTheSurface.Inventory.FishingProfile.Station;
using UnityEngine.UIElements;
[DefaultExecutionOrder(31900)]
public class FleetCheck : MonoBehaviour
{
    int fails,checks;
    int tick;
    public static void Run()
    {
        SessionState.SetBool("fleetCheck",true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        if (!SessionState.GetBool("fleetCheck",false)) return;
        SessionState.EraseBool("fleetCheck");
        new GameObject("Fleet QA").AddComponent<FleetCheck>();
    }

    const BindingFlags F = BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
    static object Read(object o,string field) => o.GetType().GetField(field,F).GetValue(o);
    static void Write(object o,string field,object value) => o.GetType().GetField(field,F).SetValue(o,value);
    static object Call(object o,string method,params object[] args) => o.GetType().GetMethod(method,F).Invoke(o,args);
    void Check(bool ok,string what)
    {
        checks++;
        if (!ok) { fails++; Debug.LogError("FLEET FAIL "+what); }
    }
    void Update(){ if(++tick>3700)EditorApplication.Exit(3); }

    IEnumerator Start()
    {
        if(!DiveDisplay.Active)new GameObject("QA").AddComponent<DiveDisplay>();
        for(int i=0;i<9;i++)yield return null;
        Time.captureDeltaTime=1f/30;
        var profile=FindAnyObjectByType<FishingProfile>();
        var motor=profile.GetComponent<BoatTestPlayer>();
        var interaction=profile.GetComponent<DiveInteraction>();
        var boat=profile.Boat;
        var hull=boat.transform;
        var body=boat.GetComponent<Rigidbody>();
        var session=FindAnyObjectByType<CoopSession>();
        var env=FindAnyObjectByType<UnderwaterEnvironment>();
        env.SetHour(OceanRenderer.Active,15.65f);
        motor.ServerControlled=true;
        profile.Load(null);
        profile.AdjustDevCash(850000);
        profile.AdjustDevCash(250000);
        var cam=Camera.main;
        var rt=new RenderTexture(1360,800,24,RenderTextureFormat.DefaultHDR);
        void Picture(string file,Vector3 position,Vector3 aim,float fov)
        {
            var r=cam.transform.rotation;var p=cam.transform.position;float angle=cam.fieldOfView;
            var renderers=profile.GetComponentsInChildren<Renderer>().Where(x=>x.enabled).ToArray();
            var signs=hull.GetComponentsInChildren<Canvas>().Where(x=>x.enabled).ToArray();
            if(!file.EndsWith("Dock"))foreach(var sign in signs)sign.enabled=false;
            foreach(var part in renderers)part.enabled=false;
            cam.targetTexture=rt;cam.fieldOfView=fov;
            cam.transform.position=hull.TransformPoint(position);
            cam.transform.LookAt(hull.TransformPoint(aim),hull.up);
            cam.Render();
            RenderTexture.active=rt;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            File.WriteAllBytes("Logs/"+file+".png",tex.EncodeToPNG());Destroy(tex);
            RenderTexture.active=null;cam.targetTexture=null;
            cam.transform.SetPositionAndRotation(p,r);cam.fieldOfView=angle;
            foreach(var part in renderers)part.enabled=true; foreach(var sign in signs)sign.enabled=true;
        }
        void Move(Vector2 dir){motor.StepNetworkInput(dir,0,hull.eulerAngles.y,0,false,1f/30);}
        void Stand(float x,float z)
        {
            motor.RestoreMotion(hull.TransformPoint(new Vector3(x,.113f,z)),Vector3.zero,0,1,1,body);
            motor.SetNetworkState(false,true,0);
            for(int j=0;j<5;j++) Move(Vector2.zero);
        }
        void Aim(Station station)
        {
            motor.View.LookAt(profile.StationPoint(station)+motor.View.position-motor.StationEye);
            Check(profile.Near(station)&&profile.Focus==station,boat.HullTier+" "+station+" found "+profile.Focus+" from "+hull.InverseTransformPoint(motor.transform.position));
        }
        var peers=(IDictionary)Read(session,"peers");
        var peer=System.Activator.CreateInstance(typeof(CoopSession).GetNestedType("Peer",BindingFlags.NonPublic));
        Write(peer,"Diver",Read(session,"local"));
        const int total = 18;
        Check(BoatPrefab.HullCount==total,"18 hulls");
        foreach(int i in new[]{3,4,15})
        {
            boat.ReceiveHold(new BoatPrefab.Hold{hullTier=i,legacyCount=90});
            Check(boat.HullTier==2&&boat.Storage.legacyCount==90,"early save "+i);
        }
        foreach(int i in new[]{3,4})
        {
            boat.ReceiveHold(new BoatPrefab.Hold{windward=true,undertow=i==4,legacyCount=87,rescueLevel=2});
            Check(boat.HullTier==i&&boat.Storage.legacyCount==87&&boat.Storage.rescueLevel==2,"legacy ownership "+i);
        }
        boat.ReceiveHold(new BoatPrefab.Hold{rescueLevel=1});
        profile.Cargo.legacyCount=3;
        foreach(var old in new[]{(11,"Iceblink",13),(12,"Starveil",11),(13,"Redshift",12)})
        {
            boat.ReceiveHold(new BoatPrefab.Hold{fleetTier=old.Item1,crownfin=true});
            Check(boat.HullTier==old.Item3&&BoatPrefab.HullName(boat.HullTier)==old.Item2,"preserve "+old.Item2);
        }
        boat.ReceiveHold(new BoatPrefab.Hold{rescueLevel=1});
        float lastSpan=0, lastBeam=0;
        for(int n=1;n<=total;n++)
        {
            var tag=BoatPrefab.HullName(n);
            Physics.SyncTransforms();
            if(n>1)
            {
                if(n<=3)Stand(0,-1.42f);else Stand(.55f,-1.904f);
                Aim(Station.Gear);
                if(n==2)
                {
                    var shop=profile.GetComponent<FishingHUD>();
                    shop.Show(true);
                    var root=(VisualElement)Read(shop,"view");
                    var section=Read(shop,"section");
                    Write(shop,"section",System.Enum.Parse(section.GetType(),"Hull"));
                    for(int page=1;page<=total;page++)
                    {
                        Write(shop,"page",page-1);
                        Call(shop,"Refresh");
                        Check(root.Q<Label>("page").text==page+" / "+total&&root.Q<Button>("next").enabledSelf==(page<total)&&root.Q<Button>("prev").enabledSelf==(page>1),"navigation "+page);
                        Check(root.Q<Label>("product").text==BoatPrefab.HullName(page),"label "+page);
                        Check(root.Q<UnityEngine.UIElements.Image>("portrait").image==boat.HullPreview(page),"picture "+page);
                    }
                    Check(!profile.CargoAction("bellBuy",0),"bell locked on Tidefin");
                    shop.Close();
                    Aim(Station.Gear);
                }
                long previous=profile.Balance;
                Check(!profile.CargoAction("hull",n+1),"skip "+n);
                bool bought=profile.CargoAction("hull",n);
                Check(bought&&profile.Balance==previous-boat.HullCost(n),"buy "+tag);
                if(!bought)boat.ReceiveHold(new BoatPrefab.Hold{crownfin=true,fleetTier=n>=3?n:0,rescueLevel=1});
            }
            if(n==2)
            {
                Stand(0,-1.42f); Aim(Station.Gear);
                var shop=profile.GetComponent<FishingHUD>();
                shop.Show(true);
                Write(shop,"section",System.Enum.Parse(Read(shop,"section").GetType(),"BoatGear"));
                Write(shop,"page",1);
                Call(shop,"Refresh");
                Check(((VisualElement)Read(shop,"view")).Q<Label>("page").text=="2 / 2","boat gear bell page");
                long beforeBell=profile.Balance;
                Check(profile.CargoAction("bellBuy",0)&&boat.HasBell&&profile.Balance==beforeBell-boat.bellPrice,"bell purchase");
                Check(!profile.CargoAction("bellBuy",0),"bell already owned");
                Call(shop,"Refresh");
                shop.Close();
                boat.Bell.Display(boat);
                Check(Read(boat.Bell,"model") is GameObject bellModel && bellModel && bellModel.transform.Find("Hatch"),"Nautilus model");
            }
            boat.ReceiveHold(JsonUtility.FromJson<BoatPrefab.Hold>(JsonUtility.ToJson(boat.Storage)));
            Check(boat.HasBell==(n>=2),"bell ownership "+tag);
            Check(boat.HullTier==n&&boat.Storage.hullTier==n&&boat.Storage.rescueLevel==1&&profile.Cargo.legacyCount==3,"save "+tag);
            Check(boat.HullPreview(n),"preview "+tag);
            Check(profile.CargoLimit==(n==1?35:40+10*(n-2)),"hold "+tag+" "+profile.CargoLimit);
            Physics.SyncTransforms();
            for(int k=0;k<12;k++){yield return null;Move(Vector2.zero);}
            var dock=boat.GetComponentInChildren<VacuumDock>();
            Check(dock && Vector3.Distance(dock.transform.position,profile.Outlet)<.01f &&
                dock.GetComponent<MeshRenderer>().sharedMaterials[1].color==boat.DockPaint,"vacuum fitting "+tag);
            int i=0;
            foreach(var lod in boat.GetComponentInChildren<LODGroup>().GetLODs())
            {
                var r=lod.renderers[0];var m=r.GetComponent<MeshFilter>().sharedMesh;
                Check(m.name.Contains(tag+"_LOD"+i)&&m.subMeshCount==2&&r.sharedMaterials.All(x=>x&&x.shader.isSupported),"mesh "+tag+" "+i+" "+m.name);
                if(n>=3)Check(r.sharedMaterials[0].name=="FleetLacquer"&&r.sharedMaterials[1].name=="FleetGlass","materials "+tag+" "+i);
                i++;
            }
            Check(i==3,"three LODs");
            var controllers=hull.GetComponentsInChildren<MarineFixture>().Where(x=>x.name=="Breaker lever").Count();
            Check(controllers==(n>=3?2:0),"breakers "+tag);
            Debug.Log("FLEET "+n+" "+tag+" / "+boat.RiggingSource.bounds.size+" / "+profile.Balance+" / winch "+hull.InverseTransformPoint(boat.Windlass.position).ToString("F3"));
            if(n<3){
                if(n==2)Picture("Crownfin",new(-10.5f,5.18f,6.33f),new(0,1.07f,.09f),27);
                continue;
            }
            float w=boat.HalfBeam;
            if(n>=13)
            {
                float length=boat.BowLength+boat.SternLength;
                Check(length>lastSpan&&w>lastBeam,"longer and wider "+tag);
                lastSpan=length;
                lastBeam=w;
            }
            foreach(int sign in new[]{-1,1})
            {
                void Swim(float z)
                {
                    motor.RestoreMotion(hull.TransformPoint(new Vector3(sign*(w+.61f),-1.19f,z)),Vector3.zero,0,1,1,null);
                    motor.SetNetworkState(true,false,0);
                }
                Swim(1.61f);
                Check(!motor.BeginClimb(hull),"blocked rail "+tag);
                Swim(.06f);
                Check(interaction.CanBoard(),"grip "+tag);
                Check(motor.BeginClimb(hull),"enter "+tag);
                motor.DropFromRail();
                Check(!motor.Climbing,"cancel "+tag);
                Swim(-.06f);
                Check(motor.BeginClimb(hull),"resume "+tag);
                motor.HoldClimb(true);Write(motor,"climbTime",Time.time-7);Call(motor,"AdvanceClimb");
                for(int k=0;k<8;k++)Move(Vector2.zero);
                Check(motor.OnDeck&&Mathf.Abs(hull.InverseTransformPoint(motor.transform.position).x)<w-.45f,"landing "+tag+" "+sign);
            }
            foreach(var sp in boat.PlayerSpawns)
            {
                motor.Board(sp);
                for(int k=0;k<12;k++)Move(Vector2.zero);
                Check(motor.OnDeck&&Vector3.Distance(sp.position,motor.transform.position)<.33f,"spawn "+tag+" "+sp.name);
            }
            Stand(0,-1.34f);
            for(int k=0;k<(boat.HasAftDeck?Mathf.CeilToInt((boat.BowLength+1.65f)*10.8f):68);k++)Move(Vector2.up);
            var fore=hull.InverseTransformPoint(motor.transform.position);
            Check(fore.z>boat.BowLength-1.84f&&fore.y<.195f,"walk "+tag+" "+fore);
            if(boat.HasAftDeck)
            {
                Check(Mathf.Abs(boat.transform.lossyScale.y-1.3f)<.001f,"unchanged height scale");
                Check(w>2.95f && boat.BowLength+boat.SternLength>18,"extended hull dimensions");
                foreach(int side in new[]{-1,1})
                {
                    float lane=n==13?1.814f:w-1.077f;
                    Stand(side*lane,0);
                    for(int k=0;k<Mathf.RoundToInt((boat.SternLength-1.32f)*9.72f);k++)Move(Vector2.down);
                    var aft=hull.InverseTransformPoint(motor.transform.position);
                    Check(motor.OnDeck && aft.z < 2.45f-boat.SternLength && aft.y < .195f,"walk to stern "+tag+side+" "+aft);
                    Stand(0,2.01f-boat.SternLength);
                    for(int k=0;k<16;k++)Move(Vector2.right*side);
                    var across=hull.InverseTransformPoint(motor.transform.position);
                    Check(motor.OnDeck && across.x*side>1.19f && across.y<.195f,"walk across stern "+tag+side+" "+across);
                }
            }
            Stand(w-.85f,-1.565f); Aim(Station.Rope);
            Stand(.48f,-1.88f); Aim(Station.Gear);
            Check(!profile.CargoAction("bellMove",1),"anchor required for bell "+tag);
            Stand(-.435f,-1.871f); Aim(Station.Storage);
            Stand(-.194f,-1.85f); Aim(Station.Vacuum);
            if(n==18 || n==13)
            {
                var eye=profile.Outlet+hull.forward*1.49f+hull.up*.334f;
                var view=motor.View.rotation;
                motor.View.rotation=Quaternion.LookRotation(-hull.forward,hull.up);
                Call(profile.GetComponent<FishingHUD>(),"UpdateSigns");
                Picture(tag+"Dock",hull.InverseTransformPoint(eye),new(-.72f,.837f,-2.54f),62);
                motor.View.rotation=view;
            }
            Stand(w-1.157f,1.52f); Aim(Station.Market);
            Stand(1.529f-w,-1.51f); Aim(Station.DeckLight);
            Check(profile.CargoAction("deckLight",1),"lamp "+tag);
            Aim(Station.Floodlight);
            Check(profile.CargoAction("floodlight",1),"flood "+tag);
            Stand(.931f-w,1.62f); Aim(Station.Anchor);
            Check(Vector3.Distance(boat.Windlass.position,boat.Bow(false))<.08f,"anchor position "+tag);
            peers[77]=peer;
            Write(peer,"WinchUntil",Time.unscaledTime+9);
            for(int cycle=0;cycle<2;cycle++)
            {
                Write(peer,"FinishedStroke",false);
                for(int j=0;j<213;j++)Call(session,"UpdateWinch");
                Check(boat.AnchorDown==(cycle==0?1:0),"windlass stroke "+cycle+" "+tag);
                if(cycle==0 && (n==3 || n>=14))
                {
                    Stand(.48f,-1.88f); Aim(Station.Gear);
                    Check(profile.CargoAction("bellMove",1),"lower Nautilus "+tag);
                    boat.Bell.Tick(boat,false);
                    Check(boat.Bell.Depth>DivingBell.Dock && boat.Bell.Out,"bell deployed "+tag);
                    boat.Bell.Tick(boat,true);
                    Check(boat.Bell.Blocked && boat.Bell.Direction==0,"bell obstruction "+tag);
                    Stand(.931f-w,1.62f); Aim(Station.Anchor);
                    Write(peer,"FinishedStroke",false);
                    Call(session,"UpdateWinch");
                    Check(boat.AnchorDown==1 && boat.WinchDirection==0,"anchor interlock "+tag);
                    boat.Bell.Tick(boat,false);
                    Write(boat.Bell,"nextCommand",0f);
                    Stand(.48f,-1.88f); Aim(Station.Gear);
                    Check(profile.CargoAction("bellMove",-1),"retrieve Nautilus "+tag);
                    for(int k=0;k<8;k++)boat.Bell.Tick(boat,false);
                    Check(!boat.Bell.Out,"bell docked "+tag);
                    Stand(.931f-w,1.62f); Aim(Station.Anchor);
                }
            }
            peers.Remove(77);
            float mean=0,low=100,high=-100;
            int count=0;
            for(int j=0;j<(n==12||boat.HasAftDeck?129:23);j++){
                yield return null;Move(Vector2.zero);
                foreach(int side in new[]{1,-1})
                {
                    var sill=hull.TransformPoint(new Vector3(side*w,.06f,0));
                    if (WaterHeightSampler.TrySample(sill,out var wave)){
                        float air=sill.y-wave.height;
                        mean+=air;count++;low=Mathf.Min(low,air);high=Mathf.Max(high,air);
                    }
                }
            }
            Debug.Log($"AIR {n} min {low:F3} mean {mean/count:F3} max {high:F3}");
            Check(count>0&&mean/count>0&&mean/count<.91f,"low waterline "+tag);
            var finish=new MaterialPropertyBlock();
            boat.RiggingSource.GetPropertyBlock(finish);
            Check(finish.GetVector("_Dynamo").z==1&&finish.GetFloat("_Power")==1,"loaded generator "+tag);
            {
                if(boat.HasAftDeck)
                {
                    // Diver eye height, looking aft across the working deck.
                    Picture(tag+"Aboard",new(0,1.39f,4.41f),new(0,n==15?2.97f:1.72f,-3.1f),n==15?71:61);
                }
                if(n>=14)
                {
                    Check(finish.GetFloat("_Astral")==((n>=17)?1:0),"finish "+tag);
                    Check((finish.GetVector("_Reactor").w>0)==(n>=17),"core "+tag);
                    float span=boat.BowLength+boat.SternLength;
                    // Account for swept wings and overhanging ornaments in the close views.
                    // The Line view uses one lens, distance and aim point across all six hulls.
                    var eye=new Vector3(-span*1.249f,span*(n==16?.776f:.397f),span*.536f);
                    float height=n==15?4.41f:n>=17?2.18f:1.56f;
                    float lead=n switch {14=>.035f,15=>.061f,16=>.073f,_=>.019f};
                    Picture(tag,eye,new(0,height,lead*span),n>=17?33:n==14?30:32);
                    Picture(tag+"Deck",new(-span*.24f,span*1.202f,span*.034f),
                        new(0,.75f,span*(n>=17?-.057f:n==15?.011f:lead-.023f)),n>=17?40:n==15?37:34);
                    Picture(tag+"Line",new(-45.6f,7.8f,1.02f),new(0,2.76f,-.4f),31);
                    env.SetHour(OceanRenderer.Active,18.26f);
                    for(int j=0;j<8;j++){yield return null;Move(Vector2.zero);}
                    Picture(tag+"Dusk",new(-1.192f*span,.318f*span,-.624f*span),
                        new(0,height,span*(n>=17?-.115f:n==16?-.028f:-.065f)),n>=17?34:32);
                    env.SetHour(OceanRenderer.Active,15.65f);
                }
                else if(boat.HasAftDeck)
                {
                    Picture("IceblinkLine",new(-45.6f,7.8f,1.02f),new(0,2.76f,-.4f),31);
                    Picture(tag,new(-22.51f,9.52f,11.26f),new(0,1.11f,.19f),29);
                    Picture("IceblinkDeck",new(-10.9f,15.63f,3.6f),new(0,.35f,.01f),42);
                    Picture("IceblinkStern",new(4.25f,5.17f,-15.89f),new(0,1.692f,-5.86f),41);
                    Picture("IceblinkSteps",new(-24.35f,2.35f,-.398f),new(0,1.573f,-.398f),33);
                    env.SetHour(OceanRenderer.Active,18.93f);
                    for(int j=0;j<9;j++){yield return null;Move(Vector2.zero);}
                    Picture("IceblinkDusk",new(-20.76f,5.93f,-12.46f),new(0,1.201f,-.63f),31);
                    env.SetHour(OceanRenderer.Active,15.65f);
                }
                else Picture(tag,new(-17.7f,5.73f,8.8f),new(0,1.56f,.09f),n<7?23:n<11?26:28);
                if(n==6){
                    Picture("Rescue",new(.12f,1.431f,-.937f),new(w-.16f,.69f,-1.71f),49);
                    Picture("Dynamo",new(.39f,1.286f,-.934f),new(.423f-w,.81f,-1.49f),53);
                    Picture("Walkway",new(-5.35f,7.331f,1.388f),new(0,.26f,.28f),48);
                    Picture("Anchor",new(.465f-w+1.16f,1.585f,1.086f),new(.16f-w,.81f,1.73f),52);
                }
            }
            Stand(1.529f-w,-1.51f); Aim(Station.DeckLight);
            Check(profile.CargoAction("deckLight",0)&&!boat.Storage.deckLit&&boat.Storage.floodLit,"lamp off "+tag);
            Aim(Station.Floodlight);
            Check(profile.CargoAction("floodlight",0)&&!boat.Storage.floodLit,"flood off "+tag);
            yield return null;
            boat.RiggingSource.GetPropertyBlock(finish);
            Check(finish.GetVector("_Dynamo").z==0&&finish.GetFloat("_Power")==0,"generator at rest "+tag);
            if(n==6){
                for(int k=0;k<14;k++)yield return null;
                Picture("Idle",new(.39f,1.286f,-.934f),new(.423f-w,.81f,-1.49f),53);
            }
            if(n==12||boat.HasAftDeck)
            {
                OceanRenderer.Active.SetGale(true);
                for(int k=0;k<25;k++)yield return null;
                Check(OceanRenderer.Gale,"gale active");
                foreach(int sign in new[]{-1,1})
                {
                    motor.RestoreMotion(hull.TransformPoint(new Vector3(sign*(w+.61f),-1.19f,0)),Vector3.zero,0,1,1,null);
                    motor.SetNetworkState(true,false,0);
                    Check(motor.BeginClimb(hull),"begin gale climb "+sign);
                    for(int k=0;k<90&&motor.Climbing;k++){
                        motor.HoldClimb(true);
                        Call(motor,"AdvanceClimb");
                        yield return null;
                    }
                    for(int k=0;k<12;k++){Move(Vector2.zero);yield return null;}
                    Check(!motor.Climbing&&motor.OnDeck,"land in gale "+tag+" "+sign);
                }
                OceanRenderer.Active.SetGale(false);
            }
        }
        Check(!boat.TryUpgradeHull(total+1),"end of shop");
        var save="FleetProbe."+System.Guid.NewGuid().ToString("N");
        Write(boat,"holdKey",save+".cargo");boat.SaveHold();
        boat.ReceiveHold(new BoatPrefab.Hold());
        Check(boat.HullTier==1 && !boat.HasWorkDeck,"restore");
        boat.LoadHold(save);
        Check(boat.HullTier==total&&boat.HasBell,"reload final ship with Nautilus");
        boat.ReceiveHold(new BoatPrefab.Hold());
        PlayerPrefs.DeleteKey(save+".cargo");PlayerPrefs.Save();
        Debug.Log("FLEET DONE "+checks+" checks, "+fails+" failed.");
        EditorApplication.Exit(fails==0?0:1);
    }
}
#endif
