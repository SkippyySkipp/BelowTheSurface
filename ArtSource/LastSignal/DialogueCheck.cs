#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using System;
using System.Collections.Generic;

public static class DialogueCheck
{
    static int count;
    static void Verify(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        count++;
    }
    public static void Run()
    {
        var movie=JsonUtility.FromJson<CoopSession.SignalScript>(Resources.Load<TextAsset>("LastSignal/Script").text);
        var actors=new Dictionary<string,MeridianTake>();
        foreach(var t in MeridianCast.Read().entries)actors.Add(t.id,t);
        int son=0,dad=0,cards=0;
        foreach(var chapter in movie.scenes)
        {
            float end=0;
            foreach(var c in chapter.cues)
            {
                Verify(c.at>=end && c.until>c.at && c.until<=chapter.duration,"cue order");
                end=c.until;
                if(c.speaker=="Expedition" || c.speaker=="")
                {
                    Verify(string.IsNullOrEmpty(c.voice),"silent end card");
                    cards++;continue;
                }
                var t=actors[c.voice];
                Verify(t.text==c.text && t.role==c.speaker && t.chapter==chapter.id && t.start==c.at && t.end==c.until,c.voice);
                if(t.actor=="Son")son++;else dad++;
                if(!t.imported)Verify(!t.Approved(c.text),"unapproved");
                Verify(!t.Approved("stale"),"stale words");
            }
            if(chapter.id=="finale")Verify(chapter.SourceTime(30)==51 && chapter.SourceTime(39)==60,"reunion cut");
            if(!string.IsNullOrEmpty(chapter.transmission))Verify(actors["MER_radio_"+chapter.id].text==chapter.transmission,"radio");
        }
        foreach(var f in movie.fragments)Verify(actors[$"MER_log_T{f.tier:00}"].text==f.text,"log");
        Verify(son==10 && dad==48 && cards==7 && actors.Count==79,"cast counts");
        int generated=0,human=0;
        foreach(var t in actors.Values)
        {
            string path="LastSignal/Performances/"+t.stem;
            var clip=Resources.Load<AudioClip>(path);
            Verify(t.Approved(t.text)==t.imported,t.id+" eligibility");
            Verify(t.imported==(bool)clip,t.id+" resource match");
            if(!t.imported)
            {
                Verify(!t.cleared && t.Pose(.2f)==0,t.id+" silent");
                continue;
            }
            if(t.source=="generated")generated++;else human++;
            Verify(clip.channels==1 && clip.frequency==48000 && Mathf.Abs(clip.samples-t.duration*48000)<=1,t.id+" source frames");
            Verify(t.jaw.Length==(clip.samples+1199)/1200 && t.Pose(-.01f)==0 && t.Pose(t.duration)==0,t.id+" curve bounds");
            var invalid=JsonUtility.FromJson<MeridianTake>(JsonUtility.ToJson(t));
            invalid.cleared=!invalid.cleared;
            Verify(!invalid.Approved(t.text),t.id+" invalid origin");
            invalid.cleared=t.cleared;
            invalid.offset=t.end;
            Verify(!invalid.Approved(t.text),t.id+" late file");
        }
        Debug.Log($"MERIDIAN CAST {generated} generated, {human} human, {actors.Count-generated-human} text only");
        var tick=AudioClip.Create("Editor tick",48000,1,48000,false);
        float[] sample=new float[48000];
        for(int i=0;i<480;i++)sample[i]=.05f*Mathf.Sin(i*.1f)*(1-i/480f);
        tick.SetData(sample,0);
        var bus=new MeridianDialogue();
        var take=new MeridianTake{id="test",stem="test_en",actor="Dad",role="Father",text="test",duration=1,end=1,
            jaw=new[]{0f,.8f,0f},cleared=true,imported=true};
        bus.Fixture(take,tick);
        Verify(MeridianDialogue.Sample(.5f,tick.frequency,tick.samples)==24000 &&
            MeridianDialogue.Sample(1,tick.frequency,tick.samples)==-1,"mid-seek and expiry");
        Verify(take.Pose(.025f)>.75f && take.Pose(.05f)==0,"jaw and closure");
        Verify(MeridianDialogue.Sample(-.05f,48000,48000)==-1,"lead-in");
        var host=new GameObject("Fixture");
        bus.Tick(host.transform,"test","test",.025f,true);
        Verify(!bus.Speaking && bus.Jaw>.75f,"paused frame");
        bus.Tick(host.transform,"test","test",.5f,false);
        Verify(host.GetComponentInChildren<AudioSource>().clip==tick,"clip binding");
        bus.Tick(host.transform,"missing","",.1f,false);
        Verify(!bus.Speaking && bus.Jaw==0 && !host.GetComponentInChildren<AudioSource>().clip,"fallback");
        bus.Silence();
        Verify(DiveAudio.DialogueBed==1,"no stuck ducking");
        UnityEngine.Object.DestroyImmediate(host);
        UnityEngine.Object.DestroyImmediate(tick);
        Debug.Log("MERIDIAN PASS "+count);
        EditorApplication.Exit(0);
    }
}
#endif
