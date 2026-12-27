using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class CoveView
        {
            Transform guests,adult,calf,brush,schooling;
            Mesh humpback;
            Material damSkin,calfSkin;
            readonly Transform[] acorns=new Transform[2],cleaners=new Transform[4],riders=new Transform[3],bait=new Transform[16];
            readonly ColossusVisual[] turtles=new ColossusVisual[2];
            readonly Transform[] mats=new Transform[2],sprouts=new Transform[2],animals=new Transform[2];
            int viewing;
            void ReleaseGiants()
            {
                RemoveWatchPart(guests);
                for(int k=0;k<2;k++){turtles[k]?.Dispose();turtles[k]=null;}
                if(humpback)Destroy(humpback);
                if(damSkin)Destroy(damSkin);
                if(calfSkin)Destroy(calfSkin);
                viewing=0;
            }
            Transform Whale(string title,Material skin)
            {
                var model=NewPart(title,guests,Vector3.zero);
                model.gameObject.AddComponent<MeshFilter>().sharedMesh=humpback;
                model.gameObject.AddComponent<MeshRenderer>().sharedMaterial=skin;
                return model;
            }
            void BuildPod(FlukeBook w)
            {
                humpback=Cetaceans.Read("Humpback",14);
                humpback.UploadMeshData(true);
                damSkin=new Material(Resources.Load<Shader>("Cetaceans/Skin"));
                foreach(var map in new[]{"Skin","Normal","Finish"})
                    damSkin.SetTexture("_"+map,Resources.Load<Texture2D>("Cetaceans/Humpback"+map));
                calfSkin=new Material(damSkin);
                damSkin.SetFloat("_Flukes",1+w.mark);
                adult=Whale("Mother",damSkin);
                calf=Whale("Calf",calfSkin);
                for(int k=0;k<2;k++)
                {
                    var patch=FoundryPart("PipitAcorn",adult,FlukeBook.Patch(k));
                    patch.localRotation=Quaternion.Euler(0,0,k==0?69:76);
                    patch.localScale=Vector3.one*1.49f;
                    TintStudy(patch,31);
                    acorns[k]=patch;
                }
                brush=FoundryPart("PipitBrush",adult,Vector3.zero);
                for(int i=0;i<4;i++)cleaners[i]=Specimen(50+i,.239f,adult);
                for(int i=0;i<3;i++)riders[i]=Specimen(131+i,.424f,adult);
                schooling=NewPart("Feeding ground",guests,Vector3.zero);
                for(int j=0;j<bait.Length;j++)bait[j]=Specimen(50,.346f,schooling);
            }
            void ShowPod(FlukeBook w,float t,long ms)
            {
                adult.localPosition=w.Whale;
                adult.localRotation=w.Bank(ms);
                calf.localPosition=w.Calf(ms);
                calf.localRotation=Quaternion.Euler(-2.1f+Mathf.Sin(t*.52f)*4.4f,14.17f*Mathf.Sin(t*.29f),5.18f*Mathf.Cos(t*.43f));
                calf.localScale=Vector3.one*(.376f+.061f*Mathf.Min(4,w.visits));
                damSkin.SetVector("_Pose",new Vector4(14,t*1.234f,.09f,.235f));
                damSkin.SetVector("_Bend",new Vector4(.025f*Mathf.Sin(t*.46f),.011f,.63f,1));
                calfSkin.SetVector("_Pose",new Vector4(14,t*1.85f,.111f,.728f));
                calfSkin.SetVector("_Bend",new Vector4(.091f*Mathf.Cos(t*.7f),.019f,.063f,1));
                float age=(ms-w.brushed)*.001f;
                brush.gameObject.SetActive(w.waiting && age>=0 && age<1.371f);
                for(int k=0;k<2;k++)
                {
                    bool current=w.waiting && w.last==k;
                    acorns[k].gameObject.SetActive((w.spots&(1<<k))==0 || current && age<1.09f);
                    if(!current)continue;
                    brush.localRotation=acorns[k].localRotation;
                    brush.localPosition=acorns[k].localPosition+brush.localRotation*new Vector3(.113f*Mathf.Cos(age*14),.091f,.12f*Mathf.Sin(3.14159f*age));
                }
                for(int j=0;j<cleaners.Length;j++)
                {
                    float a=t*(1.6f-.11f*j)+j*1.6f;
                    var dir=new Vector3(.478f*Mathf.Cos(a),.136f*Mathf.Sin(2*a),-.67f*Mathf.Sin(a));
                    cleaners[j].localPosition=new Vector3(-.41f+.478f*Mathf.Sin(a),1.56f+.13f*Mathf.Sin(a)*Mathf.Sin(a),2.13f+.67f*Mathf.Cos(a));
                    cleaners[j].localRotation=Quaternion.LookRotation(dir);
                }
                for(int j=0;j<3;j++)
                {
                    riders[j].localPosition=new Vector3((j-1)*.43f,-1.65f+.113f*Mathf.Abs(j-1),2.6f+.31f*Mathf.Sin(j*4+t*.51f));
                    riders[j].localRotation=Quaternion.Euler(0,7*Mathf.Sin(1.8f*t+j),180);
                }
                schooling.gameObject.SetActive(w.feeding);
                if(!w.feeding)return;
                for(int j=0;j<bait.Length;j++)
                {
                    float phase=2.4f*j+t*.687f;
                    bait[j].localPosition=new Vector3(4.73f+Mathf.Cos(phase)*(2.04f+.48f*Mathf.Cos(j*3)),8.411f+Mathf.Sin(j*5+t),7.71f+1.22f*Mathf.Sin(phase));
                    bait[j].localRotation=Quaternion.LookRotation(new Vector3(-2*Mathf.Sin(phase),.32f*Mathf.Cos(t+j),1.22f*Mathf.Cos(phase)));
                }
            }
            void BuildTurtles(FlukeBook w)
            {
                for(int i=0;i<2;i++)
                {
                    var model=new ColossusVisual(ColossusCatalog.Load().Find("Reef"));
                    turtles[i]=model;
                    model.root.SetParent(guests,false);
                    model.root.localScale=Vector3.one*.68f;
                    model.root.GetComponent<CapsuleCollider>().enabled=false;
                    var pad=FoundryPart("PipitCoir",model.root,new Vector3(1.188f,1.132f,3.027f));
                    pad.localRotation=Quaternion.FromToRotation(Vector3.up,new Vector3(.26f,.89f,.443f))*pad.localRotation;
                    mats[i]=pad;
                    var tuft=FoundryPart(w.Warm(i)?"PipitCrown":"PipitSponge",pad,Vector3.up*.134f);
                    TintStudy(tuft,w.Warm(i)?33:31);
                    sprouts[i]=tuft;
                    var epiphyte=FoundryPart(w.Warm(i)?"SaffronShrimp":"NacreFan",pad,new Vector3(.321f,.139f,-.23f));
                    epiphyte.localScale=Vector3.one*(w.Warm(i)?.41f:.344f);
                    TintStudy(epiphyte,w.Warm(i)?27:33);
                    animals[i]=epiphyte;
                }
            }
            internal void ShowGiants(DivePlot site,float range,float time,long ms,Vector3 eye)
            {
                int active=site.kind==2 && range<70*70?site.giants?.watch??0:0;
                if(active!=viewing)
                {
                    if(viewing!=0)ReleaseGiants();
                    if(active==0)return;
                    guests=NewPart("Returning giants",root,Vector3.zero);
                    viewing=active;
                    if(active==1)BuildPod(site.giants);else BuildTurtles(site.giants);
                }
                if(active==1)ShowPod(site.giants,time,ms);
                if(active!=2)return;
                var w=site.giants;
                for(int i=0;i<2;i++)
                {
                    var heading=w.Heading(i,ms);
                    turtles[i].Visit(anchor+w.Turtle(i,ms),heading,time+i*3.24f,eye);
                    mats[i].gameObject.SetActive((w.mats&(1<<i))!=0);
                    sprouts[i].gameObject.SetActive(w.Age(i)>0);
                    animals[i].gameObject.SetActive(w.Age(i)>1);
                }
            }
        }
    }
}
