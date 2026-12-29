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
        private GameObject seaBus;
        private readonly AudioSource[] habitats = new AudioSource[2];
        private BoatTestPlayer diver;
        private PlayerVitals vitals;
        private Inventory.FishingProfile listener;
        private AudioLowPassFilter hush;
        private PlayerHealth health;
        private float nextStep, nextCreak, nextCall, nextBreath, nextPulse, nextFlop, lastHealth;
        private bool swimming;
        private float nextStrain, lunarDread, nextAlarm, openSea;
        float hushUntil,waterCut;
        // The caller renews the request each frame. Losing a session cannot leave the beds attenuated.
        internal static void StillWater(float amount)
        {
            if(!active)return;
            active.hushUntil=Time.unscaledTime+.19f;
            active.waterCut=Mathf.Clamp01(amount);
        }
        internal float SeaGain=>Time.unscaledTime<hushUntil?1-.967f*waterCut:1;
        internal static void DampenWater(float amount)
        {
            if (active) active.lunarDread=Mathf.Clamp01(amount);
        }
        internal static float Effects { get; private set; }
        internal static float DialogueBed=1;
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
            // Adding a source to a live object with a Unity filter can trigger playback
            // during AddComponent itself, before playOnAwake can be set. Construct the
            // entire mixer offline and attach the low pass only after configuring its inputs.
            seaBus = new GameObject("Sea ambience");
            seaBus.SetActive(false);
            seaBus.transform.SetParent(transform, false);
            surface = Loop("Swell");
            deep = Loop("Below");
            rigWind = Loop("KestrelWind");
            for (int i = 0; i < habitats.Length; i++)
            {
                habitats[i] = seaBus.AddComponent<AudioSource>();
                habitats[i].playOnAwake = false;
                habitats[i].loop = true;
                habitats[i].volume = 0;
            }
            hush=seaBus.AddComponent<AudioLowPassFilter>();
            hush.enabled=false;
            seaBus.SetActive(true);
            for (int i = 0; i < effects.Length; i++)
            {
                var source = new GameObject("Dive effect").AddComponent<AudioSource>();
                source.transform.SetParent(transform);
                source.playOnAwake = false;
                source.dopplerLevel = 0;
                source.minDistance = 2;
                source.maxDistance = 16;
                source.rolloffMode = AudioRolloffMode.Linear;
                effects[i] = source;
            }
        }

        private AudioSource Loop(string name)
        {
            if (!clips.TryGetValue(name, out var clip) || !clip || clip.samples <= 0 ||
                clip.loadState == AudioDataLoadState.Failed ||
                (clip.loadState == AudioDataLoadState.Unloaded && !clip.LoadAudioData())) return null;
            var source = seaBus.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0;
            source.clip = clip;
            return source;
        }

        private static void FadeLoop(AudioSource source, float gain, float step)
        {
            if (!source || !source.clip || source.clip.loadState != AudioDataLoadState.Loaded) return;
            if (gain > 0 && !source.isPlaying && !AudioListener.pause) source.Play();
            source.volume = Mathf.MoveTowards(source.volume, gain, step);
            if (source.volume == 0 && source.isPlaying) source.Stop();
        }

        // Reuse positional channels. A paddle entering the water is much quieter than a dive.
        internal static void Paddle(Vector3 at, float strength)
        {
            if (strength > .015f) Play("Splash", .18f * Mathf.Clamp01(strength), at);
        }
        internal static void Breaker(Vector3 at, bool on)
        {
            Play(on ? "Click" : "RimTap", .22f, at);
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
            Play(clip,gain,point);
        }

        internal static void Play(AudioClip clip,float gain,Vector3? point=null)
        {
            if (!active || !clip || Effects<=0)return;
            string name=clip.name;
            if (point.HasValue && (!active.diver || (point.Value - active.diver.transform.position).sqrMagnitude > 256)) return;
            if (name == "Flop")
            {
                if (Time.time < active.nextFlop) return;
                active.nextFlop = Time.time + .16f;
            }
            foreach (var source in active.effects)
            {
                if (!source || source.isPlaying) continue;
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
                if (a != null && b != null && a != b && (habitats[1].clip == a.sound || habitats[0].clip == b.sound))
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
                    if (source.clip == band.sound) target = SeaGain * DialogueBed * Effects * openSea * band.volume * (band == a ? 1-t : t) * (1-.88f*lunarDread);
                }
                source.volume = Mathf.MoveTowards(source.volume,target,Time.deltaTime*.36f);
                if (source.volume == 0 && band == null) { source.Stop(); source.clip = null; }
            }
        }

        // The high wire is overhead, not centered on the listener. Keep the
        // wind continuous while moving between ladder, deck and radio room.
        AudioSource rigWind;
        float nextWire, nextRung;
        int lastRung = -1, wireSide = 1;

        internal static float KestrelExposure(Vector3 local, float storm)
        {
            float falloff = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9, 21, local.magnitude));
            bool cabin = local.z > 2 && local.z < 6.8f && Mathf.Abs(local.x) < 3.6f && local.y < 3.4f;
            return falloff * (cabin ? .29f : 1) * Mathf.Lerp(.137f, .31f, storm);
        }

        void MixKestrel(bool sheltered, bool submerged)
        {
            float target = 0;
            bool ladder = false;
            if (diver && diver.enabled && !sheltered && Ocean.OceanRenderer.Active &&
                Ocean.OceanRenderer.Active.vault?.sound is {revision:>0} site && site.derrick != default)
            {
                Vector3 offset = diver.transform.position - site.derrick;
                if (offset.sqrMagnitude < 21 * 21)
                {
                    float now = Time.time;
                    float storm = Ocean.OceanRenderer.Storm;
                    float level = SeaGain * DialogueBed * (1 - .88f*lunarDread);
                    if (!submerged) target = KestrelExposure(offset, storm) * level * Effects;
                    if (!submerged && offset.sqrMagnitude < 13*13 && now >= nextWire)
                    {
                        wireSide = -wireSide;
                        Play("KestrelWire", level * (.37f + .24f*storm),
                            site.derrick + new Vector3(3.6f*wireSide, 3.1f, -2.95f));
                        nextWire = now + Random.Range(9f, 16f) * (1 - .41f*storm);
                    }
                    ladder = Mathf.Abs(Mathf.Abs(offset.x) - 3.6f) < .61f &&
                        offset.z > -8.29f && offset.z < -7.12f && offset.y is > -8.91f and < .29f;
                    if (ladder)
                    {
                        int rung = Mathf.FloorToInt((offset.y + 9f) / .78f);
                        if (lastRung >= 0 && rung != lastRung && now >= nextRung)
                        {
                            Play("ReelSteel", level * (submerged ? .057f : .116f),
                                diver.transform.position + Vector3.up * 1.17f);
                            nextRung = now + .23f;
                        }
                        lastRung = rung;
                    }
                }
            }
            if (!ladder) lastRung = -1;
            FadeLoop(rigWind, target, Time.unscaledDeltaTime * (submerged ? 1.8f : .39f));
        }

        bool inPocket;
        private void Update()
        {
            bool submerged = diver && vitals.HeadUnderwater;
            bool pocket=diver && BelowTheSurface.Ocean.OceanRenderer.Pocket(diver.View.position)>0;
            if(diver && inPocket!=pocket)Play(pocket?"Splash":"Bubbles",.28f);
            inPocket=pocket;
            bool sheltered=pocket || diver && Boats.DivingBell.Sheltered(diver.View.position);
            float shadow=listener ? listener.Blackout ? .93f : listener.VoidWeight : 0;
            if(hush.enabled!=(shadow>.005f))hush.enabled=shadow>.005f;
            if(hush.enabled)hush.cutoffFrequency=Mathf.Lerp(8000,390,Mathf.Sqrt(shadow));
            // The habitat beds are the game's score. Keep positional sounds,
            // regulator and safety cues independent of this fade.
            openSea=submerged ? 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(11,27,vitals.DepthMeters)) : 1;
            MixHabitat(submerged);
            MixKestrel(sheltered, submerged);
            float blend = Time.unscaledDeltaTime * 2;
            FadeLoop(surface, SeaGain * Effects * DialogueBed * (sheltered ? .012f : submerged ? .018f*openSea : .34f), blend);
            float quiet=(listener ? Mathf.Lerp(.4f,.067f,listener.guardianFear) : .4f)*(1-.88f*lunarDread);
            FadeLoop(deep, submerged ? SeaGain * DialogueBed * Effects * quiet * openSea : 0, blend);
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
            if (submerged && !sheltered && (pressure>.04f || vitals.DepthMeters>28) && now>=nextStrain)
            {
                Play("HullStress", Mathf.Lerp(.24f,.64f,pressure));
                nextStrain=now+Mathf.Lerp(Random.Range(12,23),3.6f,pressure);
            }
            if(submerged && listener && listener.OverLimit && now>=nextAlarm)
            {
                Play("CrushAlarm",.37f);
                nextAlarm=now+Mathf.Lerp(1.82f,.98f,listener.Fracture);
            }
            if(!submerged && Ocean.OceanRenderer.Active && Ocean.OceanRenderer.Active.vault?.sound is {revision:>0} bank &&
                bank.derrick!=default && (diver.transform.position-bank.derrick).sqrMagnitude<170)
            {
                if(lastRung<0 && now>=nextStep && diver.MovementAmount>.27f)
                {
                    Play("ReelSteel",.081f);
                    nextStep=now+.46f;
                }
            }
            if (diver.OnDeck && now >= nextCreak)
            {
                Play("Timber", .15f);
                nextCreak = now + Random.Range(7, 17);
            }
            if (submerged && now >= nextBreath)
            {
                float hurry=Mathf.Max(health.Critical?1:0,listener?listener.Panic:0,
                    Mathf.InverseLerp(.65f,.06f,vitals.OxygenNormalized));
                if(vitals.DepthMeters>11 || hurry>.12f)
                    Play("Regulator",Mathf.Lerp(.36f,.66f,hurry));
                else Play("Bubbles",.28f);
                nextBreath=now+Mathf.Lerp(3.82f,1.53f,hurry);
            }
            if (vitals.DepthMeters>14 && vitals.DepthMeters<27 && now>=nextCall)
            {
                Play("Distant", SeaGain*.09f*openSea);
                nextCall=now+Random.Range(17,38);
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
