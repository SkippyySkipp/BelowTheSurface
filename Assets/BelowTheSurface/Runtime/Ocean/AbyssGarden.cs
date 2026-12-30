using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static BelowTheSurface.Ocean.MarineSculpt;

namespace BelowTheSurface.Ocean
{
    internal sealed class AbyssGarden : System.IDisposable
    {
        const int Count=50000,Stride=24;
        internal readonly byte[] records=Resources.Load<TextAsset>("AbyssGarden").bytes;
        MarineSculpt tool,preview;
        System.Threading.Tasks.Task<MarineSculpt> sculpting;
        Site underway;
        int workSeed;
        readonly Material skin=new(Resources.Load<Shader>("MarineEnamel"));
        readonly MaterialPropertyBlock props=new();
        readonly Dictionary<Vector3Int,Specimen> pool=new(80);
        readonly List<Vector3Int> retire=new(80);
        readonly List<Site> pending=new(80);
        Vector3 last=new(0,9999,0);
        int seed;
        struct Site
        {
            public Vector3Int cell;
            public int id;
            public Vector3 p;
            public float yaw,scale;
        }
        struct Specimen
        {
            public Mesh form;
            public Site site;
            public float born;
        }

        internal Mesh Grow(int id,bool drifting=false)
        {
            var shape=Sculpt(records,preview??=new MarineSculpt(),id,drifting);
            return shape.Finish("Abyss specimen "+id,1.1f);
        }

