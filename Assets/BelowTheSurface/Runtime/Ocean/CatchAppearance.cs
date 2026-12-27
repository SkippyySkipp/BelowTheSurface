using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // Wild fish follow the ocean globals. A catch overrides them on its own renderers
    // so two copies of the same shared skin can have different weather at once.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal static partial class CatchAppearance
    {
        private static readonly int Veins = Shader.PropertyToID("_StormVeins");
        private static readonly int Weather = Shader.PropertyToID("_PelagicWeather");
        private static MaterialPropertyBlock skin;

        internal static void Apply(Transform model, ushort appearance, bool firstPerson = false)
        {
            GameObject ice = null;
            Apply(model, appearance, firstPerson, ref ice);
        }

        internal static void Apply(Transform model, ushort appearance, bool firstPerson, ref GameObject ice)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            bool frozen = (appearance & FishCatch.IceFlag) != 0;
            bool lunar = (appearance & FishCatch.MoonFlag) != 0;
            int tint = (appearance >> 4) & 15;
            Color veins = Color.clear;
            if ((appearance & (FishCatch.StormFlag | FishCatch.ElectricFlag)) != 0)
                veins = tint is >= 1 and <= 5 ? OceanRenderer.ColorForFront(tint - 1) : new Color(.12f,.51f,1f);
            var weather = new Vector4(frozen ? 1 : 0, 0, 0, lunar ? 1 : 0);
            skin ??= new MaterialPropertyBlock();
            using var list = UnityEngine.Pool.ListPool<Renderer>.Get(out var meshes);
            model.GetComponentsInChildren(true, meshes);
            foreach (var renderer in meshes)
            {
                if (ice && renderer.gameObject == ice) continue;
                renderer.GetPropertyBlock(skin);
                skin.SetFloat("_Specimen", appearance >> 8);
                skin.SetVector(Veins, veins);
                skin.SetVector(Weather, weather);
                renderer.SetPropertyBlock(skin);
            }
            ReefIce.Display(model, ref ice, frozen, firstPerson);
        }
    }
}
