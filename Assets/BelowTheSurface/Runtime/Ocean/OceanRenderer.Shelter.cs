using UnityEngine;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    public sealed partial class OceanRenderer
    {
        // A circle is (centre x,z, inner radius, inverse width). Keep the same
        // smooth envelope on the CPU and in StylizedOcean. Never move sea level.
        readonly Vector4[] shelter=new Vector4[12];
        readonly Vector4[] beachAxes=new Vector4[Multiplayer.CoopSession.Capacity];
        static Vector4 Lee(Vector3 p,float radius,float width) => new(p.x,p.z,radius,1/width);
        static float Response(Vector2 point,Vector4 c)
        {
            float dx=point.x-c.x,dz=point.y-c.y;
            float r2=dx*dx+dz*dz;
            if(r2<=c.z*c.z)return .12f;
            float end=c.z+1/c.w;
            if(r2>=end*end)return 1;
            return SmoothStep(.12f,1,(Sqrt(r2)-c.z)*c.w);
        }

        static Vector4 IslandLee(in PassageAtlas.Isle island)=>Lee(island.centre,island.a*1.15f,42);

        internal float WaveExposure(Vector2 point)
        {
            if(!HasFloor)return 1;
            float scale=1;
            for(int i=0;i<lodgeCount;i++)
                scale=Min(scale,Response(point,Lee(lodges[i].origin,36,56)));
            if(vault?.sound is {revision:>0} chart)
            {
                if(chart.quay!=default)scale=Min(scale,Response(point,Lee(chart.quay,23,34)));
                if(chart.derrick!=default)
                {
                    scale=Min(scale,Response(point,Lee(chart.derrick,12,28)));
                    scale=Min(scale,Response(point,Lee(chart.derrick+RigChannel.Mine,11,22)));
                }
            }
            var nearby=PassageAtlas.Candidates(point.x,point.y);
            if(nearby!=null)for(int j=0;j<nearby.Count;j++)
                scale=Min(scale,Response(point,IslandLee(PassageAtlas.Islands[nearby[j]])));
            var bank=OffshoreBank.At(FloorSeed,new Vector3(point.x,0,point.y));
            if(bank.Exposed)scale=Min(scale,Response(point,Lee(bank.centre,26,42)));
            return scale;
        }

        void BindShelter()
        {
            int count=0;
            Vector4 rig=Vector4.zero;
            if(HasFloor)
            {
                for(int i=0;i<lodgeCount;i++)
                {
                    shelter[count++]=Lee(lodges[i].origin,36,56);
                    var axis=Quaternion.Inverse(lodges[i].toLocal)*Vector3.forward;
                    beachAxes[i]=new Vector4(axis.x,axis.z,0,0);
                }
                if(vault?.sound is {revision:>0} chart)
                {
                    if(chart.quay!=default)shelter[count++]=Lee(chart.quay,23,34);
                    if(chart.derrick!=default)
                    {
                        rig=new Vector4(chart.derrick.x,chart.derrick.z,1,0);
                        shelter[count++]=Lee(chart.derrick,12,28);
                        shelter[count++]=Lee(chart.derrick+RigChannel.Mine,11,22);
                    }
                }
                // Only banks near the camera can overlap the resolved wave grid.
                Vector3 p=transform.position;
                foreach(var island in PassageAtlas.Islands)
                {
                    float range=island.a*1.15f+128;
                    if(count<shelter.Length && (island.centre-p).sqrMagnitude<range*range)
                        shelter[count++]=IslandLee(island);
                }
                int x=OffshoreBank.Column(p.x),z=FloorToInt(p.z/OffshoreBank.Span);
                for(int dx=-1;dx<=1;dx++)
                for(int dz=-1;dz<=1;dz++)
                {
                    var bank=OffshoreBank.Sector(FloorSeed,x+dx,z+dz);
                    if(!bank.Exposed || (bank.centre-p).sqrMagnitude>215*215 || count>=shelter.Length)continue;
                    shelter[count++]=Lee(bank.centre,26,42);
                }
            }
            // The opaque copy is optional on lower graphics presets. Never
            // force an extra camera pass for glassy water on those devices.
            bool refract=HasFloor && followTarget && followTarget.TryGetComponent<UniversalAdditionalCameraData>(out var view)
                && view.requiresColorTexture;
            properties.SetFloat("_RefractShelf",refract ? 1 : 0);
            properties.SetVector("_RigShore",rig);
            properties.SetInt("_LodgeCount",HasFloor ? lodgeCount : 0);
            if(HasFloor && lodgeCount>0)properties.SetVectorArray("_BeachAxes",beachAxes);
            properties.SetInt("_ShelterCount",count);
            if(count>0)properties.SetVectorArray("_Shelter",shelter);
        }
    }
}
