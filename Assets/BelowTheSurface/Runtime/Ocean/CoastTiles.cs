using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // Draw the authored surface in visibility-sized pieces. The source mesh
    // stays available separately for the collision cook and the landing tests.
    public sealed class CoastTiles : ScriptableObject
    {
        public Mesh[] parts;

        internal static CoastTiles Load(string model)
        {
            var tiles=Resources.Load<CoastTiles>("Haven/Soundings/"+model);
            if(!tiles || tiles.parts==null || tiles.parts.Length==0)
                throw new System.InvalidOperationException("Missing coast render data for "+model);
            return tiles;
        }
    }
}
