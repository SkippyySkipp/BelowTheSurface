using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace BelowTheSurface.Player
{
    // One buoy per shelf on the port anchor side, independent of guide unlocks.
    internal sealed class PassageBuoys
    {
        readonly Mesh buoy = Build();
        readonly Material enamel = new(Resources.Load<Shader>("PassageBeacon"));
        internal static float Clearance(Boats.BoatPrefab boat) =>
            (boat.HasWorkDeck ? boat.HalfBeam : boat.HasCrownfin ? 2.6f : 1.65f) + 3.4f;

        // Give a fast boat time to spot the beacon before the 16 m anchor call.
        const float Range=64f;
        readonly MaterialPropertyBlock lensBlock=new();
        bool sounding;
        float hornReady;

        // Flash twice, pause, then repeat on the network wave clock. Buoys
        // use chart coordinates rather than sliding along with the observer.
        internal int Warnings(Camera camera,Boats.BoatPrefab boat,OceanRenderer sea)
        {
            var centre=boat.transform.position;
            var eye=camera.transform.position;
            float y=sea.Settings.waterLevel;
            float radius=ReturnCurrent.Radius(centre);
            var bank=OffshoreBank.At(sea.FloorSeed,centre);
            bool local=bank.Exists && bank.ShoreDistance(centre)<94;
            bool outer=radius>=ReturnCurrent.Start-Range-24;
            bool danger=radius>=ReturnCurrent.Warning || local && bank.ShoreDistance(centre)<24;
            if(!sounding && danger && boat.Underway && boat.AnchorDown==0 && eye.y>y-1 &&
                Time.unscaledTime>=hornReady)
            {
                sounding=true;
                hornReady=Time.unscaledTime+14;
                DiveAudio.Play("BreakwaterHorn",.63f);
            }
            if(radius<ReturnCurrent.Warning-12 && (!local || bank.ShoreDistance(centre)>36))sounding=false;
            if((!local && !outer) || eye.y<y-6)return 0;
            float phase=Repeat(sea.WaveTime,2.7f);
            float pulse=SmoothStep(.14f,1,1-Min(Abs(phase-.26f),Abs(phase-.84f))/.24f);
            Color warning=new Color(1,.072f,.012f)*pulse;
            boat.SailingSize(out float beam,out float bow,out float aft);
            var hull=Quaternion.Euler(0,-boat.transform.eulerAngles.y,0);
            var draw=new RenderParams(enamel){camera=camera,matProps=lensBlock,receiveShadows=false,
                shadowCastingMode=ShadowCastingMode.Off};
            int count=0;
            void Lamp(Vector3 p,Color signal)
            {
                p.y=y;
                count+=DrawLamp(draw,p,signal,ModelOpacity(Distance(eye,p),y-eye.y),
                    hull*(p-centre),beam,bow,aft);
            }
            if(outer)
            {
                const float line=ReturnCurrent.Start-16;
                for(int i=-3;i<=3;i++)
                {
                    if(Abs(eye.x)>line-Range)Lamp(new Vector3(Sign(eye.x)*line,y,(Round(eye.z/22)+i)*22),warning);
                    if(Abs(eye.z)>line-Range)Lamp(new Vector3((Round(eye.x/22)+i)*22,y,Sign(eye.z)*line),warning);
                }
            }
            if(local)
            {
                // The gold survey light marks a genuine cache on the lee side.
                if(DiscoveryCatalog.Current && DiscoveryCatalog.Current.density>0)
                    Lamp(bank.wreck,new Color(1,.65f,.095f));
                for(int i=0;i<6;i++)
                {
                    float a=i*PI/3+bank.turn*Deg2Rad;
                    var v=new Vector3(Cos(a),0,Sin(a));
                    Lamp(bank.centre+v*(OffshoreBank.Radius(bank.shape,a+bank.turn*Deg2Rad)+8),warning);
                }
            }
            return count;
        }
        int DrawLamp(RenderParams draw,Vector3 p,Color signal,float opacity,Vector3 deck,float beam,float bow,float aft,float size=1)
        {
            // Fade the buoy out under the hull instead of poking through the deck.
            float gap=Max(Abs(deck.x)-beam,Max(deck.z-bow,-deck.z-aft));
            float alpha=opacity*SmoothStep(0,1,InverseLerp(.4f,2.2f,gap));
            if(alpha<=0)return 0;
            var water=WaterHeightSampler.Sample(p);
            p.y=water.height;
            lensBlock.SetColor("_Signal",signal);
            lensBlock.SetFloat("_Visibility",alpha);
            var tilt=Quaternion.FromToRotation(up,Vector3.Slerp(up,water.normal,.58f));
            Graphics.RenderMesh(draw,buoy,0,Matrix4x4.TRS(p,tilt,one*size));
            return 1;
        }
        internal int FirstStop(Camera camera,Boats.BoatPrefab boat)
        {
            if(boat.FirstDiveSite is not Vector3 point)return 0;
            var eye=camera.transform.position;
            var signal=boat.InDiveZone ? new Color(.3f,1,.78f) : new Color(1,.72f,.1f);
            var deck=Quaternion.Euler(0,-boat.transform.eulerAngles.y,0)*(point-boat.transform.position);
            boat.SailingSize(out float beam,out float bow,out float aft);
            // The pickup stays charted at the mooring. Let the tether slip to the
            // nearer rail when a hull crosses it, instead of hiding the light.
            float swing=1-SmoothStep(0,1,InverseLerp(0,4,Max(Abs(deck.x)-beam,Max(deck.z-bow,-deck.z-aft))));
            if(swing>0)
            {
                float side=deck.x<0?-1:1;
                var facing=Quaternion.Euler(0,boat.transform.eulerAngles.y,0);
                deck.x=Lerp(deck.x,side*(beam+2.55f),swing);
                point=boat.transform.position+facing*deck;
            }
            var draw=new RenderParams(enamel) { camera=camera, matProps=lensBlock, receiveShadows=false,
                shadowCastingMode=ShadowCastingMode.Off };
            // Only the first dive light needs to be visible all the way from the pier.
            return DrawLamp(draw,point,signal,Fade(Distance(eye,point),point.y-eye.y,196),deck,beam,bow,aft,1.31f);
        }
        internal static float ModelOpacity(float distance,float depth=0) => Fade(distance,depth,Range);
        static float Fade(float distance,float depth,float range)
        {
            // Blend back to the short discovery range below the waves.
            float dive=SmoothStep(0,1,InverseLerp(0,6,depth));
            return 1-SmoothStep(0,1,InverseLerp(Lerp(range*.75f,24,dive),Lerp(range,36,dive),distance));
        }

        // Only draw physical lamps. The depth buffer hides them behind cabins and terrain.
        internal int Chart(Camera camera, Boats.BoatPrefab boat, OceanRenderer sea,int goal)
        {
            var origin=boat.transform.position;
            var eye=camera.transform.position;
            float surface=sea.Settings.waterLevel;
            float depth=surface-eye.y;
            if(ModelOpacity(Abs(depth),depth)<=0) return 0;

            float buoyX=origin.x-Clearance(boat);
            int first=Mathf.Max(1,Seafloor.ShelfIndex(sea.FloorSeed,origin.x,eye.z-Range));
            int last=Seafloor.ShelfIndex(sea.FloorSeed,origin.x,eye.z+Range);
            int submitted=0;
            var draw=new RenderParams(enamel) { camera=camera, matProps=lensBlock, receiveShadows=false,
                shadowCastingMode=ShadowCastingMode.Off };
            for(int index=first;index<=last;index++)
            {
                float z=Seafloor.ShelfCenter(sea.FloorSeed,index,origin.x);
                bool stop=index==goal && z-origin.z<=FishingProfile.DropLead && !boat.AtRest;
                var point=new Vector3(buoyX,surface,z);
                if(boat.FirstDiveSite is Vector3 light && (point-light).sqrMagnitude<Range*Range)continue;
                float opacity=ModelOpacity(Distance(point,eye),depth);
                if(opacity<=0) continue;
                lensBlock.SetFloat("_Visibility",opacity);
                lensBlock.SetColor("_Signal",stop ? new Color(1,.77f,.16f) : Color.red);
                var water=WaterHeightSampler.Sample(point);
                point.y=water.height;
                var tilt=Vector3.Slerp(Vector3.up,water.normal,.58f);
                var rotation=Quaternion.FromToRotation(Vector3.up,tilt);
                Graphics.RenderMesh(draw,buoy,0,Matrix4x4.TRS(point,rotation,Vector3.one));
                submitted++;
            }
            return submitted;
        }

        // A section runs from the underside up the outside of the float. Smooth rings
        // share normals within a casting. Separate sections keep the assembly seams sharp.
        static Mesh Build()
        {
            var vertices = new List<Vector3>(16000);
            var normals = new List<Vector3>(16000);
            var colors = new List<Color>(16000);
            var indices = new List<int>(84000);
            // Alpha is the finish selector for PassageBeacon.
            Color red = new(.94f,.061f,.029f,0), scarlet = new(1,.099f,.042f,0),
                oxblood = new(.39f,.021f,.022f,0), white = new(.94f,.92f,.81f,.2f),
                rubber = new(.028f,.043f,.063f,.4f), iron = new(.084f,.115f,.147f,.6f),
                nickel = new(.55f,.59f,.57f,.6f), bronze = new(.73f,.31f,.076f,.6f),
                lens = Color.white;

            void Connect(int start,int count,bool lowerCap=false,bool upperCap=false)
            {
                for(int j=0;j<count;j++)
                {
                    int a=start+j, b=start+(j+1)%count;
                    if(!upperCap) { indices.Add(a); indices.Add(a+count); indices.Add(b+count); }
                    if(!lowerCap) { indices.Add(a); indices.Add(b+count); indices.Add(b); }
                }
            }

            // Profile pairs are (radius, elevation). Bisect the adjacent tangents so
            // narrow rolled edges do not take their shading from a much longer face.
            void Turn(Vector3 origin, int count, Color paint, params Vector2[] section)
            {
                for(int i=0;i<section.Length;i++)
                {
                    Vector2 pt=section[i];
                    Vector2 slope=((pt-section[Max(0,i-1)]).normalized+
                        (section[Min(i+1,section.Length-1)]-pt).normalized).normalized;
                    int start=vertices.Count;
                    for(int j=0;j<count;j++)
                    {
                        float angle=j*2*PI/count;
                        var radial=new Vector3(Cos(angle),0,Sin(angle));
                        vertices.Add(origin+pt.x*radial+pt.y*up);
                        normals.Add(pt.x==0 ? -up*Sign(slope.x) : radial*slope.y-up*slope.x);
                        colors.Add(paint);
                    }
                    if(i>0) Connect(start-count,count,section[i-1].x==0,pt.x==0);
                }
            }

            // Form bent hollow guards and lifting eyes without any elbow seams.
            void Hoop(Vector3 center, Vector3 x, Vector3 y, float radius, float length, float gauge, Color paint)
            {
                const int steps=20, sides=12;
                Vector3 z=Cross(x,y);
                for(int i=-1;i<=steps+1;i++)
                {
                    float angle=PI*Clamp(i,0,steps)/steps;
                    Vector3 axis=x*Cos(angle)+y*Sin(angle);
                    Vector3 point=center+radius*axis;
                    if(i<0 || i>steps) point-=y*length;
                    int start=vertices.Count;
                    for(int j=0;j<sides;j++)
                    {
                        float t=2*PI*j/sides;
                        var normal=axis*Cos(t)+z*Sin(t);
                        vertices.Add(point+normal*gauge);
                        normals.Add(normal);
                        colors.Add(paint);
                    }
                    if(i>=0) Connect(start-sides,sides);
                }
            }

            void Boss(Vector3 p,float size)
            {
                Turn(p,12,iron,new(size*1.22f,-.012f),new(size*1.22f,.008f),
                    new(size*1.08f,.016f),new(0,.016f));
                Turn(p,6,nickel,new(size,.015f),new(size,.037f),new(size*.8f,.045f),new(0,.045f));
            }

            // Deep molded float, thick replaceable fender with two rounded lips.
            Turn(zero,80,red,new(0,-.82f),new(.63f,-.82f),new(.82f,-.71f),new(.967f,-.5f),
                new(1.038f,-.23f),new(1.058f,.09f),new(1.055f,.436f),new(1.036f,.525f),
                new(1.004f,.583f),new(.96f,.635f),new(.902f,.675f),new(.828f,.702f),
                new(.738f,.712f),new(.5f,.715f),new(0,.715f));
            Turn(zero,80,rubber,new(1.038f,.143f),new(1.087f,.148f),new(1.121f,.168f),
                new(1.137f,.194f),new(1.137f,.232f),new(1.13f,.245f),new(1.117f,.253f),
                new(1.117f,.278f),new(1.13f,.286f),new(1.136f,.299f),new(1.134f,.333f),
                new(1.118f,.365f),new(1.081f,.38f),new(1.044f,.381f));
            Turn(zero,80,oxblood,new(1.049f,.389f),new(1.064f,.393f),new(1.064f,.407f),new(1.05f,.41f));

            // Bolted foot and lifting eyes, mirrored so the face remains visible from either approach.
            Turn(zero,72,iron,new(.724f,.705f),new(.727f,.72f),new(.715f,.736f),new(.5f,.736f));
            Turn(zero,72,oxblood,new(.704f,.729f),new(.702f,.762f),new(.687f,.776f),new(.49f,.776f));
            for(int i=0;i<12;i++)
            {
                float t=(i+.5f)*PI/6;
                Boss(new Vector3(.636f*Cos(t),.775f,.636f*Sin(t)),.034f);
            }
            for(int side=-1;side<=1;side+=2)
            {
                var p=new Vector3(side*.812f,.67f,0);
                var tilt=(up+.44f*side*right).normalized;
                Hoop(p+tilt*.18f,forward,tilt,.154f,.238f,.046f,scarlet);
                for(int leg=-1;leg<=1;leg+=2)
                    Turn(p+forward*(leg*.154f),16,oxblood,new(.089f,-.034f),new(.09f,.025f),
                        new(.084f,.05f),new(.068f,.07f),new(0,.071f));
            }

            // Radiused neck with a broad ivory reflective band, edged by slim rolled beads.
            Turn(zero,80,red,new(.589f,.77f),new(.58f,.797f),new(.552f,.823f),
                new(.526f,.854f),new(.508f,.894f),new(.493f,.96f),new(.464f,1.23f),
                new(.409f,1.8f),new(.383f,2.063f),new(.374f,2.102f),new(.354f,2.13f),new(.32f,2.144f));
            Turn(zero,80,white,new(.467f,1.259f),new(.412f,1.819f));
            foreach(float y in new[]{1.25f,1.817f})
            {
                float r=.464f-(y-1.23f)*.0965f;
                Turn(zero,80,oxblood,new(r-.006f,y-.021f),new(r+.013f,y-.014f),
                    new(r+.016f,y),new(r+.01f,y+.014f),new(r-.006f,y+.019f));
            }
            Turn(zero,64,iron,new(.377f,2.084f),new(.392f,2.093f),new(.397f,2.11f),
                new(.397f,2.157f),new(.389f,2.169f),new(.295f,2.17f));
            Turn(zero,64,bronze,new(.396f,2.116f),new(.4f,2.12f),new(.4f,2.141f),new(.394f,2.145f));

            // Marine Fresnel lamp, seated in a gasket with two crossing crash bars.
            Turn(zero,64,scarlet,new(.34f,2.164f),new(.413f,2.182f),new(.427f,2.208f),
                new(.427f,2.247f),new(.418f,2.263f),new(.399f,2.271f),new(0,2.272f));
            Turn(zero,56,rubber,new(.311f,2.269f),new(.309f,2.311f),new(.292f,2.326f),new(.217f,2.326f));
            Turn(zero,56,bronze,new(.28f,2.32f),new(.284f,2.333f),new(.281f,2.355f),new(.228f,2.357f));
            for(int i=0;i<5;i++)
            {
                float y=2.351f+.075f*i;
                Turn(zero,56,lens,new(.239f,y),new(.258f,y+.012f),new(.262f,y+.03f),
                    new(.253f,y+.062f),new(.239f,y+.075f));
            }
            Turn(zero,56,lens,new(.239f,2.726f),new(.233f,2.776f),new(.213f,2.815f),
                new(.183f,2.845f),new(.14f,2.867f),new(.077f,2.879f),new(0,2.882f));
            for(int i=0;i<2;i++)
            {
                float a=(i+.5f)*PI*.5f;
                var axis=new Vector3(Cos(a),0,Sin(a));
                Hoop(up*(2.699f-i*.046f),axis,up,.354f,.51f,.025f,iron);
                for(int j=-1;j<=1;j+=2)
                    Turn(axis*(j*.354f),16,iron,new(.051f,2.268f),new(.049f,2.308f),
                        new(.043f,2.323f),new(.024f,2.332f));
            }

            var mesh=new Mesh { name="Red channel buoy" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal void Dispose()
        {
            Object.Destroy(buoy);
            Object.Destroy(enamel);
        }
    }
}
