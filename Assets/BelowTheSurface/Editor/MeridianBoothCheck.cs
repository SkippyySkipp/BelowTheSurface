using System;
using System.Linq;
using BelowTheSurface.Multiplayer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace BelowTheSurface.Editor
{
    public static class MeridianBoothCheck
    {
        static int count;
        static void Check(bool pass,string label)
        {
            count++;
            if(!pass)throw new InvalidOperationException("Recording booth • "+label);
        }

        // A single non-speech impulse in editor memory. No audio is played,
        // written, assigned to a production line or treated as a clearance.
        static void Clock()
        {
            var tick=AudioClip.Create("Meridian editor timing check",48000,1,48000,false);
            try
            {
                var data=new float[48000];data[24000]=.125f;
                Check(tick.SetData(data,0),"timing fixture");
                var line=new MeridianBooth.Line{clip=tick,
                    cue=new MeridianRecording.Beat("clock","Son","",3,5),
                    take=new MeridianTake{offset=.125f,duration=1,actor="Son"}};
                Check(line.Sample(3.12f)==-1 && line.Sample(3.125f)==0 && line.Sample(3.625f)==24000 &&
                    line.Sample(4.125f)==-1 && line.Sample(5)==-1,"lead, seek, offset and expiry");
                line.Measure();
                Check(line.peaks.Length==256 && line.peaks[128]==.125f && line.peak==.125f,"peak meter aligns to cursor");
                line.issue="Blocked";
                Check(line.Sample(3.625f)<0 && line.Mouth(3.625f)==0,"blocked audio stays silent");
            }
            finally{Object.DestroyImmediate(tick);}
        }

        static void Picture(MeridianRecording.Reel reel)
        {
            var active=RenderTexture.active;
            var target=RenderTexture.GetTemporary(64,36,0,RenderTextureFormat.ARGB32);
            var thumb=new Texture2D(64,36,TextureFormat.RGB24,false);
            try
            {
                using var preview=new MeridianRecording(reel);
                var beat=reel.beats.First(b=>!string.IsNullOrEmpty(b.id));
                var image=preview.Frame((beat.start+beat.end)*.5f,0);
                Check(image && image.IsCreated() && RenderTexture.active==active,reel.chapter+" render target");
                Graphics.Blit(image,target);
                RenderTexture.active=target;
                thumb.ReadPixels(new Rect(0,0,64,36),0,0);
                Check(thumb.GetPixels32().Distinct().Take(12).Count()==12,reel.chapter+" picture detail");
            }
            finally
            {
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(thumb);
            }
        }

        [MenuItem("Below The Surface/Check Meridian recording booth")]
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Use Edit mode.");
            count=0;
            int previewCount=EditorSceneManager.previewSceneCount;
            var active=SceneManager.GetActiveScene();
            bool dirty=active.isDirty;
            int roots=active.rootCount;
            int frames=0,playable=0;
            var booth=ScriptableObject.CreateInstance<MeridianBooth>();
            try
            {
                var rows=booth.rows;
                Check(rows.Count==79 && rows.Count(l=>l.Kind=="Log")==16 && rows.Count(l=>l.Kind=="Radio")==5 &&
                    rows.Count(l=>l.Actor=="Son")==10,"all authored film, radio and log cues");
                Check(rows.Select(l=>l.cue.id).Distinct().Count()==rows.Count,"unique voices");
                foreach(var row in rows)
                {
                    Check(row.issue==null || row.issue=="Awaiting performance",row.cue.id+" "+row.issue);
                    Check(row.Heard(0) && row.Heard(1)!=row.Heard(2) && !row.Heard(3),"actor isolation");
                    booth.Pick(row);booth.Range(false,false);
                    booth.Seek((row.cue.start+row.cue.end)*.5f);
                    Check(booth.Current()==row.cue,row.cue.id+" edit cursor");
                    if(row.issue!=null)Check(row.Sample(booth.Cursor)<0 && row.Mouth(booth.Cursor)==0,"unvoiced frame");
                    else playable++;
                }
                var son=rows.First(x=>x.Actor=="Son");
                booth.Pick(son);booth.Range(true,false);
                var before=son.reel.beats[son.reel.beats.IndexOf(son.cue)-1];
                booth.Seek((before.start+before.end)*.5f);
                Check(booth.Current()==before,"exchange includes the other performer");
                var copy=new MeridianBooth.Line{reel=son.reel,cue=son.cue,
                    take=JsonUtility.FromJson<MeridianTake>(JsonUtility.ToJson(son.take))};
                copy.take.text+="!";
                Check(copy.Validate()=="Script revision changed","new text rejected");
                copy.take.text=son.cue.text;copy.take.actor="Dad";
                Check(copy.Validate()=="Wrong chapter or actor","changed speaker rejected");
                copy.take.actor="Son";copy.take.offset=100;
                Check(copy.Validate()=="Timing outside edit","overrun rejected");
                var films=rows.Select(l=>l.reel).Where(r=>r.Film).Distinct().ToArray();
                var cut=films.Single(x=>x.chapter=="finale");
                Check(films.Length==7 && cut.Source(30)==51 && cut.Source(39)==60,"reunion edit");
                Clock();
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                    foreach(var film in films){Picture(film);frames++;}
            }
            finally{Object.DestroyImmediate(booth);}
            Check(EditorSceneManager.previewSceneCount==previewCount && SceneManager.GetActiveScene()==active &&
                active.rootCount==roots && active.isDirty==dirty,"temporary scene cleanup");
            Debug.Log($"MERIDIAN BOOTH PASS • {count} checks • {frames}/7 pictures • {playable}/79 clips available. Listening approval is separate.");
        }
    }
}