        // No Unity objects cross the worker boundary. This is the exact same
        // signed vertex data as the synchronous asset verification path.
        static MarineSculpt Sculpt(byte[] records,MarineSculpt reusable,int id,bool drifting)
        {
            var m=reusable??new MarineSculpt();
            int k=id*Stride;
            int family=records[k], morph=family%5, count=records[k+1], layers=records[k+2], ribs=records[k+3];
            float h=(records[k+4]+256*records[k+5])*.001f,r=(records[k+6]+256*records[k+7])*.001f;
            float U(int index)=>records[k+8+index]/255f;
            float twist=U(0)*4-2, flare=U(1), lean=U(2)-.5f, sweep=U(3), lobes=U(4);
            float phase=U(5)*PI*2,flare2=U(6), curl=U(7);
            Color pigment=new Color32(records[k+16],records[k+17],records[k+18],0);
            Color tip=new Color32(records[k+19],records[k+20],records[k+21],records[k+22]);
            Color bright=Color.Lerp(tip,Paint(0xffefc2,.87f),.39f);
            float ridges=.024f+.13f*records[k+23]/90f;
            Vector3 up=Vector3.up;
            Vector3 Core(float t)=>up*(h*t)+Dir(phase+t*twist)*(r*lean*t);
            float Noise(int i)=>.5f+.5f*Sin(i*12.76f+phase+i*twist*.41f);
            // Encrusted holdfast or, for drifting hydroids, a scalloped float
            // with a ring of trailing filaments. Local up points down at sea.
            if(drifting)m.kind=4;
            for(int j=0;j<=14;j++)
            {
                float t=j/14f;
                float w=r*(drifting?.69f:.49f+.13f*lobes)*Sin(PI*Pow(t,drifting?.72f:1));
                float top=drifting?Min(1.46f,h*.48f):Min(.89f,h*.23f);
                m.Ring(j==0,36,t,up*((t-.53f)*top),up,Dir(phase),Max(.001f,w),Max(.001f,w*.82f),
                    Color.Lerp(pigment,tip,drifting?.67f*Pow(Sin(t*PI),2):t*.17f),ribs,.16f,.46f*t);
            }
            for(int j=0;j<(drifting?13:7);j++)
            {
                var dir=Dir(phase+2.4f*j);
                var side=Vector3.Cross(dir,up);
                var origin=dir*(r*.32f);
                float reach=r*(.55f+.54f*Noise(j));
                var node=dir*reach+side*(r*lean)+up*(drifting?h*(.6f+.74f*Noise(j)):-.28f);
                var mid=dir*(reach*.91f)+side*(.36f*r)+up*(drifting?h*.45f:.31f);
                m.Sweep(origin,mid,node,r*(drifting?.031f:.128f),.003f,pigment,drifting?bright:pigment,
                    14,9,.73f,.27f,side,4);
                if(drifting && j%2==0)m.Oval(node,Vector3.one*r*.035f,bright,7,10);
            }
            if(family<5)
            {
                // Tubular colonies. Double the lip back into a recessed lumen.
                for(int i=0;i<count;i++)
                {
                    float az=i*2.4f+phase;
                    Vector3 axis=Dir(az);
                    float off=i==0?0:r*(.38f+.53f*Noise(i));
                    float height=h*(i==0?1:.28f+.61f*Noise(i+3));
                    float width=r*(.09f+.113f*Noise(i+2))*(i==0?1.83f:1);
                    Vector3 At(float t)=>axis*(off*(.53f+.47f*t)+lean*r*t*t*.55f)
                        +up*(height*t)+Dir(az+t*twist)*(.22f*width*Sin(PI*t));
                    for(int j=0;j<=25;j++)
                    {
                        float t=j<=20?j*.05f:1-(j-20)*.088f;
                        float w=morph switch
                        {
                            0=>.45f+t*t*1.06f,1=>.76f+.08f*Sin(42*t),
                            2=>1.25f-.71f*t+.13f*Sin(t*20+phase),
                            3=>.44f+1.17f*Pow(t,4),_=>1.21f-t*.75f+.19f*Cos(17*t)
                        };
                        w*=1+.15f*flare*Sin(PI*t)+.21f*SmoothStep(0,1,(t-.84f)*8);
                        if(j>20)w*=j==25?.001f:.78f;
                        Color paint=j>20?Color.Lerp(bright,pigment*.22f,(j-20)*.26f):
                            Color.Lerp(pigment,tip,Pow(t,2.8f));
                        m.Ring(j==0,24,t,At(t),up,axis,width*w,width*w*(.74f+.27f*flare2),
                            paint,ribs,ridges,twist*t*3);
                    }
                    for(int j=0;j<layers;j++)
                    {
                        var d=Dir(az+j*2*PI/layers);
                        var p=At(.86f)+d*width*.8f;
                        m.Sweep(p,p+d*width*.82f+up*width*.54f,At(1)+d*width*(1+curl)+up*width*(.15f+lobes),
                            width*.17f,.002f,pigment,tip,8,8,.54f);
                    }
                }
            }
            else if(family<10)
            {
                // Climbing helices, tidal arches and living bone cages.
                float turns=(morph==3?.46f:1.12f+.28f*morph)+.39f*flare;
                Vector3 At(float t)
                {
                    float a=t*PI*2*turns+phase;
                    float w=r*(.89f-.64f*t+.15f*Sin(2*PI*t));
                    return morph==0 || morph==4 ?
                        new Vector3(w*Cos(a),h*.51f+w*Sin(a),r*lean*(2*t-1)) :
                        Core(t)+Dir(a)*w;
                }
                var start=At(0);
                m.Sweep(Vector3.down*.32f,up*h*.22f,start,r*.41f,r*.21f,pigment,tip,16,24,.92f,.22f,Vector3.right,ribs);
                int spans=96+count*4;
                for(int j=0;j<=spans;j++)
                {
                    float t=(float)j/spans;
                    float w=r*(.13f+.133f*lobes)*(1-Pow(t,3))*(1+.11f*Cos((layers+9)*2*PI*t));
                    var p=At(t);
                    m.Ring(j==0,28,t,p,At(t+.002f)-At(t-.002f),Vector3.forward,
                        Max(.001f,w),Max(.001f,w*(.9f+.2f*sweep)),Color.Lerp(pigment,tip,.28f+.57f*t),ribs,ridges,twist*t*6);
                }
                for(int j=0;j<count*3;j++)
                {
                    float t=(j+.17f)/(count*3);
                    var d=Dir(t*turns*PI*2+phase);
                    if(morph==0 || morph==4)d=new Vector3(d.x,d.z,0);
                    float l=r*(.38f+flare2*.51f)*(.7f+.36f*Noise(j));
                    var p=At(t);
                    m.Sweep(p,p+d*l+up*l*.17f,p+d*l*(1-curl*.43f)+up*(l*.55f)+Vector3.forward*Sin(j*PI*.5f)*l*.4f,
                        .093f*r,.003f,pigment,bright,13,10,.59f);
                }
            }
            else if(family<15)
            {
                m.kind=4;
                for(int i=0;i<count;i++)
                {
                    float a=i*2.4f+phase;
                    var dir=Dir(a);var cross=Dir(a+PI*.5f);
                    if(morph==3)dir=Vector3.right*Cos(a)+Vector3.forward*.14f;
                    var top=Core(.54f+.45f*Noise(i))+dir*r*(.76f+flare*.47f);
                    var mid=Core(.52f)+cross*r*.3f+up*h*(morph==1?.46f:.04f);
                    Vector3 B(float t)=>Vector3.Lerp(Vector3.Lerp(Vector3.down*.22f,mid,t),Vector3.Lerp(mid,top,t),t);
                    m.Sweep(Vector3.down*.22f,mid,top,r*.068f,.009f,pigment,tip,18,12);
                    for(int j=0;j<layers*2;j++)
                    {
                        float t=.16f+.84f*j/(layers*2);
                        var p=B(t);
                        float size=r*(.24f+.29f*flare2)*Sin(PI*t);
                        var side=cross*(j%2==0?1:-1);
                        var end=p+side*size+up*size*(morph==1?-1.46f:.49f+curl)+dir*size*.23f;
                        float flat=morph==2?.37f:.17f;
                        m.Sweep(p,p+side*size*.88f+up*size*sweep,end,
                            r*(.026f+.041f*lobes),.002f,pigment,tip,9,8,flat,1.1f,up);
                        if(morph==0 || (j%3)==0)
                            m.Oval(end,Vector3.one*(.029f+.042f*Noise(j)),bright,6,9);
                    }
                }
            }
            else
            {
                m.kind=4;
                m.Sweep(Vector3.down*.13f,Core(.55f),Core(1),.18f*r,.07f*r,pigment,tip,20,20,1,.09f,Vector3.right,ribs);
                for(int j=0;j<layers;j++)
                {
                    float f=(j+1f)/layers;
                    float az=phase+2.4f*j;
                    var d=Dir(az);
                    if(family<20)
                    {
                        float w=r*(1.13f-.6f*f)*(.79f+.31f*flare);
                        var p=Core(f)+d*w*.54f;
                        for(int i=0;i<=23;i++)
                        {
                            float t=i<=14?i/14f:(23-i)/9f;
                            float y=morph switch{0=>.22f*t*t,1=>-.32f*t,2=>.4f*Cos(t*1.65f),
                                3=>.75f*t*t*t,_=>.23f*Sin(4*t+curl)};
                            float lip=i==14?.12f:i<14?0:-.09f;
                            Color tone=Color.Lerp(pigment,tip,Clamp01(.18f+.58f*t+.22f*Sin(31*t+phase)));
                            m.Ring(i==0,48,t,p+up*w*(y+lip),up+d*(lean+.1f),d,
                                w*Max(.001f,t),w*Max(.001f,t)*(.6f+flare2*.39f),i==14?bright:tone,
                                ribs,ridges+.08f*lobes,sweep*t*4);
                        }
                    }
                    else
                    {
                        var baseP=Core(.64f+.34f*f);
                        for(int i=0;i<count;i++)
                        {
                            var dir=Dir(az+2*PI*i/count);
                            float size=r*(1.19f-.69f*f+.16f*Noise(i+j));
                            float lift=morph==4?1.42f:morph==1?-.37f:.19f+curl*.46f;
                            var end=baseP+dir*size*(morph==4?.43f:1)+up*size*(lift+.5f*f);
                            var mid=baseP+dir*size*(.57f+lobes*.55f)+up*size*sweep;
                            m.Sweep(baseP,mid,end,r*(morph==4?.046f:.105f),.003f,pigment,tip,15,12,
                                .13f+.18f*flare2,1.4f,Vector3.Cross(dir,up),3);
                            m.Sweep(baseP,mid+up*.052f,end,.016f,.004f,pigment,bright,12,6);
                        }
                    }
                }
                m.Oval(Core(1),Vector3.one*r*(.112f+lobes*.16f),bright,12,20);
            }
            return m;
        }

