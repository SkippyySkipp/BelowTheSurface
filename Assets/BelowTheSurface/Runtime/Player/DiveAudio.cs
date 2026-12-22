using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Player
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal sealed partial class DiveAudio : MonoBehaviour
    {
        private static DiveAudio active;
        private readonly Dictionary<string, AudioClip> clips = new();
        private readonly AudioSource[] effects = new AudioSource[12];
        private AudioSource surface, deep;
        private readonly AudioSource[] habitats = new AudioSource[2];
        private BoatTestPlayer diver;
        private PlayerVitals vitals;
        private Inventory.FishingProfile listener;
        private AudioLowPassFilter hush;
        private PlayerHealth health;
        private float nextStep, nextCreak, nextCall, nextBreath, nextPulse, nextFlop, lastHealth;
        private bool swimming;
        private float nextStrain;
        internal static float Effects { get; private set; }
        internal static float Voice { get; private set; }
        internal static bool Chat { get; private set; }
        internal static string InputDevice { get; private set; }

        internal static void Save(float master, float effects, float voice, bool chat, string input)
        {
            AudioListener.volume = master;
            Effects = effects;
            Voice = voice;
            Chat = chat;
            InputDevice = input;
            PlayerPrefs.SetFloat("BTS.Master", master);
            PlayerPrefs.SetFloat("BTS.Effects", effects);
            PlayerPrefs.SetFloat("BTS.Voice", voice);
            PlayerPrefs.SetInt("BTS.Chat", chat ? 1 : 0);
            PlayerPrefs.SetString("BTS.Input", input);
        }

        private void Awake()
        {
            active = this;
            AudioListener.volume = PlayerPrefs.GetFloat("BTS.Master", .85f);
            Effects = PlayerPrefs.GetFloat("BTS.Effects", .8f);
            Voice = PlayerPrefs.GetFloat("BTS.Voice", .85f);
            Chat = PlayerPrefs.GetInt("BTS.Chat", 1) == 1;
            InputDevice = PlayerPrefs.GetString("BTS.Input", "");
            foreach (var clip in Resources.LoadAll<AudioClip>("DiveSounds")) clips[clip.name] = clip;
            surface = Loop("Swell");
            hush=gameObject.AddComponent<AudioLowPassFilter>();
            hush.enabled=false;
            deep = Loop("Below");
            for (int i = 0; i < habitats.Length; i++)
            {
                habitats[i] = gameObject.AddComponent<AudioSource>();
                habitats[i].loop = true;
                habitats[i].volume = 0;
            }
            for (int i = 0; i < effects.Length; i++)
            {
                var source = new GameObject("Dive effect").AddComponent<AudioSource>();
                source.transform.SetParent(transform);
                source.dopplerLevel = 0;
                source.minDistance = 2;
                source.maxDistance = 16;
                source.rolloffMode = AudioRolloffMode.Linear;
                effects[i] = source;
            }
        }

        private AudioSource Loop(string name)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.volume = 0;
            if (clips.TryGetValue(name, out var clip))
            {
                source.clip = clip;
                source.Play();
            }
            return source;
        }

        internal static void Follow(BoatTestPlayer player)
        {
            if (!active) return;
            active.diver = player;
            active.listener=player.GetComponent<Inventory.FishingProfile>();
            active.vitals = player.GetComponent<PlayerVitals>();
            active.health = player.GetComponent<PlayerHealth>();
            active.lastHealth = active.health.CurrentHealth;
            active.nextCall = Time.time + 12;
            active.swimming = false;
        }

        internal static void Play(string name, float gain, Vector3? point = null)
        {
            if (!active || Effects <= 0 || !active.clips.TryGetValue(name, out var clip)) return;
            if (point.HasValue && (!active.diver || (point.Value - active.diver.transform.position).sqrMagnitude > 256)) return;
            if (name == "Flop")
            {
                if (Time.time < active.nextFlop) return;
                active.nextFlop = Time.time + .16f;
            }
            foreach (var source in active.effects)
            {
                if (source.isPlaying) continue;
                source.spatialBlend = point.HasValue ? 1 : 0;
                if (point.HasValue) source.transform.position = point.Value;
                source.pitch = Random.Range(.88f, 1.12f);
                source.volume = gain * Effects * (active.listener ? 1-.66f*active.listener.VoidWeight : 1);
                source.clip = clip;
                source.Play();
                break;
            }
        }

        private void MixHabitat(bool submerged)
        {
            var ocean = Ocean.OceanRenderer.Active;
            Ocean.BiomeCatalog.Biome a = null, b = null;
            float t = 0;
            if (submerged && ocean && ocean.HasFloor)
                t = ocean.Biomes.Blend(ocean.Settings.waterLevel-diver.transform.position.y,out a,out b);
            for (int i = 0; i < habitats.Length; i++)
            {
                var source = habitats[i];
                var band = i == 0 ? a : b;
                // Retain the current clip when the blend crosses a boundary.
                if (a != null && a != b && (habitats[1].clip == a.sound || habitats[0].clip == b.sound))
                    band = i == 0 ? b : a;
                if (a == b && a != null && i != (habitats[1].clip == a.sound ? 1 : 0)) band = null;
                float target = 0;
                if (band != null && band.sound)
                {
                    if (source.clip != band.sound && source.volume == 0)
                    {
                        source.clip = band.sound;
                        source.Play();
                    }
                    if (source.clip == band.sound) target = Effects * band.volume * (band == a ? 1-t : t);
                }
                source.volume = Mathf.MoveTowards(source.volume,target,Time.deltaTime*.36f);
                if (source.volume == 0 && band == null) { source.Stop(); source.clip = null; }
            }
        }

        private void Update()
        {
            bool submerged = diver && vitals.HeadUnderwater;
            bool sheltered=diver && Boats.DivingBell.Sheltered(diver.View.position);
            float shadow=listener ? listener.Blackout ? .93f : listener.VoidWeight : 0;
            if(hush.enabled!=(shadow>.005f))hush.enabled=shadow>.005f;
            if(hush.enabled)hush.cutoffFrequency=Mathf.Lerp(8000,390,Mathf.Sqrt(shadow));
            MixHabitat(submerged);
            float blend = Time.unscaledDeltaTime * 2;
            surface.volume = Mathf.MoveTowards(surface.volume, Effects * (sheltered ? .012f : submerged ? .018f : .34f), blend);
            deep.volume = Mathf.MoveTowards(deep.volume, submerged ? Effects * .4f : 0, blend);
            if (!diver || !diver.enabled) return;
            float now = Time.time;
            if (swimming != diver.IsSwimming)
            {
                swimming = diver.IsSwimming;
                if(!sheltered) Play("Splash", .53f);
            }
            if (diver.OnDeck && diver.MovementAmount > .15f && now >= nextStep)
            {
                Play("Step", .47f);
                nextStep = now + .41f;
            }
            float pressure = diver.SuitStress;
            if (submerged && pressure > .04f && now >= nextStrain)
            {
                Play("Strain", pressure * diver.GetComponent<Inventory.FishingProfile>().Catalog.creakGain);
                nextStrain = now + Mathf.Lerp(5, 1.65f, pressure);
            }
            if (diver.OnDeck && now >= nextCreak)
            {
                Play("Timber", .15f);
                nextCreak = now + Random.Range(7, 17);
            }
            if (submerged && now >= nextBreath)
            {
                Play("Bubbles", health.Critical ? .51f : .28f);
                nextBreath = now + (health.Critical ? 1.75f : 3.8f);
            }
            if (vitals.DepthMeters > 14 && now >= nextCall)
            {
                Play("Distant", Mathf.Lerp(.08f, .24f, vitals.DepthMeters / 80));
                nextCall = now + Random.Range(17, 38);
            }
            if ((health.Critical || health.CurrentHealth < lastHealth || submerged && (vitals.OxygenNormalized < .2f || pressure > .8f)) && now >= nextPulse)
            {
                Play("Pulse", .46f);
                nextPulse = now + 1.1f;
            }
            lastHealth = health.CurrentHealth;
        }
    }
}
