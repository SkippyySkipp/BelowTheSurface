using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // One deterministic bank per outer sector. The chart, mesh, keel and
    // divers query the same world position even on opposite sides of the map.
    internal readonly struct OffshoreBank
    {
        internal const int Span=288, Shapes=12;
        // Keep a continuous deep-water channel for the original abyssal
        // gardens, guided dives and merchant lanes. Shift both grids by an
        // integral number of discovery cells to preserve wreck alignment.
        const int Channel=144;
        internal static int Column(float x)=>x<0 ? Min(-1,FloorToInt((x+Channel)/Span))
            : Max(0,FloorToInt((x-Channel)/Span));
        internal readonly Vector3 centre, wreck;
        internal readonly int shape;
        internal readonly float turn, depth;
        internal readonly string salvage;
        internal bool Exists=>depth>0;
        // Most outer wrecks are submerged. Leave open water between the
        // archipelagos and retire surface rocks within their approach lanes.
        internal bool SalvageOpen=>Exists && PassageAtlas.Distance(wreck)>70 && !Soundings.InTrench(wreck.x,wreck.z);
        internal bool Exposed=>Exists && ((int)(turn*256/360)&31)==0 && SalvageOpen && ReturnCurrent.Radius(centre)<ReturnCurrent.Start-140 &&
            PassageAtlas.Distance(centre)>80 && !Soundings.InTrench(centre.x,centre.z);
        internal float BeachDistance(Vector3 p)=>ShoreDistance(p)-4.4f;

        internal static OffshoreBank At(int seed,Vector3 p)=>
            Sector(seed,Column(p.x),FloorToInt(p.z/Span));

        internal static OffshoreBank Sector(int seed,int x,int z)
        {
            // Leave campaign routes, homes, and the last tidal run-out clear.
            if(x is >=-2 and <2 && z is >=-2 and <5 || x is <-345 or >=345 || z is <-345 or >=345 ||
                x==ReturnCurrent.Sectors-1 || x== -ReturnCurrent.Sectors)
                return default;
            uint h=unchecked((uint)(seed^x*73856093^z*19349663^0x27bd983));
            h=unchecked((h^(h>>16))*0x7feb352du);
            h=unchecked((h^(h>>15))*0x846ca68bu);
            return new OffshoreBank(x,z,h^(h>>16));
        }

        OffshoreBank(int x,int z,uint h)
        {
            // Keep every cove in its own 24 m discovery cell. The 96 m skirt
            // ends before any sector boundary, including negative coordinates.
            centre=new Vector3(x*Span+(x<0?-Channel:Channel)+108+24*(h&3),0,z*Span+108+24*((h>>2)&3));
            wreck=centre+48*(((h>>4)&3) switch
                { 0=>Vector3.left,1=>Vector3.right,2=>Vector3.forward,_=>Vector3.back });
            shape=(int)((h>>6)%Shapes);
            turn=((h>>10)&255)*360f/256;
            int kind=(int)((h>>18)%3);
            salvage=kind==0?"skiff":kind==1?"galleon":"ironclad";
            depth=(kind==0?7:kind==1?23:48)+((h>>23)&3);
        }

        // Local radial profile shared by the waterline and the sculpted bluff.
        internal static float Radius(int form,float a)=>
            (14+form%4*1.45f)*(1+.135f*Sin(3*a+form)+.091f*Cos(2*a-form)+.063f*Sin(7*a+form*.65f));

        internal float ShoreDistance(Vector3 point)
        {
            var d=point-centre;
            float r=Sqrt(d.x*d.x+d.z*d.z);
            if(r>=48)return r-24;
            float edge=Radius(shape,Atan2(d.z,d.x)+turn*Deg2Rad);
            return r-Lerp(edge,24,SmoothStep(0,1,InverseLerp(36,48,r)));
        }

        internal float Bed(float x,float z,float sea,float original)
        {
            if(!Exists)return original;
            Vector3 p=new(x,0,z);
            float r=(p-centre).sqrMagnitude;
            if(r>=96*96)return original;
            if(!Exposed)
            {
                float range=(p-wreck).magnitude;
                if(range>=43 || !SalvageOpen)return original;
                return Lerp(sea-depth,original,SmoothStep(0,1,InverseLerp(14,43,range)));
            }
            float shore=BeachDistance(p);
            // A pale, gently shelving apron gives a visible warning before
            // the keel grounds. Flatten only the wreck's own patch of sand.
            float beach=PassageAtlas.BeachDepth(shore);
            float drop=SmoothStep(0,1,InverseLerp(6,25,shore));
            float cove=Lerp(beach,depth,drop)+drop*.72f*Sin(.29f*x)*Cos(.28f*z);
            cove=Lerp(depth,cove,SmoothStep(0,1,InverseLerp(12,19,(p-wreck).magnitude)));
            // A wide beach can reach into the wreck foundation. Preserve
            // the full sand slope plus one 2 m grid diagonal around its rim.
            cove=Lerp(beach,cove,SmoothStep(0,1,InverseLerp(7.5f,11,shore)));
            // Slump the outer apron into three unequal spurs. The lee side
            // protects the charted wreck. The exposed side falls off quickly.
            float radius=Sqrt(r);
            float theta=Atan2(z-centre.z,x-centre.x)+turn*Deg2Rad;
            float spur=.5f+.22f*Cos(3*theta)+.17f*Sin(2*theta+shape)+.11f*Cos(7*theta);
            float refuge=1-SmoothStep(0,1,InverseLerp(12,35,(p-wreck).magnitude));
            float lip=Max(Lerp(34,60,spur),refuge*63);
            float toe=Min(96,lip+Lerp(19,42,spur));
            return Lerp(sea-cove,original,SmoothStep(0,1,InverseLerp(lip,toe,radius)));
        }

        internal bool WreckCell(Vector3Int cell)=>Exists && cell.y==0 &&
            cell.x*24+12==wreck.x && cell.z*24+12==wreck.z;
    }
}
