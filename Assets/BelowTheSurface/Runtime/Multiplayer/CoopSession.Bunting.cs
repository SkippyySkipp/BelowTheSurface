using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class CoveView
        {
            Transform tie,rigging,migration,canopy,lee,refuge,marker,surge,shoalRoot,algae;
            readonly Transform[] silvers=new Transform[SilverRun.Count],family=new Transform[3],hunters=new Transform[3],grazers=new Transform[5];
            readonly GameObject[] glints=new GameObject[2];
            readonly MaterialPropertyBlock nacre=new();
            Transform Specimen(int index,float metres,Transform parent)
            {
                var model=PelagicBody.Create(index+1,parent).transform;
                model.localScale=Vector3.one*FishSchool.ModelScale(metres);
                return model;
            }
            void MakeFork()
            {
                migration=NewPart("The crossing",root,Vector3.zero);
                canopy=FoundryPart("BuntingShade",migration,Vector3.zero);
                lee=FoundryPart("BuntingShade",migration,Vector3.zero);
                tie=FoundryPart("BuntingTether",migration,Vector3.zero);
                rigging=FoundryPart("BuntingTether",migration,Vector3.zero);
                refuge=FoundryPart("BuntingCrib",migration,Vector3.zero);
                TintStudy(refuge,31);
                marker=FoundryPart("FulmarFlag",migration,Vector3.zero);
                shoalRoot=NewPart("Glass sprats",migration,Vector3.zero);
                var rock=FoundryPart("FulmarCrag",migration,Vector3.zero);
                rock.localScale=new Vector3(.649f,1.08f,.429f);
                rock.localPosition=new Vector3(0,4.348f,1.864f);
                rock.localRotation=Quaternion.Euler(0,33,0);
                for(int side=-1;side<=1;side+=2)
                {
                    var cave=FoundryPart("NacreTunnel",migration,new Vector3(4.36f*side,-.19f,6.55f));
                    var bed=cave.localPosition;
                    bed.y=Seafloor.Height(anchor+bed)-anchor.y;
                    cave.localPosition=bed;
                    cave.localScale=Vector3.one*1.62f;
                    TintStudy(cave,31);
                }
                surge=NewPart("Copepods",migration,Vector3.zero);
                algae=NewPart("Bloom",surge,Vector3.zero);
                for(int i=0;i<4;i++)
                {
                    var clump=FoundryPart("NacreFan",algae,new Vector3((i%2-.5f)*.351f,(i%3)*.136f,(i/2-.5f)*.39f));
                    clump.localScale=Vector3.one*.093f;
                    clump.Rotate(i*63,i*92,12);
                    TintStudy(clump,33);
                }
                for(int i=0;i<5;i++)grazers[i]=Specimen(51,.208f,surge);
                for(int i=0;i<SilverRun.Count;i++)
                {
                    silvers[i]=Specimen(i==0 || i==SilverRun.Count-1?51:50,.448f,shoalRoot);
                    var r=silvers[i].GetComponent<MeshRenderer>();
                    nacre.Clear();
                    nacre.SetVector("_Silver",new Vector4(1,i==0 || i==SilverRun.Count-1?1:0,0,0));
                    r.SetPropertyBlock(nacre);
                }
                for(int i=0;i<3;i++)hunters[i]=Specimen(376+i,1.86f,surge);
                for(int i=0;i<2;i++)
                {
                    var glow=NewPart("School light",surge,Vector3.zero).gameObject;
                    var light=glow.AddComponent<Light>();
                    light.color=i==0?new Color(.23f,1,.68f):new Color(.131f,.57f,1);
                    light.intensity=1.61f;light.range=3.72f;
                    glints[i]=glow;
                }
            }
            internal void School(DivePlot site,CoopSession session,float range,float t,long ms)
            {
                if(server)return;
                var r=site.run;
                if(site.kind!=2 || site.sepia?.open==true || r==null || range>71*71)
                {
                    if(migration && migration.gameObject.activeSelf)migration.gameObject.SetActive(false);
                    return;
                }
                if(!migration)MakeFork();
                migration.gameObject.SetActive(true);
                float height=session.local.Profile.SeaLevel-anchor.y;
                for(int i=0;i<r.offspring && i<3;i++)
                {
                    if(!family[i])
                    {
                        var kind=session.Resolve(r.founder);
                        if(!kind || !kind.HasModel)continue;
                        var clone=family[i]=kind.SpawnModel(migration).transform;
                        clone.localScale=Vector3.one*FishSchool.ModelScale(.416f+.079f*i);
                        foreach(var c in clone.GetComponentsInChildren<Collider>())c.enabled=false;
                        CatchAppearance.Apply(clone,r.markings);
                        foreach(var mesh in clone.GetComponentsInChildren<MeshRenderer>())
                        {
                            mesh.GetPropertyBlock(nacre);
                            nacre.SetVector("_Silver",new Vector4(2,r.skin,0,0));mesh.SetPropertyBlock(nacre);
                        }
                    }
                    family[i].localPosition=r.Kin(i,height,t);
                    family[i].localRotation=Quaternion.LookRotation(r.Kin(i,height,t+.12f)-family[i].localPosition);
                }
                void Place(Transform item,int lane,float z,float high)
                {
                    item.gameObject.SetActive(lane!=0);
                    if(lane!=0)item.localPosition=new Vector3(lane*4.13f,high,z);
                }
                Place(lee,r.shade,3.141f,r.Layer+.273f);
                Place(refuge,r.cover,1.407f,-.16f);
                Place(marker,r.quiet,4.763f,.131f);
                canopy.gameObject.SetActive(r.sail!=0);
                canopy.localPosition=r.ShadeAt(ms);
                canopy.localRotation=Quaternion.Euler(0,180,3*Mathf.Sin(t));
                void Attach(Transform cord,Transform mast)
                {
                    cord.gameObject.SetActive(mast.gameObject.activeSelf);
                    if(!mast.gameObject.activeSelf)return;
                    var bottom=mast.localPosition;
                    bottom.y=Seafloor.Height(anchor+bottom)-anchor.y-.22f;
                    cord.localPosition=bottom;
                    cord.localScale=new Vector3(1,mast.localPosition.y-bottom.y,1);
                }
                Attach(rigging,lee);Attach(tie,canopy);
                void Seat(Transform item)
                {
                    if(!item.gameObject.activeSelf)return;
                    var position=item.localPosition;
                    position.y=Seafloor.Height(anchor+position)-anchor.y;
                    item.localPosition=position;
                }
                Seat(marker);Seat(refuge);
                int phase=r.Stage(ms);
                surge.gameObject.SetActive(phase!=0);
                shoalRoot.gameObject.SetActive(phase!=0);
                if(phase==0)return;
                var bloom=r.Bloom(height,ms);
                surge.localPosition=bloom;
                float age=r.Age(ms);
                algae.gameObject.SetActive(phase<=2 && r.choice==0);
                algae.localRotation=Quaternion.Euler(t*8,t*39,t*12);
                glints[0].SetActive(phase<=3 && r.choice==0);glints[1].SetActive(phase==4);
                for(int j=0;j<5;j++)
                {
                    float a=age*1.61f+j*1.257f;
                    var grazer=grazers[j];
                    grazer.gameObject.SetActive(phase is 2 or 3 && r.choice==0);
                    grazer.localPosition=new Vector3(.63f*Mathf.Cos(a),.292f*Mathf.Sin(a*3.12f),.61f*Mathf.Sin(a));
                    grazer.localRotation=Quaternion.LookRotation(new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a)));
                }
                float lift=r.choice==0?Mathf.SmoothStep(0,1,Mathf.InverseLerp(35,48,age)):0;
                for(int i=0;i<silvers.Length;i++)
                {
                    var fish=silvers[i];
                    var pos=r.Track(i,ms);
                    var forward=r.Track(i,ms+110)-pos;
                    float a=t*1.374f+i*2.413f;
                    if(age>27)
                    {
                        var lateral=new Vector3(Mathf.Cos(.716f*t),.097f*Mathf.Sin(a),Mathf.Sin(.716f*t));
                        forward=Vector3.Lerp(forward,lateral,Mathf.Clamp01((age-27)*.5f));
                    }
                    if(r.passed>=9 && i<r.passed && lift>0)
                    {
                        var swirl=new Vector3((1.477f+i*.027f)*Mathf.Cos(a),.49f*Mathf.Sin(a*2.18f),1.23f*Mathf.Sin(a));
                        pos=Vector3.Lerp(pos,bloom+swirl,lift);
                        forward=Vector3.Lerp(forward,new Vector3(-Mathf.Sin(a),.39f*Mathf.Cos(a*2.18f),Mathf.Cos(a)),lift);
                    }
                    fish.localPosition=pos;
                    if(forward.sqrMagnitude>.000001f)fish.localRotation=Quaternion.LookRotation(forward);
                }
                for(int i=0;i<hunters.Length;i++)
                {
                    var predator=hunters[i];
                    predator.gameObject.SetActive(phase==4 || i==0 && phase==2);
                    float a=t*.971f+i*2.094f;
                    predator.localPosition=phase==4?new Vector3(2.524f*Mathf.Sin(a),.927f*Mathf.Sin(3*a),2.46f*Mathf.Cos(a)):
                        new Vector3(5.2f*Mathf.Sin(a*.64f),r.Layer-.881f,2.63f)-bloom;
                    predator.localRotation=Quaternion.LookRotation(phase==4?new Vector3(Mathf.Cos(a),Mathf.Cos(3*a),-Mathf.Sin(a)):
                        Vector3.right*Mathf.Sign(Mathf.Cos(a*.64f)));
                }
            }
        }
    }
}
