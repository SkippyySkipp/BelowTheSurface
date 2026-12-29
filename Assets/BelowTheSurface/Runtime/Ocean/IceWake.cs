using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // Record crossings along the dominant world axis of each movement.
    // The second bank handles east/west legs without rotating older trails.
    internal sealed class IceWake : System.IDisposable
    {
        internal const int Seats = 6, Samples = 1024;
        const int PerMetre = 2;
        readonly Vector4[] crossings = new Vector4[2 * Seats * Samples];
        readonly Vector4[] hulls = new Vector4[Seats]; // x, half beam, unrotated stern and bow Z
        readonly Vector4[] poses = new Vector4[Seats]; // pivot xz, unit heading xz
        readonly Vector4[] lastMarks = new Vector4[Seats];
        internal readonly SurfaceImprints imprints = new();
        readonly object[] owners = new object[Seats];
        readonly float[] lastTimes = new float[Seats];
        readonly Texture2D history = new(Samples, 2 * Seats, TextureFormat.RGBAFloat, false, true)
        {
            name = "Winter stern crossings", filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat
        };
        bool dirty = true;

        // No wake on spawn, hull replacement or a correction across the map.
        // Wave motion only affects height and pitch, never the crossing time.
        internal void Track(int slot, object owner, Vector4 hull, float now, Vector2 direction=default, float stern=0)
        {
            Vector4 previous = hulls[slot];
            Vector4 last = poses[slot];
            direction = direction.sqrMagnitude > .01f ? direction.normalized : Vector2.up;
            Vector2 origin = new(hull.x, hull.z + stern);
            poses[slot] = new Vector4(origin.x, origin.y, direction.x, direction.y);
            float start = lastTimes[slot];
            float dt = now - start;
            hulls[slot] = hull;
            lastTimes[slot] = now;
            if (owners[slot] != owner || dt < -.1f)
            {
                if (owners[slot] != null)
                {
                    System.Array.Clear(crossings, slot * Samples, Samples);
                    System.Array.Clear(crossings, (slot + Seats) * Samples, Samples);
                    dirty = true;
                }
                lastMarks[slot] = new Vector4(now-46,now-46,0,0);
                owners[slot] = owner;
                return;
            }
            if (owner == null || dt <= 0 || dt > 2) return;
            Vector2 prior = new(last.x, last.y);
            Vector2 motion = origin - prior;
            float span = hull.w - hull.z;
            if (motion.magnitude > 1 + 14 * dt || Mathf.Abs(span - (previous.w - previous.z)) > .01f) return;
            float offset = Vector2.Dot(direction, motion) < 0 ? span - stern : -stern;
            Vector2 a = prior + new Vector2(last.z, last.w) * offset, b = origin + direction * offset;
            float travelled = (b-a).magnitude;
            if (travelled > 1 + 30 * dt) return;
            bool lateral = Mathf.Abs(b.x-a.x) > Mathf.Abs(b.y-a.y);
            if (lateral) { a = new Vector2(a.y, a.x); b = new Vector2(b.y, b.x); }
            float distance = b.y - a.y;
            if (Mathf.Abs(distance) < .0001f) return;
            int lane = lateral ? slot + Seats : slot;

            // Fill every crossed cell even on slow frames. A world cell ID
            // prevents a wrapped texture address opening ice farther ahead.
            int first = Mathf.FloorToInt(a.y * PerMetre);
            int end = Mathf.FloorToInt(b.y * PerMetre);
            for (int cell = Mathf.Min(first,end); cell < Mathf.Max(first,end); cell++)
            {
                float edge = distance > 0 ? cell + 1 : cell;
                float t = (edge / PerMetre - a.y) / distance;
                crossings[lane * Samples + (cell & (Samples - 1))] =
                    new Vector4(Mathf.Lerp(a.x,b.x,t), previous.y * travelled / Mathf.Abs(distance), cell, start + t * dt);
                lastMarks[slot][lateral ? 1 : 0] = now;
                dirty = true;
            }
        }

        internal void Bind(MaterialPropertyBlock props, float freezeSeconds)
        {
            if (dirty)
            {
                history.SetPixelData(crossings, 0);
                history.Apply(false, false);
                dirty = false;
            }
            props.SetTexture("_IceCrossings", history);
            props.SetVectorArray("_IceHulls", hulls);
            props.SetVectorArray("_IcePoses", poses);
            props.SetVectorArray("_IceLatest", lastMarks);
            props.SetVector("_IceTiming", new Vector4(PerMetre, Samples - 1, 1 / Mathf.Clamp(freezeSeconds, 5, 45), Samples / PerMetre));
        }

        public void Dispose()
        {
            Object.Destroy(history);
            imprints.Dispose();
        }
    }
}
