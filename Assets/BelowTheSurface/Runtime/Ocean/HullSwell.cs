using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // Smooth the water response only. Forward thrust, winch timing, deliberate
    // impacts and sink animations do not enter this filter.
    internal struct HullSwell
    {
        float velocity;
        Vector3 tiltRate;

        internal void Follow(ref float height, ref Vector3 up, float target, Vector3 normal,
            float seconds, float maxTilt, float dt)
        {
            if (dt <= 0) return;
            var limited = Vector3.RotateTowards(Vector3.up, normal.normalized, maxTilt * Mathf.Deg2Rad, 0);
            height = Mathf.SmoothDamp(height, target, ref velocity, seconds, 2.2f, dt);
            up = Vector3.SmoothDamp(up, limited, ref tiltRate, seconds * 1.24f, .31f, dt).normalized;
        }
    }
}
