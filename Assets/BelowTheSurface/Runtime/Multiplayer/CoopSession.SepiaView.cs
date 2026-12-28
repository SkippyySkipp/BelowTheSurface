using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class CoveView
        {
            Transform study,cephalopod,fin,sunScreen,cord;
            readonly Transform[] scraps=new Transform[4],tiles=new Transform[2],braids=new Transform[10];
            readonly ParticleSystem[] grit=new ParticleSystem[5];
            Material fineSand;
            int logVersion=-1;
            void SetupTiles(DivePlot site)
            {
                study=NewPart("Broadclub territory",root,Vector3.zero);
                var hunt=site.Hunter;
                for(int i=0;i<4;i++)
                    scraps[i]=FoundryPart("SepiaTrail",study,hunt.Sign(site,i)-anchor);
                var shelf=NewPart("Stone pair",study,SepiaHunt.Bed(site)-anchor);
                sunScreen=FoundryPart("BuntingShade",shelf,Vector3.zero);
                cord=FoundryPart("BuntingTether",shelf,Vector3.zero);
                for(int j=0;j<2;j++)
                {
                    var p=Vector3.right*(j==0?-1.174f:1.174f);
                    tiles[j]=FoundryPart("SepiaSlate",shelf,p);
                    var support=FoundryPart("NacreBank",shelf,p-Vector3.up*.213f);
                    support.localScale=new Vector3(.23f,1.22f,.571f);
                    TintStudy(support,32);
                }
                fineSand=new Material(Resources.Load<Shader>("Haven/ShellDust"));
                for(int j=0;j<5;j++)
                {
                    var s=grit[j]=NewPart("Sand puff",study,Vector3.zero).gameObject.AddComponent<ParticleSystem>();
                    s.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main=s.main;
                    main.playOnAwake=false;main.startLifetime=j==4?.97f:1.347f;
                    main.startSpeed=new ParticleSystem.MinMaxCurve(.014f,.209f);
                    main.startSize=new ParticleSystem.MinMaxCurve(.021f,.084f);
                    main.maxParticles=54;
                    var shape=s.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.123f;
                    var velocity=s.velocityOverLifetime;velocity.enabled=true;velocity.y=j==4?1.302f:.292f;
                    var emit=s.emission;emit.rateOverTime=j==4?43:18;
                    s.GetComponent<ParticleSystemRenderer>().sharedMaterial=fineSand;
                }
                cephalopod=NewPart("Broadclub",study,Vector3.zero);
                fin=NewPart("Mantle",cephalopod,Vector3.zero);
                FoundryPart("SepiaMantle",fin,Vector3.zero);
                for(int j=0;j<10;j++)
                {
                    int side=(j%2==0?-1:1);
                    int row=j/2;
                    var arm=braids[j]=NewPart(j<8?"Arm":"Tentacle",cephalopod,new Vector3(side*(.044f+.042f*(row%4)),(row%4-1.5f)*.036f,.342f));
                    arm.localScale=new Vector3(side,1,1);
                    FoundryPart(j<8?"SepiaArm":"SepiaFeeler",arm,Vector3.zero);
                }
            }
            internal void ShowSepia(DivePlot site,float range,long ms)
            {
                if(server)return;
                if(site.kind!=2 || site.sepia is not {open:true} hunt || range>46*46)
                {
                    if(study && study.gameObject.activeSelf)study.gameObject.SetActive(false);
                    return;
                }
                if(!study)SetupTiles(site);
                if(!study.gameObject.activeSelf){study.gameObject.SetActive(true);logVersion=-1;}
                bool testing=hunt.Running(ms);
                Vector3 bed=SepiaHunt.Bed(site);
                if(logVersion!=site.revision)
                {
                    logVersion=site.revision;
                    void Mimic(Transform unit,int mode)
                    {
                        foreach(var r in unit.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            r.GetPropertyBlock(nacre);
                            nacre.SetVector("_Petrel",new Vector4(bed.x,hunt.Design,bed.z,mode));
                            SaltglassFinish.Apply(r,nacre);
                        }
                    }
                    Mimic(cephalopod,34);
                    for(int j=0;j<2;j++)Mimic(tiles[j],35);
                    for(int j=0;j<4;j++)
                    {
                        bool fresh=hunt.Trail(j/2)==j%2;
                        scraps[j].localRotation=Quaternion.Euler(0,180+(fresh?0:97),fresh?0:156);
                        scraps[j].position=hunt.Sign(site,j)+Vector3.up*(fresh?-.061f:.024f);
                        TintStudy(scraps[j],fresh?31:32);
                    }
                }
                for(int j=0;j<5;j++)
                {
                    bool spray=j==4?testing && hunt.factor>=2:!hunt.Found && hunt.Trail(j/2)==j%2;
                    if(!spray){if(grit[j].isPlaying)grit[j].Stop();continue;}
                    grit[j].transform.position=j==4?bed+Vector3.right*(hunt.factor%2==0?-1.12f:1.12f):hunt.Sign(site,j);
                    if(!grit[j].isPlaying)grit[j].Play();
                }
                sunScreen.gameObject.SetActive(testing && hunt.factor<2);
                cord.gameObject.SetActive(sunScreen.gameObject.activeSelf);
                sunScreen.localPosition=new Vector3(hunt.factor==0?-1.17f:1.17f,.72f,0);
                cord.localPosition=sunScreen.localPosition-Vector3.up*.76f;
                cord.localScale=new Vector3(1,.76f,1);
                cephalopod.gameObject.SetActive(hunt.Found);
                if(!hunt.Found)return;
                float t=hunt.Phase(ms);
                var pos=hunt.Animal(site,ms);
                var direction=hunt.Animal(site,ms+60)-pos;
                cephalopod.position=pos;
                cephalopod.rotation=Quaternion.Euler(-4*Mathf.Sin(t*2.14f),180-48*Mathf.Clamp(direction.x*10,-1,1),6*Mathf.Sin(t*2.81f));
                fin.localScale=new Vector3(1+.028f*Mathf.Sin(t*4.213f),1,1+.055f*Mathf.Cos(t*4.213f));
                for(int j=0;j<10;j++)
                {
                    float wave=t*3.871f+2.04f*j;
                    int side=j%2==0?-1:1;
                    var joint=braids[j];
                    if(j>=8)joint.localScale=new Vector3(side,1,.23f+.67f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*1.578f)),4));
                    joint.localRotation=Quaternion.Euler(7*Mathf.Cos(wave)+17-(j/2%4)*11,side*(j>=8?11:7*(j/2)+6+8*Mathf.Sin(wave)),10*Mathf.Sin(wave*.7f));
                }
            }
        }
    }
}
