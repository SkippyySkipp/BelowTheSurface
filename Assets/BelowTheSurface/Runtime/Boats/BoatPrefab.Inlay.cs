using UnityEngine;

namespace BelowTheSurface.Boats
{
    public sealed partial class BoatPrefab
    {
        int inlay;
        // ArtSource/Haven/harbor.py dress() remaps the five hulls onto Tidefin trim chips.
        static readonly int[] CollectorChips={4,-1,6,5,3};
        // One shared plate per engraving. No per-hull textures or material clones.
        internal static void Stamp(MaterialPropertyBlock block,int id,int tier,int collector=0)
        {
            if(!FleetPaint.Valid(id))
            {
                block.SetVector("_Register",Vector4.zero);
                return;
            }
            var map=Resources.Load<Texture2D>("Fleet/Inlay/Plate"+FleetPaint.Plate(id).ToString("00"));
            if(!map){block.SetVector("_Register",Vector4.zero);return;}
            float period=collector>0?1.62f:tier==1?.68f:tier==2?.72f:Mathf.Lerp(.9f,1.42f,(tier-3)/15f);
            float offset=collector>0?.34f:tier==1?.269f:tier==2?.34f:.088f;
            block.SetVector("_Register",new Vector4(1/period,offset,collector,collector==0?tier:CollectorChips[collector-1]));
            block.SetTexture("_Inlay",map);
            block.SetColor("_HullInk",FleetPaint.Ink(id,0));
            block.SetColor("_StripeInk",FleetPaint.Ink(id,1));
            block.SetColor("_FoilInk",FleetPaint.Ink(id,2));
        }

        void RefreshFinish()
        {
            if(HeadlessHull || !PrepareHull())return;
            if(HasWorkDeck)
            {
                if(livery==null)return;
                livery.SetColor("_Paint",HullFinish);
            }
            else livery=inlay>0?new MaterialPropertyBlock():null;
            if(livery!=null)Stamp(livery,inlay,HullTier);
            foreach(var part in hullParts)
                if(part.filter)part.filter.GetComponent<MeshRenderer>().SetPropertyBlock(livery);
        }
    }
}
