using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Boats
{
    // The hull paints its own weather. Small working parts use a second, translucent
    // pass so their original materials, animated pivots and lamp switches stay intact.
    internal sealed class DeckPrecipitation
    {
        readonly List<MeshFilter> fittings = new(), lamps = new();
        readonly System.Random random = new();
        Material glaze, spray;
        ParticleSystem splashes;
        float pending;

        internal void BindLamps(Transform rig)
        {
            rig.GetComponentsInChildren(false, lamps);
        }

        internal void BindTackle(params Transform[] parts)
        {
            fittings.Clear();
            foreach (var part in parts)
                if (part) fittings.AddRange(part.GetComponentsInChildren<MeshFilter>());
        }

        internal void Tick(BoatPrefab boat, Vector3 eye, bool near)
        {
            var sea = OceanRenderer.Active;
            if (!near || !sea) return;
            var weather = sea.DeckWeather;
            if (weather.x + weather.y <= 0) return;
            var hull = boat.transform;
            if(sea.RailIce>0)sea.DrawRailIce(boat.HullTier,hull.localToWorldMatrix);
            if (!glaze) glaze = new Material(Resources.Load<Shader>("DeckGlaze"));
            glaze.SetMatrix("_WorldToBoat", hull.worldToLocalMatrix);
            Draw(fittings, weather.w);
            Draw(lamps, weather.w);
            if (weather.z <= .01f || eye.y < weather.w - .2f) return;
            var local = hull.InverseTransformPoint(eye);
            float beam = boat.HasWorkDeck ? boat.HalfBeam : .88f;
            float bow = boat.HasWorkDeck ? boat.BowLength : 2.9f;
            float stern = boat.HasWorkDeck ? boat.SternLength : 2.7f;
            // Limit impacts to exposed surfaces near the viewer, even on the largest ships.
            float left = Mathf.Max(-beam,local.x-6), right = Mathf.Min(beam,local.x+6);
            float back = Mathf.Max(-stern,local.z-6), front = Mathf.Min(bow,local.z+6);
            if (left >= right || back >= front || local.y > 12) return;
            float rate = Mathf.Min(OceanRenderer.SceneryQuality == 0 ? 20 : 55, (right-left)*(front-back)*3);
            pending = Mathf.Min(5, pending + Time.deltaTime*rate*weather.z);
            while (pending >= 1)
            {
                pending--;
                var top = hull.TransformPoint(Range(left,right),4,Range(back,front));
                if (!Physics.Raycast(top,-hull.up,out var hit,6*hull.lossyScale.y,
                    BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore) ||
                    !hit.transform.IsChildOf(hull) || Vector3.Dot(hit.normal,hull.up)<.65f) continue;
                var point = hull.InverseTransformPoint(hit.point);
                if (point.y < 0) continue;
                if (!splashes) BuildSpray(hull);
                Impact(point);
            }
        }

        void Draw(List<MeshFilter> parts, float level)
        {
            foreach (var part in parts)
            {
                if (!part || !part.gameObject.activeInHierarchy || !part.sharedMesh) continue;
                var mesh = part.sharedMesh;
                var t = part.transform;
                if (t.position.y + 1 < level) continue;
                var options = new RenderParams(glaze) { layer = part.gameObject.layer,
                    shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
                for (int i=0; i<mesh.subMeshCount; i++)
                    Graphics.RenderMesh(options, mesh, i, t.localToWorldMatrix);
            }
        }

        float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());

        void BuildSpray(Transform hull)
        {
            splashes = new GameObject("Rain on deck").AddComponent<ParticleSystem>();
            splashes.transform.SetParent(hull,false);
            splashes.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = splashes.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 80;
            main.gravityModifier = 1;
            main.startColor = new Color(.77f,.93f,1,.86f);
            var emission = splashes.emission;
            emission.enabled = false;
            var shape = splashes.shape;
            shape.enabled = false;
            var streaks = splashes.GetComponent<ParticleSystemRenderer>();
            spray = new Material(Resources.Load<Shader>("GreenGale"));
            spray.SetFloat("_GaleStrength",2.2f);
            streaks.sharedMaterial = spray;
            streaks.shadowCastingMode = ShadowCastingMode.Off;
            streaks.renderMode = ParticleSystemRenderMode.Stretch;
            streaks.lengthScale = 1.5f;
            streaks.velocityScale = .012f;
            splashes.Play();
        }

        // Short ballistic fans stay in the moving boat's local space.
        void Impact(Vector3 point)
        {
            float angle = Range(0,Mathf.PI*2);
            for (int i=0; i<4; i++, angle+=1.57f)
            {
                float rise = Range(.74f,1.36f), spread = Range(.18f,.61f);
                var drop = new ParticleSystem.EmitParams {
                    position=point+Vector3.up*.012f, startSize=Range(.017f,.036f),
                    velocity=new Vector3(Mathf.Cos(angle)*spread,rise,Mathf.Sin(angle)*spread),
                    startLifetime=rise*.19f
                };
                splashes.Emit(drop,1);
            }
        }

        internal void Dispose()
        {
            if (splashes) Object.Destroy(splashes.gameObject);
            if (spray) Object.Destroy(spray);
            if (glaze) Object.Destroy(glaze);
        }
    }
}