        internal static int Select(int seed,int shelf,int x,int z,int level)
        {
            uint cell=PelagicClimate.Hash(seed^x*137^level*347,z);
            int region=FloorToInt(x/6f)+FloorToInt(z/6f)*719+shelf*311;
            uint local=PelagicClimate.Hash(seed,region);
            int family=(int)((local+cell%4*7)%25);
            if(level!=0)family=20+family%5;
            return family*2000+(int)(PelagicClimate.Hash(seed^region,(int)cell)%2000);
        }

        void Survey(OceanRenderer sea,Vector3 eye)
        {
            seed=sea.FloorSeed;last=eye;
            retire.Clear();pending.Clear();
            foreach(var pair in pool)
                if((pair.Value.site.p-eye).sqrMagnitude>44*44)retire.Add(pair.Key);
            foreach(var key in retire){Object.Destroy(pool[key].form);pool.Remove(key);}
            int a=FloorToInt(eye.x/12),b=FloorToInt(eye.z/12);
            for(int x=a-3;x<=a+3;x++)
            for(int z=b-3;z<=b+3;z++)
            {
                uint n=PelagicClimate.Hash(seed+x*113,z);
                var p=new Vector3((x+.16f+.68f*(n&255)/255)*12,0,(z+.16f+.68f*((n>>8)&255)/255)*12);
                int shelf=Seafloor.ShelfIndex(seed,p.x,p.z);
                if(shelf<3 || (shelf<7 && n%3!=0))continue;
                float bed=Seafloor.Height(p);
                int layer=0;
                if(eye.y>bed+35)
                {
                    if(eye.y>sea.Settings.waterLevel-94 || n%4!=0)continue;
                    layer=RoundToInt((eye.y-10)/25);
                    p.y=layer*25+((n>>13)%20);
                    if(p.y<bed+8)continue;
                }
                else p.y=bed-.18f;
                var cell=new Vector3Int(x,layer,z);
                if((sculpting!=null && workSeed==seed && underway.cell==cell) || pool.ContainsKey(cell) || (p-eye).sqrMagnitude>37*37 ||
                    (sea.NearbyReef(p) is LegendGrounds site && (site.center-p).sqrMagnitude<50*50) ||
                    (sea.ReefAt(p,3,out var rock) && rock.crown.y>=p.y-4) ||
                    (layer==0 && Seafloor.Reserved(sea,p.x,p.z,0,4.4f)) || DeepWater.ClearStone(p,3)!=p)continue;
                int id=Select(seed,shelf,x,z,layer);
                pending.Add(new Site{cell=cell,id=id,p=p,yaw=n%360,scale=layer!=0?.56f:.62f+.006f*((n>>21)%90)});
            }
            pending.Sort(ByDistance);
        }
        int ByDistance(Site a,Site b)=>(b.p-last).sqrMagnitude.CompareTo((a.p-last).sqrMagnitude);
        internal void Draw(OceanRenderer ocean,Vector3 eye)
        {
            if(eye.y>ocean.Settings.waterLevel-32)return;
            if(seed!=ocean.FloorSeed){Clear();last=Vector3.up*9999;}
            if((last-eye).sqrMagnitude>=16)Survey(ocean,eye);
            if(sculpting!=null && sculpting.IsCompleted)
            {
                var done=sculpting;
                sculpting=null;
                var shape=done.GetAwaiter().GetResult();
                // A teleport or a new survey can invalidate work in flight.
                if(workSeed==seed && (eye-underway.p).sqrMagnitude<=44*44)
                {
                    var mesh=shape.Finish("Abyss specimen "+underway.id,1.1f);
                    mesh.UploadMeshData(true);
                    pool.Add(underway.cell,new Specimen{form=mesh,site=underway,born=Time.time});
                    tool=shape;
                }
            }
            if(sculpting==null && pending.Count>0 && pool.Count<64)
            {
                var s=pending[^1];pending.RemoveAt(pending.Count-1);
                var data=records;
                var reuse=tool;
                tool=null;
                underway=s;
                workSeed=seed;
                // A single producer bounds memory and prevents a backlog.
                sculpting=System.Threading.Tasks.Task.Run(()=>Sculpt(data,reuse,s.id,s.cell.y!=0));
            }
            foreach(var item in pool.Values)
            {
                var site=item.site;
                var pos=site.p;
                float gap=(eye-pos).magnitude;
                if(gap>39 || Boats.DivingBell.Intersects(pos,site.scale*5))continue;
                if(site.cell.y!=0)pos.y+=.57f*Sin(.35f*ocean.WaveTime+site.yaw);
                float visible=Min((Time.time-item.born)*1.44f,InverseLerp(39,29,gap));
                if(visible<=0)continue;
                props.SetFloat("_Reveal",visible);
                Graphics.DrawMesh(item.form,Matrix4x4.TRS(pos,Quaternion.Euler(0,site.yaw,site.cell.y!=0?180:0),
                    Vector3.one*site.scale),skin,0,null,0,props,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
            }
        }
        void Clear(){foreach(var i in pool.Values)Object.Destroy(i.form);pool.Clear();pending.Clear();}
        public void Dispose(){Clear();Object.Destroy(skin);}
    }
}
