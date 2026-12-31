#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEngine;
using BelowTheSurface.Inventory;

// Copy into Assets of an isolated QA project. Run PlaytestPolishCheck.Run.
public static class PlaytestPolishCheck
{
    public static void Run()
    {
        var depth=typeof(FishingProfile).GetMethod("DisplayedDepthInRange",BindingFlags.NonPublic|BindingFlags.Static);
        var guide=typeof(FishingProfile).Assembly.GetType("BelowTheSurface.Player.FirstDive");
        var metres=guide?.GetMethod("HorizontalMetres",BindingFlags.NonPublic|BindingFlags.Static);
        if(depth==null || metres==null)throw new InvalidOperationException("Missing playtest helpers");
        bool InBand(float d)=>(bool)depth.Invoke(null,new object[]{d,50});
        void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);}
        Check(InBand(49.6f) && InBand(50f) && InBand(51f) && InBand(52.4f),"Displayed 50-52m counts");
        Check(!InBand(49.4f) && !InBand(52.6f) && !InBand(float.NaN),"Outside displayed band does not count");
        Check((int)metres.Invoke(null,new object[]{new Vector3(0,100,0),new Vector3(30,-42,40)})==50,"Helm distance is horizontal, independent of depth");
        Debug.Log("PLAYTEST POLISH PASS");
    }
}
#endif
