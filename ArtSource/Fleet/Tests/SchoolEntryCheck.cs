#if UNITY_EDITOR
using System;
using System.Reflection;
using BelowTheSurface.Ocean;
using UnityEngine;

// Copy to Assets in a disposable QA project, run -executeMethod SchoolEntryCheck.Run.
public static class SchoolEntryCheck
{
    public static void Run()
    {
        var method=typeof(FishSchool).GetMethod("ObserverCanSee",BindingFlags.Static|BindingFlags.NonPublic);
        if(method==null)throw new InvalidOperationException("Fish-school visibility check is missing.");
        bool Seen(Vector3 forward,Vector3 point,float length=.6f)=>
            (bool)method.Invoke(null,new object[]{Vector3.zero,forward,point,length});
        void Check(bool expected,bool actual,string label)
        {
            if(expected!=actual)throw new InvalidOperationException("School entry: "+label);
        }

        Check(true,Seen(Vector3.forward,Vector3.forward*12),"ordinary fish ahead");
        Check(true,Seen(Vector3.forward,Vector3.right*8),"peripheral fish");
        Check(false,Seen(Vector3.forward,Vector3.back*8),"safe entry behind diver");
        Check(true,Seen(Vector3.forward,Vector3.back),"near diver even behind");
        Check(true,Seen(Vector3.back,Vector3.back*8),"second diver sees first diver's rear");
        Check(true,Seen(Vector3.forward,new Vector3(6,0,-2),5),"large silhouette extends into view");
        Check(false,Seen(Vector3.forward,Vector3.forward*40),"entry beyond visibility buffer");
        Debug.Log("SCHOOL ENTRY VISIBILITY PASS");
    }
}
#endif