#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using BelowTheSurface.Boats;

// Copy into the disposable QA project's Assets folder. Invoke BakeMotion.Run before Play Mode.
// Sample local tracks at normalized lock travel so reverse, interrupted and late-join poses coincide.
public static class BakeMotion
{
    public static void Run()
    {
        foreach(string name in new[]{"InnerRunner","OuterRunner","Cradle"})
        {
            const int frames=60;
            var clip=new AnimationClip { name=name, frameRate=frames, legacy=true, wrapMode=WrapMode.ClampForever };
            var runner=new GameObject("Runner").transform;
            var curves=new AnimationCurve[7];
            for(int k=0;k<curves.Length;k++) curves[k]=new AnimationCurve();
            for(int i=0;i<=frames;i++)
            {
                float t=i/(float)frames;
                if(name=="Cradle")
                {
                    float gather=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,.98f,t));
                    runner.localScale=new Vector3(1,Mathf.Lerp(.02f,1,gather),1);
                    runner.localPosition=Vector3.up*(.63f*(1-gather));
                }
                else
                {
                    const float radius=.88f, length=1.36f;
                    float travel=(length*2+Mathf.PI*radius)*t;
                    float a=Mathf.Clamp((travel-length)/radius,0,Mathf.PI);
                    float y=Mathf.Min(0,travel-length)-Mathf.Max(0,travel-length-Mathf.PI*radius);
                    runner.localPosition=new Vector3(-radius*Mathf.Cos(a),.17f+radius*Mathf.Sin(a)+y,
                        name=="InnerRunner" ? CabinLock.Inner : CabinLock.Outer);
                    runner.localRotation=Quaternion.AngleAxis(-a*Mathf.Rad2Deg,Vector3.forward);
                }
                for(int k=0;k<3;k++) curves[k].AddKey(t,runner.localPosition[k]);
                if(name=="Cradle") for(int k=0;k<3;k++) curves[3+k].AddKey(t,runner.localScale[k]);
                else for(int k=0;k<4;k++) curves[3+k].AddKey(t,runner.localRotation[k]);
            }
            for(int k=0;k<(name=="Cradle"?6:7);k++)
            {
                var curve=curves[k];
                for(int i=1;i<frames;i++)curve.SmoothTangents(i,0);
                string component=k<3?"localPosition.":name=="Cradle"?"localScale.":"localRotation.";
                clip.SetCurve("",typeof(Transform),component+"xyzxyzw"[k],curve);
            }
            clip.EnsureQuaternionContinuity();
            string path="Assets/BelowTheSurface/Resources/DiveBell/"+name+".anim";
            var existing=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if(existing)EditorUtility.CopySerialized(clip,existing);
            else AssetDatabase.CreateAsset(clip,path);
            Object.DestroyImmediate(runner.gameObject);
        }
        AssetDatabase.SaveAssets();
    }
}
#endif
