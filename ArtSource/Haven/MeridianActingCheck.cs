#if UNITY_EDITOR
using System;
using System.IO;
using BelowTheSurface.Multiplayer;
using UnityEngine;

// Copy under Assets in an isolated QA checkout, alongside DialogueCheck.
public static class MeridianActingCheck
{
    static void Verify(bool result,string message)
    {
        if(!result)throw new InvalidOperationException("Meridian acting: "+message);
    }

    public static void Run()
    {
        foreach(float v in new[]{0f,-1f,float.NaN,float.PositiveInfinity,float.NegativeInfinity})
            Verify(MeridianStage.Aperture(v)==0,"closed rest");
        float previous=0;
        for(int i=1;i<=100;i++)
        {
            float open=MeridianStage.Aperture(i*.01f);
            Verify(open>previous && open<=1,"increasing aperture");
            previous=open;
        }
        Verify(MeridianStage.Aperture(2)==1 && MeridianStage.Aperture(0)==0,"immediate closure");

        var reels=MeridianRecording.Read();
        var memory=reels.Find(r=>r.index==0);
        var reunion=reels.Find(r=>r.index==5);
        Verify(memory!=null && reunion!=null,"missing film");
        MeridianStage.Reaction Pose(MeridianRecording.Reel reel,float edit)
            =>MeridianStage.ActingAt(reel.index,reel.Source(edit));
        Verify(Pose(memory,20.8f).lean<-2 && Pose(memory,20.8f).cant<0,"listen before reassuring");
        Verify(Pose(reunion,26).lids==0 && Pose(reunion,26).lean<-1.5f,"unbroken recognition");
        Verify(Pose(reunion,32).down>.9f && Pose(reunion,32).chin<-5,"look at knot");
        Verify(Pose(reunion,38.8f).answer>.9f && Pose(reunion,36).answer==0,"first reply");
        Verify(Pose(reunion,47).lids==1 && Pose(reunion,54).lids==0,"embrace and apology");
        Verify(Pose(reunion,111.1f).answer>.9f && Pose(reunion,113).answer==0,"helm reply");
        Verify(Pose(reunion,26).lids==0 && Pose(reunion,26).lean<-1.5f,"reverse seek");
        foreach(var reel in reels)
        {
            if(!reel.Film)continue;
            for(int i=0;i<reel.length*30;i++)
            {
                var r=Pose(reel,i/30f);
                Verify(r.lids>=0 && r.lids<=1 && Mathf.Abs(r.across)<=1 && Mathf.Abs(r.down)<=1 &&
                    Mathf.Abs(r.chin)<=7 && Mathf.Abs(r.cant)<=5 && Mathf.Abs(r.lean)<=3 &&
                    r.answer>=0 && r.answer<=1,"shot limits");
                if(reel.index!=0 && reel.index!=5)Verify(r.Equals(default(MeridianStage.Reaction)),"offstage");
            }
        }
        Debug.Log("MERIDIAN ACTING PASS");
    }

    // Separate, GPU-only review. The silent booth renders a verified offset
    // and curve when available, otherwise just the listening performance.
    public static void Capture()
    {
        Run();
        var takes=MeridianCast.Read().entries;
        var reels=MeridianRecording.Read();
        foreach(int chapter in new[]{0,5})
        {
            var reel=reels.Find(r=>r.index==chapter);
            using var preview=new MeridianRecording(reel);
            foreach(float edit in chapter==0 ? new[]{8.8f,13.9f,15.95f,17.5f,19.3f,20.8f,21.2f,22.55f,24.5f,26.4f,28.9f,30.1f} : new[]{26f,31.5f,32.9f,33f,34.4f,38.8f,47f,54f,63f,111.1f})
            {
                float jaw=0;
                var cue=reel.beats.Find(c=>edit>=c.start && edit<c.end);
                var take=cue==null?null:Array.Find(takes,t=>t.id==cue.id);
                if(take!=null && take.actor=="Dad" && take.Approved(cue.text))
                {
                    var clip=Resources.Load<AudioClip>("LastSignal/Performances/"+take.stem);
                    if(clip && Mathf.Abs(clip.length-take.duration)<=.025f)
                        jaw=take.Pose(edit-cue.start-take.offset);
                }
                var frame=preview.Frame(edit,jaw);
                var old=RenderTexture.active;
                var image=new Texture2D(frame.width,frame.height,TextureFormat.RGB24,false);
                try
                {
                    RenderTexture.active=frame;
                    image.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
                    image.Apply();
                    File.WriteAllBytes($"MeridianActing-{chapter}-{Mathf.RoundToInt(edit*10):0000}.png",image.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active=old;
                    UnityEngine.Object.DestroyImmediate(image);
                }
            }
        }
        Debug.Log("MERIDIAN ACTING CAPTURE PASS");
    }
}
#endif
