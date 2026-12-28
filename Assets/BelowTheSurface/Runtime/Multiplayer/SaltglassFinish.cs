using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface
{
    // A gallery frame previously compiled every marine surface, including
    // airships and the pressure chamber. Keep one shared material per family.
    // The signed numeric finish still lives in the renderer property block.
    internal static class SaltglassFinish
    {
        static readonly string[] Keywords={null,"BTS_CASTINGS","BTS_NATURAL","BTS_VISTAS"};
        static readonly Material[] skins=new Material[Keywords.Length];
        static readonly List<Material> slots=new(4);
        static readonly int petrel=Shader.PropertyToID("_Petrel");
        internal static int Family(float finish)=>finish switch
        {
            57=>0,              // Lodge joinery in Saltglass.shader
            56=>2,              // Tidal bank shares the shoal shading
            >=39=>3, >=27=>2, >=16=>1, _=>0
        };
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Release();
            Application.quitting-=Release;
            Application.quitting+=Release;
        }
        static void Release()
        {
            slots.Clear();
            for(int i=1;i<skins.Length;i++)
            {
                if(skins[i])Object.Destroy(skins[i]);
                skins[i]=null;
            }
            skins[0]=null;
        }
        internal static Material Surface(int family)
        {
            if(!skins[0])skins[0]=Resources.Load<Material>("Haven/Saltglass");
            if(!skins[0] || family==0)return skins[0];
            if(!skins[family])
            {
                var material=new Material(skins[0]){name=skins[0].name,hideFlags=HideFlags.HideAndDontSave};
                material.EnableKeyword(Keywords[family]);
                skins[family]=material;
            }
            return skins[family];
        }

        internal static void Apply(Renderer renderer,MaterialPropertyBlock props)
        {
            var material=Surface(Family(props.GetVector(petrel).w));
            if(material)
            {
                // Mixed stone and brass renderers retain the seabed material
                // on their rock slots, even when a phase retints the whole rig.
                renderer.GetSharedMaterials(slots);
                bool update=false;
                for(int i=0;i<slots.Count;i++)
                {
                    var slot=slots[i];
                    if(!slot || slot==material || slot.shader!=material.shader)continue;
                    slots[i]=material;
                    update=true;
                }
                if(update)renderer.SetSharedMaterials(slots);
                slots.Clear();
            }
            renderer.SetPropertyBlock(props);
        }
    }
}
