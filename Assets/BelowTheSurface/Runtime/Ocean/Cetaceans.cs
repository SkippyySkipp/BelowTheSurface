using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Cosmetic passages use the replicated ocean clock, boat slots and diver poses.
    // No network objects, per-animal Update calls, physics bodies or audio sources.
    internal sealed class Cetaceans : System.IDisposable
    {
        internal const int PodInterval=87, WhaleInterval=122;
        const string Folder="Cetaceans/";
        static readonly int Pose=Shader.PropertyToID("_Pose"), Bend=Shader.PropertyToID("_Bend");
        readonly MaterialPropertyBlock block=new();
        readonly MarineSpray spray=new();
        readonly Animal whale, dolphin;
        readonly Vector3[] centres=new Vector3[6];
        readonly bool[] following=new bool[6];

        sealed class Animal
        {
            internal readonly Mesh mesh, farMesh;
            internal readonly Material skin;
            internal readonly float length;
            internal Animal(string name,float metres)
            {
                length=metres;
                mesh=Read(name,metres);
                farMesh=Read(name+"Far",metres);
                farMesh.UploadMeshData(true);
                skin=new Material(Resources.Load<Shader>(Folder+"Skin")) {name=name};
                foreach(string map in new[]{"Skin","Normal","Finish"})
                    skin.SetTexture("_"+map,Resources.Load<Texture2D>(Folder+name+map));
                mesh.UploadMeshData(true);
            }
            internal void Release() { Object.Destroy(mesh); Object.Destroy(farMesh); Object.Destroy(skin); }
        }

        internal static Mesh Read(string name,float length)
        {
            // The authored stream stores two counts, then ten little-endian
            // floats per vertex and a contiguous triangle index buffer.
            var file=Resources.Load<TextAsset>(Folder+name).bytes;
            if(!System.BitConverter.IsLittleEndian)
                for(int j=0;j<file.Length;j+=4)System.Array.Reverse(file,j,4);
            var words=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,int>(new System.ReadOnlySpan<byte>(file));
            int count=words[0],indices=words[1];
            if(count<0 || indices<0 || 8L+40L*count+4L*indices!=file.Length)
                throw new InvalidDataException("Invalid cetacean geometry "+name);
            var data=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,float>(new System.ReadOnlySpan<byte>(file,8,count*40));
            var points=new Vector3[count];
            var normals=new Vector3[count];
            var uv=new Vector2[count];
            var weights=new Vector2[count];
            var faces=words.Slice(2+count*10,indices).ToArray();
            for(int i=0;i<count;i++)
            {
                int j=i*10;
                points[i]=new Vector3(data[j],data[j+1],data[j+2]);
                normals[i]=new Vector3(data[j+3],data[j+4],data[j+5]);
                uv[i]=new Vector2(data[j+6],data[j+7]);
                weights[i]=new Vector2(data[j+8],data[j+9]);
            }
            var mesh=new Mesh {name=name,vertices=points,normals=normals,uv=uv,uv2=weights,triangles=faces};
            mesh.RecalculateTangents();
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(.91f,.69f,1.3f)*length);
            return mesh;
        }

        internal Cetaceans()
        {
            whale=new Animal("Humpback",14);
            dolphin=new Animal("Bottlenose",2.85f);
        }

        void Draw(Animal a,Vector3 p,Quaternion facing,float size,float range,Vector4 motion,Vector4 form)
        {
            if(form.w<=.01f)return;
            block.Clear();
            block.SetVector(Pose,motion);
            block.SetVector(Bend,form);
            var model=range>5*a.length*size ? a.farMesh : a.mesh;
            Graphics.DrawMesh(model,Matrix4x4.TRS(p,facing,Vector3.one*size),a.skin,0,null,0,block,ShadowCastingMode.Off,false);
        }

        // Smooth approaches below the surface outside the ballistic portion.
        internal static float Leap(float seconds)
        {
            float t=Abs(seconds);
            if(t<.66f)return 1.82f-4.905f*t*t;
            return -1.87f+1.553f*Exp(-4.17f*(t-.66f));
        }

        static float Window(float t,float span,float edge) =>
            SmoothStep(0,1,Clamp01(Min(t,span-t)/edge));

        internal static float SocialWeight(float time) => Window(time-13,23,5);

        internal void Passage(OceanRenderer sea,int slot,Vector3 boat,Vector3 eye,Vector3? swimmer,float clear)
        {
            float now=sea.WaveTime;
            int seed=(sea.FloorSeed&1023)+slot*71;
            float water=sea.Settings.waterLevel;
            float pod=Repeat(now+seed,PodInterval);
            int visit=FloorToInt((now+seed)/PodInterval);
            float side=((visit+slot)&1)==0?1:-1;
            Vector3 standby=boat+Vector3.right*side*21+Vector3.forward*7;
            standby.y=water-2;
            if(!following[slot] || pod<1 || (centres[slot]-boat).sqrMagnitude>10000)
                centres[slot]=standby;
            following[slot]=true;
            float social=swimmer.HasValue ? SocialWeight(pod) : 0;
            var centre=Vector3.Lerp(standby,swimmer??standby,social);
            centres[slot]=Vector3.MoveTowards(centres[slot],centre,Time.deltaTime*7f);
            if(pod<56) Pod(sea,centres[slot],eye,pod,side,now,social,clear,seed,visit);

            // Two breaths on a long pass. Adjacent voyages alternate inshore and offshore tracks.
            float time=Repeat(now+seed*2,WhaleInterval);
            if(time>68)return;
            bool far=(FloorToInt((now+seed*2)/WhaleInterval)&1)!=0;
            float lane=(slot%2==0?-1:1)*(far?70:27);
            Vector3 p=boat+new Vector3(lane+4*Sin(time*.11f),0,(time-34)*2.75f);
            p.y=water;
            float range=(eye-p).magnitude;
            if(range>133)return;
            float depth=water-Seafloor.Height(p);
            if(depth<17)return;
            float t=time<34?time-23:time-45;
            float rise=Exp(-t*t*.054f);
            float obstacle=SmoothStep(0,1,Clamp01((sea.BirdClearance(p,now,18)-water)*.3f));
            float offset=Lerp(-Min(depth-4,12),-.31f,rise)-obstacle*5;
            float pitch=Clamp(-t*rise*.29f,-.55f,.55f);
            var rotation=Quaternion.LookRotation(new Vector3(.16f*Cos(time*.11f),pitch,1))*
                Quaternion.Euler(0,0,5*Sin(time*.56f));
            Vector3 vent=rotation*new Vector3(0,1.04f,3.724f);
            float wave=WaterHeightSampler.Sample(p+vent).height;
            p.y=water+offset+rise*(wave-water);
            float visible=clear*Window(time,68,8)*InverseLerp(133,89,range)*InverseLerp(17,25,depth);
            float mouth=Pow(Max(0,Sin(time*.54f)),6)*.75f*(1-rise);
            Draw(whale,p,rotation,1,range,new Vector4(14,now*1.92f,mouth,1-.54f*rise),
                new Vector4(.08f*Sin(time*.29f),.11f*rise,0,visible));
            if(obstacle<.05f && visible>.05f && t>=-.46f && t<2.44f)
            {
                // The mist peels away from the moving blowholes after exhalation.
                var source=p+vent;
                source.y=Max(source.y,wave+.14f);
                source.z-=Max(0,t-.16f)*2.75f;
                spray.Draw(source,t+.46f,true,visible);
            }
        }

        // Three parallel tracks flow into concentric arcs around a swimmer, then
        // straighten on departure. The rear row hangs farther back on tight turns.
        internal static Vector3 PodTrack(float time,float side,float social,int member,float offset)
        {
            const float turnStart=10, turnEnd=36, rate=4*PI/(turnEnd-turnStart);
            float along=time-turnStart-(member>=3 ? 1.2f+.8f*social : 0)+.16f*Sin(.79f*time+offset);
            float orbit=Clamp(along,0,turnEnd-turnStart);
            float angle=orbit*rate;
            float radius=8.6f+2.8f*(member%3)-4.2f*social+.34f*Sin(time*.87f+offset);
            return new Vector3(-side*radius*Cos(angle),0,-radius*Sin(angle)-(along-orbit)*5.2f);
        }

        // Each pass includes an abreast pair. The other opportunity alternates
        // between a lone leap and a follower. Everyone else swims under the wave.
        internal static float JumpTime(int seed,int visit,int burst,int member,out float height)
        {
            uint roll=PelagicClimate.Hash(seed,unchecked(visit*4+burst));
            int leader=(int)(roll%3);
            int partner=(leader+1+(int)((roll>>4)&1))%3;
            int rear=3+(int)((roll>>6)%(uint)(1+seed%3));
            float peak=(burst<2?5.85f:38.5f)+(burst%2)*5.25f+((roll>>8)&255)*.0024f-.3f;
            height=.72f+.005f*((roll>>(16+member))&63);
            if(member==leader)return peak;
            float spread=((roll>>24)&255)/255f;
            if((burst&1)==0 && member==partner)
                return peak+.1f+.21f*spread;
            if((burst&1)!=0 && ((seed+visit+burst/2)&1)==0 && member==rear)
                return peak+.66f+.36f*spread;
            return -1;
        }

        void Pod(OceanRenderer sea,Vector3 centre,Vector3 eye,float time,float side,float now,float social,float clear,int seed,int visit)
        {
            float water=sea.Settings.waterLevel;
            int count=4+seed%3;
            int burst=time<8.95f?0:time<25?1:time<41.6f?2:3;
            for(int i=0;i<count;i++)
            {
                float offset=(PelagicClimate.Hash(seed+i,visit)&1023)*.00614f;
                float phase=time+offset;
                float visible=Window(time,53,5)*clear;
                if(visible<.01f)continue;
                Vector3 track=PodTrack(time,side,social,i,offset);
                Vector3 p=centre+track;
                float range=(p-eye).magnitude;
                if(range>76)continue;
                visible*=InverseLerp(76,55,range);
                float gap=sea.BirdClearance(p,now,10)-water;
                float dive=SmoothStep(0,1,Clamp01(gap*.34f));
                float wave=WaterHeightSampler.Sample(p).height;
                float peak=JumpTime(seed,visit,burst,i,out float height);
                // Shorter jumps spend less time in the air at the same gravity.
                float duration=Sqrt(height);
                float leap=(time-peak)/duration;
                float fly=peak<0 ? 0 : Window(leap+1.8f,3.6f,.86f)*(1-dive);
                float rest=Min(centre.y,water-1.85f)+.45f*Sin(phase*1.66f);
                p.y=Lerp(rest,wave+height*Leap(leap),fly)-dive*2.75f;
                float floor=Seafloor.Height(p);
                visible*=InverseLerp(.45f,1.6f,p.y-floor);
                if(visible<.01f || Boats.DivingBell.Intersects(p,1.6f))continue;
                var heading=(PodTrack(time+.025f,side,social,i,offset)-track)*40;
                heading.y=.747f*Cos(phase*1.66f);
                if(fly>0)
                    heading.y=Lerp(heading.y,duration*(Leap(leap+.02f)-Leap(leap-.02f))*25,fly);
                float airborne=fly*InverseLerp(-.4f,.55f,p.y-wave);
                float bank=Window(time-10,26,1.5f);
                var rot=Quaternion.LookRotation(heading)*Quaternion.Euler(0,0,
                    (5*Sin(phase*1.12f)-side*14*bank)*(1-airborne));
                float jaw=Pow(Max(0,Sin(phase*1.93f)),7)*.43f*(1-airborne);
                Draw(dolphin,p,rot,.84f+.051f*i,range,new Vector4(2.85f,phase*6.65f,jaw,1-airborne*.86f),
                    new Vector4(-side*.17f*bank,.29f*airborne,i%3==1?.86f:0,visible));
                if(fly>.65f)
                {
                    float elapsed=(leap<.58f?leap+.64f:leap-.58f)*duration;
                    var impact=centre+PodTrack(time-elapsed,side,social,i,offset);
                    impact.y=WaterHeightSampler.Sample(impact).height;
                    spray.Draw(impact,elapsed,false,visible*fly);
                }
            }
        }

        public void Dispose()
        {
            dolphin.Release();
            whale.Release();
            spray.Dispose();
        }
    }

    internal sealed class MarineSpray : System.IDisposable
    {
        static readonly int Jet=Shader.PropertyToID("_Jet");
        readonly MaterialPropertyBlock block=new();
        readonly Material spray;
        readonly Mesh droplets;
        internal MarineSpray()
        {
            spray=new Material(Resources.Load<Shader>("Cetaceans/Spray"));
            const int count=210;
            var rng=new System.Random(539);
            var points=new Vector3[count*4];
            var uv=new Vector2[count*4];
            var faces=new int[count*6];
            float Next()=>(float)rng.NextDouble();
            for(int i=0;i<count;i++)
            {
                Vector3 seed=new(Next(),Next(),Next());
                int k=i*4;
                for(int j=0;j<4;j++)
                {
                    points[k+j]=seed;
                    uv[k+j]=new Vector2((j&1)*2-1,(j&2)-1);
                }
                int n=i*6;
                faces[n]=k; faces[n+1]=k+1; faces[n+2]=k+2;
                faces[n+3]=k+2; faces[n+4]=k+1; faces[n+5]=k+3;
            }
            droplets=new Mesh {name="Condensation",vertices=points,uv=uv,triangles=faces,bounds=new Bounds(Vector3.up*2,Vector3.one*12)};
            droplets.UploadMeshData(true);
        }

        internal void Draw(Vector3 point,float age,bool breath,float visibility,float scale=1)
        {
            if(age<0 || age>(breath?2.9f:1.2f))return;
            block.Clear();
            block.SetVector(Jet,new Vector4(age,breath?1:0,breath?1.8f:.25f,visibility));
            Graphics.DrawMesh(droplets,Matrix4x4.TRS(point,Quaternion.identity,Vector3.one*scale),
                spray,0,null,0,block,ShadowCastingMode.Off,false);
        }

        public void Dispose()
        {
            Object.Destroy(spray);
            Object.Destroy(droplets);
        }
    }
}
