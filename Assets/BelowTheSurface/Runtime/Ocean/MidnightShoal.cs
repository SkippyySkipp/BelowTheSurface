using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // Reuse the migration envelope. Only the three fish already reserved for
    // escorts enter the catch simulation. The ribbon behind them is local.
    internal sealed class MidnightShoal
    {
        internal const string Id="PetrelLights";
        internal const float Duration=84;
        internal static float Day(OceanRenderer sea)=>sea.solarStart/24+sea.SolarSeconds/Mathf.Max(6,sea.solarPeriod);
        internal static bool Window(float day)=>Mathf.Abs(day-Mathf.Round(day))<.04f;
        internal static Vector3 Point(Migration route,float t)
        {
            t=Mathf.Clamp01(t);
            float u=t*t*(3-2*t);
            var flat=route.center+Quaternion.Euler(0,route.bearing,0)*new Vector3(
                8.4f*Mathf.Sin(Mathf.PI*u),0,-(1-u)*(route.curl+17));
            // The lit crest comes closest to the deck just before the turn.
            float depth=Mathf.Lerp(14,2.25f,Mathf.SmoothStep(0,1,t/.36f));
            depth=Mathf.Lerp(depth,route.center.y,Mathf.SmoothStep(0,1,(t-.63f)/.36f));
            flat.y=OceanRenderer.Active.Settings.waterLevel-depth;
            return flat;
        }
        internal static Quaternion Heading(Migration route,float t)
        {
            var d=Point(route,Mathf.Clamp(t+.011f,.022f,1))-Point(route,Mathf.Clamp(t-.011f,0,.978f));
            d.y=0;
            return Quaternion.LookRotation(d);
        }
        internal static bool Plot(Vector3 boat,TideVault vault,float now,out Migration route)
        {
            var sea=OceanRenderer.Active;
            float surface=sea.Settings.waterLevel;
            var end=vault.origin+TideVault.Entry+Vector3.back*2;
            var dir=end-boat;
            dir.y=0;
            bool close=dir.sqrMagnitude<45*45 && dir.sqrMagnitude>10*10;
            if(!close)
            {
                dir=new Vector3(14,0,23);
                end=boat+dir;
            }
            end.y=close?Mathf.Clamp(surface-end.y,4.7f,10):6;
            route=new Migration{id=Id,start=now,center=end,bearing=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,curl=dir.magnitude};
            // Limit the initial descent where the shelf is shallow. Store the
            // actual course in the usual replication packet, not sampled poses.
            for(int k=0;k<=24;k++)
            {
                var p=Point(route,k/24f);
                if(Seafloor.Height(p)>surface-3.6f || sea.ReefAt(p,1.6f,out var cliff) && cliff.crown.y>surface-3.5f)return false;
            }
            return true;
        }
        internal static Vector3 Water(Migration route,float t)
        {
            var p=Point(route,t);
            p.y=Mathf.Max(p.y,Seafloor.Height(p)+1.66f);
            if(OceanRenderer.Active.ReefAt(p,.8f,out var reef))p.y=Mathf.Max(p.y,reef.crown.y+1.27f);
            return Boats.DivingBell.Outside(p,2.7f);
        }

        static readonly int Shimmer=Shader.PropertyToID("_BTS_LanternWake");
        static readonly int Ribbon=Shader.PropertyToID("_BTS_LanternTail");
        bool bright;
        // Use the actual course on both ends. A lookout sees a patch of
        // disturbed surface even when the fish below it are hidden by glare.
        internal static float LightAt(Vector3 point,float t)
        {
            float depth=OceanRenderer.Active.Settings.waterLevel-point.y;
            return Mathf.SmoothStep(0,1,Mathf.Min((5.1f-depth)*.41f,Mathf.Min(t*9,(1-t)*12)));
        }
        internal void Dim()
        {
            if(!bright)return;
            bright=false;
            Shader.SetGlobalVector(Shimmer,Vector4.zero);
            Shader.SetGlobalVector(Ribbon,Vector4.zero);
        }
        void Surface(Migration route,float t)
        {
            var head=Water(route,t);
            float amount=LightAt(head,t);
            if(amount<.003f){Dim();return;}
            var tail=Water(route,Mathf.Max(0,t-.158f));
            bright=true;
            Shader.SetGlobalVector(Shimmer,new Vector4(head.x,head.z,t*Duration,amount));
            Shader.SetGlobalVector(Ribbon,new Vector4(tail.x,tail.z,0,0));
        }
        readonly Matrix4x4[] shoal=new Matrix4x4[72];
        Material glow;
        Mesh mesh;
        internal void Draw(Migration route,float clock,Vector3 eye)
        {
            float t=(clock-route.start)/Duration;
            if(t<0 || t>=1 || (Point(route,t)-eye).sqrMagnitude>72*72){Dim();return;}
            Surface(route,t);
            if(!SystemInfo.supportsInstancing)return;
            if(!mesh)
            {
                var template=Resources.Load<Material>("JellyGlow");
                if(!template)return;
                glow=new Material(template){enableInstancing=true};
                mesh=LanternJellies.MakeJelly();
            }
            float sea=OceanRenderer.Active.Settings.waterLevel;
            int n=0;
            int rows=OceanRenderer.SceneryQuality switch{0=>6,1=>11,_=>18};
            for(int i=0;i<rows;i++)
            {
                float phase=t-.23f*i/rows;
                if(phase<=0)break;
                var point=Water(route,phase);
                var across=Heading(route,phase)*Vector3.right;
                float fade=Mathf.Clamp01(Mathf.Min(phase*13,(1-t)*14));
                for(int k=0;k<4;k++)
                {
                    float arc=(k*1.57f+i*2.39f)+clock*.44f;
                    var pos=point+across*(Mathf.Sin(arc)*1.4f+.46f*Mathf.Cos(clock*.24f+i));
                    pos.y=Mathf.Min(sea-.78f,pos.y+.67f*Mathf.Cos(arc)+.22f);
                    // Luminous plankton touches the surface where the school rises.
                    if(k==0 && sea-point.y<3.2f)pos.y=WaterHeightSampler.Sample(pos).height-.77f;
                    float scale=(.48f+.51f*Mathf.Pow(.5f+.5f*Mathf.Cos(arc),2))*fade*(1-.46f*i/rows);
                    shoal[n++]=Matrix4x4.TRS(pos,Quaternion.identity,Vector3.one*scale);
                }
            }
            if(n==0)return;
            glow.SetFloat("_JellyRange",62);
            glow.SetFloat("_JellyTime",clock-route.start);
            glow.SetFloat("_Haze",RenderSettings.fog?RenderSettings.fogDensity:0);
            var render=new RenderParams(glow){shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,lightProbeUsage=LightProbeUsage.Off};
            Graphics.RenderMeshInstanced(render,mesh,0,shoal,n);
        }
        internal void Release()
        {
            Dim();
            if(glow)Object.Destroy(glow);
            if(mesh)Object.Destroy(mesh);
        }
    }
}
