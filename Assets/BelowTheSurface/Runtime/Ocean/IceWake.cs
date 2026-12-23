using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // The expedition boats travel along +Z. Record where and when each stern
    // crossed every half metre, independent of the camera and ocean grid.
    internal sealed class IceWake : System.IDisposable
    {
        internal const int Seats = 6, Samples = 1024;
        const int PerMetre = 2;
        readonly Vector4[] crossings = new Vector4[Seats * Samples];
        readonly Vector4[] hulls = new Vector4[Seats]; // x, half beam, stern Z, bow Z
        readonly object[] owners = new object[Seats];
        readonly float[] lastTimes = new float[Seats];
        readonly Texture2D history = new(Samples, Seats, TextureFormat.RGBAFloat, false, true)
        {
            name = "Winter stern crossings", filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat
        };
        bool dirty = true;

        // No wake on spawn, hull replacement or a correction across the map.
        // Wave motion only affects height and pitch, never the crossing time.
        internal void Track(int slot, object owner, Vector4 hull, float now)
        {
            Vector4 previous = hulls[slot];
            float start = lastTimes[slot];
            float dt = now - start;
            hulls[slot] = hull;
            lastTimes[slot] = now;
            if (owners[slot] != owner || dt < -.1f)
            {
                if (owners[slot] != null)
                {
                    System.Array.Clear(crossings, slot * Samples, Samples);
                    dirty = true;
                }
                owners[slot] = owner;
                return;
            }
            if (owner == null || dt <= 0 || dt > 2 || hull.z <= previous.z) return;
            float distance = hull.z - previous.z;
            if (distance > 1 + 14 * dt || Mathf.Abs(hull.x - previous.x) > 1 ||
                Mathf.Abs((hull.w - hull.z) - (previous.w - previous.z)) > .01f) return;

            // Fill every crossed cell even on slow frames. A world cell ID
            // prevents a wrapped texture address opening ice farther ahead.
            int first = Mathf.FloorToInt(previous.z * PerMetre);
            int end = Mathf.FloorToInt(hull.z * PerMetre);
            for (int cell = first; cell < end; cell++)
            {
                float t = ((cell + 1) / (float)PerMetre - previous.z) / distance;
                crossings[slot * Samples + (cell & (Samples - 1))] =
                    new Vector4(Mathf.Lerp(previous.x, hull.x, t), previous.y, cell, start + t * dt);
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
            props.SetVector("_IceTiming", new Vector4(PerMetre, Samples - 1, 1 / Mathf.Clamp(freezeSeconds, 5, 45), Samples / PerMetre));
        }

        public void Dispose() => Object.Destroy(history);
    }
}
