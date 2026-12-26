using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowstar
{
    /// <summary>
    /// Plays recorded sounds by name, picking a random take. The names are the files in Assets/Audio without their number:
    /// Step, Pop, Thud, Wood, Metal, Slam, Spring, Servo, Bell, Paper, Click, Hover, Switch, Ice, Burst, Rattle, Gong, Fire, Wind.
    /// Also has Chime and Fanfare, and the music, which are synthesised at start. The tune is the traditional "Deck the Halls".
    /// </summary>
    public class Sound : MonoBehaviour
    {
        const int Rate = 44100, Voices = 20;

        static Sound current;

        readonly Dictionary<string, List<AudioClip>> takes = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, float> last = new Dictionary<string, float>();
        readonly AudioSource[] voices = new AudioSource[Voices];
        AudioSource music, rolling, wind, fire;
        int next;
        float volume = 1;

        public void Build(AudioClip[] clips)
        {
            current = this;
            foreach (AudioClip c in clips) Add(c.name.Split('_')[0], c);
            Add("Chime", Clip("Chime", 1.6f, t => Bell(t, 659.3f) + Bell(t - 0.09f, 830.6f) + Bell(t - 0.18f, 987.8f) + Bell(t - 0.27f, 1318.5f)));
            float[] scale = { 523.3f, 659.3f, 784f, 1046.5f, 1318.5f, 1568f, 2093f };
            Add("Fanfare", Clip("Fanfare", 4, t => { float s = 0; for (int i = 0; i < scale.Length; i++) s += Bell(t - i * 0.16f, scale[i]) * 0.8f; return s; }));
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = new GameObject("Voice").AddComponent<AudioSource>();
                voices[i].transform.SetParent(transform);
                voices[i].playOnAwake = false;
                voices[i].rolloffMode = AudioRolloffMode.Logarithmic;
                voices[i].dopplerLevel = 0;
            }
            music = Source(true);
            rolling = Source(true);
            wind = Source(true);
            music.clip = Music();
            music.Play();
            wind.clip = takes["Wind"][0];
            wind.Play();
            fire = new GameObject("Fire").AddComponent<AudioSource>();
            fire.transform.SetParent(transform);
            fire.clip = takes["Fire"][0];
            fire.loop = true;
            fire.spatialBlend = 1;
            fire.dopplerLevel = 0;
            fire.maxDistance = 400;
            fire.Play();
            // Seamless loop: every partial has a whole number of cycles in two seconds.
            var steps = new float[Rate * 2];
            var noise = new System.Random(1);
            float low = 0;
            for (int i = 0; i < steps.Length; i++)
            {
                low = Mathf.Lerp(low, Noise(noise), 0.06f);
                float t = i / (float)Rate, edge = Mathf.Min(1, Mathf.Min(t, 2 - t) * 20);
                steps[i] = low * (0.7f + 0.3f * Mathf.Sin(2 * Mathf.PI * 5 * t)) * edge * 1.6f;
            }
            rolling.clip = Make("Rolling", steps);
            rolling.volume = 0;
            rolling.Play();
        }

        void Add(string name, AudioClip clip)
        {
            if (!takes.ContainsKey(name)) takes[name] = new List<AudioClip>();
            takes[name].Add(clip);
        }

        public void SetVolumes(float musicVolume, float soundVolume)
        {
            music.volume = musicVolume * 0.4f;
            volume = soundVolume;
        }

        /// <summary>Loops that follow the ball and the height of the ears.</summary>
        public void Tick(float speedShare, float diameter, float earHeight)
        {
            float dt = Time.unscaledDeltaTime;
            rolling.volume = Mathf.MoveTowards(rolling.volume, speedShare * 0.35f * volume, dt * 2);
            rolling.pitch = Mathf.Clamp(1.5f / Mathf.Pow(Mathf.Max(diameter, 0.4f), 0.3f), 0.45f, 2);
            wind.volume = Mathf.MoveTowards(wind.volume, (0.16f + Mathf.Clamp01(earHeight / 40) * 0.4f) * volume, dt);
        }

        /// <summary>The one crackling loop sits at the fire that matters most to the listener.</summary>
        public static void Fire(Vector3 at, float size)
        {
            current.fire.transform.position = at;
            current.fire.minDistance = size;
            current.fire.volume = 0.7f * current.volume;
        }

        /// <summary>A sound in the player's head or hands. The same name is not started twice within the pause.</summary>
        public static void Play(string name, float loudness = 1, float pitch = 1, float pause = 0.03f) { current.Begin(name, loudness, pitch, pause, null, 0); }

        /// <summary>A sound somewhere in the world. Size is the distance in metres at which it is still at full volume.</summary>
        public static void PlayAt(string name, Vector3 at, float loudness = 1, float pitch = 1, float size = 3, float pause = 0.03f) { current.Begin(name, loudness, pitch, pause, at, size); }

        void Begin(string name, float loudness, float pitch, float pause, Vector3? at, float size)
        {
            float before;
            if (last.TryGetValue(name, out before) && Time.unscaledTime - before < pause) return;
            last[name] = Time.unscaledTime;
            List<AudioClip> list = takes[name];
            AudioSource s = voices[next];
            next = (next + 1) % Voices;
            s.clip = list[UnityEngine.Random.Range(0, list.Count)];
            s.volume = loudness * volume;
            s.pitch = pitch * UnityEngine.Random.Range(0.94f, 1.06f);
            s.spatialBlend = at.HasValue ? 1 : 0;
            s.minDistance = Mathf.Max(0.5f, size);
            s.maxDistance = 400;
            if (at.HasValue) s.transform.position = at.Value;
            s.Play();
        }

        AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0;
            return s;
        }

        static float Noise(System.Random r) { return (float)r.NextDouble() * 2 - 1; }

        static float Bell(float t, float hz)
        {
            if (t < 0) return 0;
            float w = 2 * Mathf.PI * hz * t;
            return (Mathf.Sin(w) + 0.35f * Mathf.Sin(w * 2.76f) * Mathf.Exp(-t * 6) + 0.2f * Mathf.Sin(w * 2)) * Mathf.Exp(-t * 3.6f) * Mathf.Min(1, t * 400) * 0.24f;
        }

        static AudioClip Clip(string label, float seconds, Func<float, float> wave)
        {
            var data = new float[(int)(Rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                // Short fade at the end, so nothing clicks.
                data[i] = Mathf.Clamp(wave(t), -1, 1) * Mathf.Min(1, (seconds - t) * 60);
            }
            return Make(label, data);
        }

        static AudioClip Make(string label, float[] data)
        {
            AudioClip clip = AudioClip.Create(label, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Music()
        {
            // Pairs of semitones above C5 and length in beats.
            float[] a = { 7, 1.5f, 5, .5f, 4, 1, 2, 1, 0, 1, 2, 1, 4, 1, 0, 1, 2, .5f, 4, .5f, 5, .5f, 2, .5f, 4, 1.5f, 2, .5f, 0, 1, -1, 1, 0, 2 };
            float[] b = { 2, 1.5f, 4, .5f, 5, 1, 2, 1, 4, 1.5f, 5, .5f, 7, 1, 2, 1, 4, .5f, 6, .5f, 7, 1, 9, .5f, 11, .5f, 12, 1, 11, 1, 9, 1, 7, 2 };
            float[] c = { 7, 1.5f, 5, .5f, 4, 1, 2, 1, 0, 1, 2, 1, 4, 1, 0, 1, 9, .5f, 9, .5f, 9, .5f, 9, .5f, 7, 1.5f, 5, .5f, 4, 1, 2, 1, 0, 2 };
            float[][] phrases = { a, a, b, c };
            // One root per two beats, eight per phrase, as semitones above C3.
            int[][] roots = { new[] { 0, 0, 0, 0, 7, 0, 7, 0 }, new[] { 0, 0, 0, 0, 7, 0, 7, 0 }, new[] { 7, 7, 0, 7, 0, 2, 2, 7 }, new[] { 0, 0, 0, 0, 5, 0, 7, 0 } };
            const float beat = 60f / 92;
            var data = new float[(int)(64 * beat * Rate)];
            float at = 0;
            for (int p = 0; p < phrases.Length; p++)
            {
                for (int i = 0; i < phrases[p].Length; i += 2)
                {
                    Note(data, at, 523.25f * Mathf.Pow(2, phrases[p][i] / 12), 0.62f, 2.6f);
                    at += phrases[p][i + 1] * beat;
                }
                for (int k = 0; k < 8; k++)
                {
                    float start = (p * 16 + k * 2) * beat, root = 130.8f * Mathf.Pow(2, roots[p][k] / 12f);
                    Note(data, start, root, 0.4f, 2);
                    Note(data, start + beat, root * 1.5f, 0.22f, 2);
                    Note(data, start + beat, root * (roots[p][k] == 2 ? 1.1892f : 1.2599f) * 2, 0.16f, 2);
                }
            }
            return Make("Deck the Halls", data);
        }

        static void Note(float[] data, float start, float hz, float volume, float decay)
        {
            int from = (int)(start * Rate), length = (int)(Rate * 2.2f);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate, w = 2 * Mathf.PI * hz * t;
                float s = (Mathf.Sin(w) + 0.3f * Mathf.Sin(w * 4) * Mathf.Exp(-t * 9) + 0.15f * Mathf.Sin(w * 2)) * Mathf.Exp(-t * decay) * Mathf.Min(1, t * 300);
                // Tails wrap around, so the loop has no gap.
                data[(from + i) % data.Length] += s * volume * 0.32f * Mathf.Min(1, (2.2f - t) * 20);
            }
        }
    }
}
