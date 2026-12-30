using UnityEngine;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class FarSound
    {
        public Vector3 throat;
        internal const float Span=360;
        internal static readonly int[] Drops={18,72,128,188,256,322,360};
        internal static Vector3 Rest(int index)=>index==6?Vector3.down*(Span-.465f):
            Quaternion.Euler(0,index*60,0)*new Vector3(0,-Drops[index],6.643f);
        internal static Vector3 Sounding(OceanRenderer water)
        {
            // Midway between neighbouring spire cells on the 381 m shelf. Reject
            // sites whose dry exit could move under pack ice or into a reef.
            float line=water.Settings.waterLevel;
            int offset=(int)((uint)water.FloorSeed%6);
            // Preserve every previously valid choice. On the finite chart the
            // old row runs back into shallows, sometimes before even the first
            // column. Search the deep channel south of the first barrier isle
            // before giving up. Stay on the same grid and run every clearance
            // test on the whole shaft, including its 360 m exit.
            const int prior=66;
            for(int i=0;i<prior+48;i++)
            {
                int cell=i-prior;
                float x=(i%2==0?-1:1)*(i<prior?3+offset+i/2:1+cell/2%4)*34;
                float z=i<prior ? Mathf.Round(Seafloor.ShelfCenter(water.FloorSeed,7,x)/34)*34 :
                    (33+cell/8)*34;
                var p=new Vector3(x,line-14,z);
                if(WinterLead.Overhead(p) || water.ReefAt(p,21,out _) || LegendGrounds.BlocksPatrol(water,p,18))continue;
                bool ok=true;
                for(int k=-2;k<=2 && ok;k++)for(int j=-2;j<=2;j++)
                {
                    var pt=p+new Vector3(k*6,0,j*6);
                    float h=Seafloor.Height(pt);
                    if(!float.IsFinite(h) || h>p.y-Span-.62f || Seafloor.Reserved(water,pt.x,pt.z,0,5.4f) ||
                        WinterLead.Overhead(pt) || DeepWater.Surface(pt)>h+.1f){ok=false;break;}
                }
                if(ok)return p;
            }
            return default;
        }
        internal static bool Shaft(Vector3 here,float radius,out Vector3 q)
        {
            q=default;
            if(!OceanRenderer.Active || OceanRenderer.Active.vault?.sound is not {revision:>0} bank || bank.throat==default)return false;
            q=here-bank.throat;
            return q.y<7.74f && q.y>=-Span-.47f && q.x*q.x+q.z*q.z<radius*radius;
        }
        internal static Vector3 Tow(Vector3 here,Vector3 destination)
        {
            if(!Shaft(here,9.34f,out var local))return destination;
            // Draw the swimmer off the ledge before lifting, then clear the crown.
            float lift=local.x*local.x+local.z*local.z>8.42f?.47f:11;
            return here+new Vector3(-local.x,lift,-local.z);
        }
    }
}
