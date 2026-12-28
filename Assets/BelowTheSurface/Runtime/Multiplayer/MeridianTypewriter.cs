using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // Each viewer samples the same subtitle clock. Never queue a burst of missed
    // keystrokes when joining a screening, resuming a window or seeking ahead.
    internal sealed class MeridianTypewriter
    {
        string line, masked;
        float[] arrivals = new float[128];
        int visible;
        float lastTime, nextTap;
        AudioClip key;

        internal void Reset()
        {
            line = masked = null;
            visible = 0;
            lastTime = nextTap = 0;
        }

        void Begin(string text, float duration)
        {
            Reset();
            line = text;
            if (arrivals.Length < text.Length) arrivals = new float[text.Length];
            float units = 0;
            for (int i = 0; i < text.Length; i++)
            {
                arrivals[i] = units;
                units += text[i] switch
                {
                    '.' or '?' or '!' => 5,
                    ',' or '/' => 3,
                    ' ' => .45f,
                    _ => 1
                };
            }
            // Always leave at least half the cue for reading the complete line.
            float step = Mathf.Min(.050f, duration * .5f / Mathf.Max(1, units));
            for (int i = 0; i < text.Length; i++) arrivals[i] *= step;
        }

        internal string Sample(string text, float elapsed, float duration, bool paused, out bool tap)
        {
            tap = false;
            if (string.IsNullOrEmpty(text)) { Reset(); return text; }
            if (text != line) Begin(text, duration);
            int count = visible;
            while (count > 0 && arrivals[count - 1] > elapsed) count--;
            bool letter = false;
            while (count < text.Length && arrivals[count] <= elapsed)
                letter |= char.IsLetterOrDigit(text[count++]);

            if (!paused && letter && elapsed >= nextTap && elapsed - lastTime < .14f)
            {
                tap = true;
                nextTap = elapsed + .068f;
            }
            lastTime = elapsed;
            if (count != visible || masked == null)
            {
                visible = count;
                // Keep the hidden suffix in the layout so centered lines never
                // slide sideways or change their wrapping as letters appear.
                masked = count == text.Length ? text :
                    text.Insert(count, "<color=#00000000>") + "</color>";
            }
            return masked;
        }

        internal string Reveal(string text, float elapsed, float duration, bool paused, bool voiced)
        {
            string result = Sample(text, elapsed, duration, paused, out bool tap);
            if (tap && DiveAudio.Effects > 0)
            {
                if (!key) key = Resources.Load<AudioClip>("LastSignal/Frequency/KeyTap");
                DiveAudio.Play(key, (voiced ? .12f : .29f) * DiveAudio.DialogueBed);
            }
            return result;
        }
    }
}
