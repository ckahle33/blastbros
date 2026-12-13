using UnityEngine;

namespace BlastBros
{
    // Sound effects made in code (no audio files): booms, launches, boings, a slide whistle for ring-outs.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class Sfx : MonoBehaviour
    {
        public static AudioClip Boom, Launch, Boing, Whistle, Bonk, Jump, Click, Ding, Tick;
        static Sfx instance;
        AudioSource[] voices;
        int next;

        const int Rate = 44100;

        void Awake()
        {
            instance = this;
            voices = new AudioSource[24];
            for (int i = 0; i < voices.Length; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0.65f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 4f;
                src.maxDistance = 70f;
                src.dopplerLevel = 0f;
                voices[i] = src;
            }
            if (Boom == null) Build();
        }

        void OnDestroy() { if (instance == this) instance = null; }

        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, bool flat = false)
        {
            if (instance == null || clip == null) return;
            var src = instance.voices[instance.next];
            instance.next = (instance.next + 1) % instance.voices.Length;
            src.transform.position = pos;
            src.spatialBlend = flat ? 0f : 0.65f;
            src.pitch = pitch * Random.Range(0.94f, 1.06f);
            src.volume = volume;
            src.clip = clip;
            src.Play();
        }

        public static void PlayUI(AudioClip clip, float volume = 0.6f) => Play(clip, Vector3.zero, volume, 1f, true);

        static void Build()
        {
            var rng = new System.Random(7);
            float Noise() => (float)(rng.NextDouble() * 2 - 1);

            Boom = Make("boom", 0.9f, t =>
            {
                float env = Mathf.Exp(-t * 6f);
                float low = Mathf.Sin(2 * Mathf.PI * (60f - 30f * t) * t);
                return (Noise() * 0.7f + low * 0.8f) * env;
            });
            Launch = Make("launch", 0.35f, t => Noise() * Mathf.Exp(-t * 9f) * 0.5f + Mathf.Sin(2 * Mathf.PI * (300f + 900f * t) * t) * 0.25f * Mathf.Exp(-t * 6f));
            Boing = Make("boing", 0.5f, t => Mathf.Sin(2 * Mathf.PI * (180f + 60f * Mathf.Sin(t * 40f)) * t) * Mathf.Exp(-t * 5f) * 0.7f);
            Whistle = Make("whistle", 1.1f, t => Mathf.Sin(2 * Mathf.PI * (1500f - 1100f * t) * t) * 0.45f * Mathf.Min(1f, (1.1f - t) * 5f));
            Bonk = Make("bonk", 0.18f, t => Mathf.Sin(2 * Mathf.PI * 520f * t) * Mathf.Exp(-t * 30f) * 0.7f);
            Jump = Make("jump", 0.14f, t => Mathf.Sin(2 * Mathf.PI * (260f + 900f * t) * t) * Mathf.Exp(-t * 18f) * 0.35f);
            Click = Make("click", 0.05f, t => Noise() * Mathf.Exp(-t * 120f) * 0.6f);
            Ding = Make("ding", 0.8f, t => (Mathf.Sin(2 * Mathf.PI * 880f * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 1320f * t)) * Mathf.Exp(-t * 4f) * 0.4f);
            Tick = Make("tick", 0.04f, t => Mathf.Sin(2 * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 90f) * 0.5f);
        }

        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create("bb_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
