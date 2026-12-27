using System;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Mono, 32 ms packets. A lost voice frame never holds up game state.
        private const int VoiceRate = 16000;
        private const int Frame = 512;
        internal const int VoiceBytes = 9 + Frame;
        private readonly float[] samples = new float[Frame];
        private readonly byte[] outgoingVoice = new byte[VoiceBytes];
        private AudioClip microphone;
        private string device, voiceHint;
        private int readHead, voiceSequence;
        private float retryAt;

        private void UpdateVoice()
        {
            bool talking = DiveAudio.Chat && Application.isFocused && !panel && !local.Motor.MenuOpen &&
                (steam.Hosting || placed) && Keyboard.current?.xKey.isPressed == true;
            if (!talking || device != DiveAudio.InputDevice && microphone)
            {
                StopCapture();
                if (!talking) return;
            }
            if (!microphone)
            {
                if (Time.unscaledTime < retryAt)
                {
                    voiceHint = "Microphone unavailable · Check Audio settings";
                    return;
                }
                retryAt = Time.unscaledTime + 2;
                device = DiveAudio.InputDevice;
                voiceHint = "Microphone unavailable · Check Audio settings";
                var inputs = Microphone.devices;
                if (inputs.Length == 0 || device != "" && Array.IndexOf(inputs, device) < 0) return;
                microphone = Microphone.Start(device, true, 1, VoiceRate);
                if (!microphone || microphone.channels != 1 || microphone.frequency != VoiceRate)
                {
                    StopCapture();
                    voiceHint = "Select a compatible microphone in Settings";
                    return;
                }
                readHead = 0;
                retryAt = 0;
            }
            if (!Microphone.IsRecording(device))
            {
                StopCapture();
                retryAt = Time.unscaledTime + 1;
                voiceHint = "Microphone disconnected";
                return;
            }
            int head = Microphone.GetPosition(device);
            if (head <= 0) return;
            voiceHint = "Talking · X";
            int ready = (head - readHead + VoiceRate) % VoiceRate;
            if (ready > Frame * 4)
            {
                readHead = (head + VoiceRate - Frame) % VoiceRate;
                ready = Frame;
            }
            while (ready >= Frame)
            {
                if (!microphone.GetData(samples, readHead)) break;
                readHead = (readHead + Frame) % VoiceRate;
                ready -= Frame;
                outgoingVoice[0] = 0xff;
                WriteNumber(outgoingVoice, 5, ++voiceSequence);
                for (int i = 0; i < Frame; i++)
                {
                    outgoingVoice[9+i]=Compress(samples[i]);
                }
                if (steam.Hosting) RelayVoice(1, outgoingVoice);
                else if (socket is SteamDiveChannel channel)
                {
                    int direct = 0;
                    foreach (var link in steam.Links.Values)
                    {
                        if (link.channel is not { Connected:true } || !avatars.TryGetValue(link.id, out var listener) ||
                            Audibility(local, listener, out _) <= 0) continue;
                        if (link.channel.SendVoice(outgoingVoice)) direct |= 1 << link.seat;
                    }
                    // Bits describe recipients already served. The host ignores
                    // the sender field and always derives identity from Steam.
                    WriteNumber(outgoingVoice, 1, direct);
                    channel.SendVoice(outgoingVoice);
                }
            }
        }

        // Eight-bit mu-law at the original 16 kHz, independently decodable after loss.
        internal static byte Compress(float sample)
        {
            int value=132+Mathf.Min(32635,Mathf.RoundToInt(Mathf.Abs(sample)*32124));
            int exponent=7;
            for(int mask=16384; exponent>0 && (value&mask)==0; mask>>=1) exponent--;
            return (byte)((sample<0?128:0)|(exponent<<4)|((value>>(exponent+3))&15));
        }
        internal static float Expand(byte value)
        {
            int pcm=((132+((value&15)<<3))<<((value>>4)&7))-132;
            return (value<128?pcm:-pcm)/32124f;
        }

        private void StopCapture()
        {
            voiceHint = null;
            if (!microphone) return;
            Microphone.End(device);
            Destroy(microphone);
            microphone = null;
        }

        private static void WriteNumber(byte[] packet, int offset, int value)
        {
            for (int i = 0; i < 4; i++) packet[offset + i] = (byte)(value >> (8 * i));
        }

        private static float Audibility(Diver speaker, Diver listener, out bool acrossSurface)
        {
            acrossSurface = speaker.Vitals.HeadUnderwater != listener.Vitals.HeadUnderwater;
            float distance = Vector3.Distance(speaker.Motor.View.position, listener.Motor.View.position);
            float fade = Mathf.InverseLerp(2, acrossSurface ? 8 : 18, distance);
            return (acrossSurface ? .48f : 1f) * (1 - Mathf.SmoothStep(0, 1, fade));
        }

        System.Action<int,byte[]> receiveSpeech;
        void HearDirect(int id, byte[] packet)
        {
            if (avatars.TryGetValue(id, out var speaker)) Hear(speaker, packet);
        }

        private void RelayVoice(int id, byte[] packet)
        {
            if (!peers.TryGetValue(id, out var sender)) return;
            int direct = id == 1 ? 0 : System.BitConverter.ToInt32(packet, 1);
            WriteNumber(packet, 1, id);
            foreach (var pair in peers)
            {
                if (pair.Key == id || Audibility(sender.Diver, pair.Value.Diver, out _) <= 0) continue;
                if (pair.Key == 1) Hear(sender.Diver, packet);
                else if ((direct & (1 << pair.Value.Seat)) == 0 && steam.Guests.TryGetValue(pair.Key, out var guest)) guest.SendVoice(packet);
            }
        }

        private void Hear(Diver speaker, byte[] packet)
        {
            if (!DiveAudio.Chat || DiveAudio.Voice <= 0) return;
            float gain = Audibility(speaker, local, out bool muffled);
            if (gain <= 0) return;
            speaker.Speech ??= new SpeechPlayer(speaker.Motor.View);
            speaker.Speech.Push(packet, gain * DiveAudio.Voice, muffled);
        }

        private sealed class SpeechPlayer
        {
            private readonly AudioSource source;
            private readonly AudioLowPassFilter filter;
            private readonly AudioClip clip;
            private readonly float[] pcm = new float[Frame];
            // Leave silence beyond the playback timeout even when the write cursor wraps.
            private static readonly float[] Silence = new float[Frame * 9];
            private int writeHead, previous;
            private float lastPacket = -10;

            internal SpeechPlayer(Transform eye)
            {
                var obj = new GameObject("Nearby voice");
                obj.transform.SetParent(eye, false);
                source = obj.AddComponent<AudioSource>();
                filter = obj.AddComponent<AudioLowPassFilter>();
                source.spatialBlend = .8f;
                source.minDistance = 20;
                source.maxDistance = 21;
                source.dopplerLevel = 0;
                source.loop = true;
                clip = AudioClip.Create("Voice buffer", VoiceRate, 1, VoiceRate, false);
                source.clip = clip;
            }

            internal void Push(byte[] packet, float gain, bool muffled)
            {
                int sequence = BitConverter.ToInt32(packet, 5);
                float now = Time.unscaledTime;
                if (now - lastPacket < .5f && sequence <= previous) return;
                previous = sequence;
                lastPacket = now;
                source.volume = gain;
                filter.cutoffFrequency = muffled ? 950 : 8000;
                int head = source.timeSamples;
                int lead = (writeHead - head + VoiceRate) % VoiceRate;
                if (!source.isPlaying || lead > Frame * 6 || lead < 80)
                {
                    source.Stop();
                    writeHead = 0;
                }
                for (int i = 0; i < Frame; i++) pcm[i] = Expand(packet[9+i]);
                clip.SetData(pcm, writeHead);
                writeHead = (writeHead + Frame) % VoiceRate;
                clip.SetData(Silence, writeHead);
                if (!source.isPlaying) source.PlayDelayed(.065f);
            }

            internal void Tick()
            {
                if (source && source.isPlaying && (!DiveAudio.Chat || Time.unscaledTime - lastPacket > .23f))
                    source.Stop();
            }

            internal void Release() => UnityEngine.Object.Destroy(clip);
        }

        private void OnDisable()
        {
            CheckpointFleet();
            ClearAttacks();
            EndSignal(false);
            ClearTransmission();
            dialogue.Release();
            ResetPartners();
            ScuttleMarket();
            ReleaseTideVault();
            lanternRun.Release();
            EndTrials();
            ClearGuillemot();
            RetireReserves();
            StopCapture();
            foreach (var peer in peers.Values) peer.Diver.Speech?.Release();
            foreach (var diver in avatars.Values) diver.Speech?.Release();
        }
    }
}
