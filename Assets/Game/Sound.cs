using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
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
        AudioSource rolling, wind, fire;
        // Two decks, so one track can fade into the next.
        readonly AudioSource[] decks = new AudioSource[2];
        readonly List<AudioClip> order = new List<AudioClip>();
        int deck;
        float trackLeft, silence, musicVolume;
        bool atTitle;
        int next;
        float volume = 1, gnomes = 1;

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
            decks[0] = Source(true);
            decks[1] = Source(true);
            rolling = Source(true);
            wind = Source(true);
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
            rolling.clip = takes["Rolling"][0];
            rolling.volume = 0;
            rolling.Play();
        }

        void Add(string name, AudioClip clip)
        {
            if (!takes.ContainsKey(name)) takes[name] = new List<AudioClip>();
            takes[name].Add(clip);
        }

        /// <summary>Voices is the share of the sound volume at which gnomes speak.</summary>
        public void SetVolumes(float musicVolume, float soundVolume, float voices)
        {
            this.musicVolume = musicVolume * 0.55f;
            volume = soundVolume;
            gnomes = voices;
        }

        /// <summary>Loops that follow the ball and the height of the ears.</summary>
        public void Tick(float speedShare, float diameter, float earHeight, bool title, bool hush = false)
        {
            float dt = Time.unscaledDeltaTime;
            PlayMusic(title, hush, dt);
            rolling.volume = Mathf.MoveTowards(rolling.volume, speedShare * 0.5f * volume, dt * 1.2f);
            rolling.pitch = Mathf.Clamp(1.25f / Mathf.Pow(Mathf.Max(diameter, 0.4f), 0.22f), 0.5f, 1.4f);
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
            s.volume = loudness * volume * (name.StartsWith("Gnome", StringComparison.Ordinal) ? gnomes : 1);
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

        // ---- Music ----

        /// <summary>The title has its own tune. While working, the others take turns in a shuffled order, with a breather in between.</summary>
        /// <summary>Hush turns the music down so that a voice can be judged.</summary>
        void PlayMusic(bool title, bool hush, float dt)
        {
            if (title != atTitle)
            {
                atTitle = title;
                Next();
            }
            trackLeft -= dt;
            if (trackLeft < -silence) Next();
            for (int i = 0; i < decks.Length; i++)
                decks[i].volume = Mathf.MoveTowards(decks[i].volume, i == deck && trackLeft > 0 ? musicVolume * (hush ? 0.3f : 1) : 0, dt * Mathf.Max(0.05f, musicVolume) / (hush ? 0.7f : 3));
        }

        void Next()
        {
            List<AudioClip> all = takes["Music"];
            AudioClip track = all[0];
            if (!atTitle)
            {
                if (order.Count == 0)
                {
                    AudioClip last = decks[deck].clip;
                    order.AddRange(all);
                    for (int i = order.Count - 1; i > 0; i--)
                    {
                        int k = UnityEngine.Random.Range(0, i + 1);
                        (order[i], order[k]) = (order[k], order[i]);
                    }
                    // Never the same tune twice in a row.
                    if (order[order.Count - 1] == last) (order[0], order[order.Count - 1]) = (order[order.Count - 1], order[0]);
                }
                track = order[order.Count - 1];
                order.RemoveAt(order.Count - 1);
            }
            deck = 1 - deck;
            decks[deck].clip = track;
            decks[deck].volume = 0;
            decks[deck].Play();
            trackLeft = atTitle ? float.MaxValue : track.length * 2;
            silence = UnityEngine.Random.Range(5f, 14f);
        }
    }
}
