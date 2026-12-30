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
        for(int i=0;i<3;i++)
        {
            int id=i==0?1:i==1?2:7;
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
        StartCoroutine(CheckDiveChart());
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
                if(id!=0 && id!=8)continue;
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
        Debug.Log("SOUNDINGS "+(failures==0?"PASS":"FAIL")+" issues "+failures);
        EditorApplication.Exit(failures==0?0:1);
    }
}
#endif
