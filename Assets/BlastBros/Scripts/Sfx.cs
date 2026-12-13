using UnityEngine;

namespace BlastBros
{
    // Sound effects made in code (no audio files): booms, launches, boings, a slide whistle for ring-outs.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class Sfx : MonoBehaviour
    {
        public static AudioClip Boom, Pop, Mega, Launch, Boing, Whistle, Bonk, Jump, Land, Pad, Moon;
        public static AudioClip Click, Ding, Tick, Victory, Defeat;
        [Range(0f, 1f)] public float worldVolume = 0.75f;
        [Range(0f, 1f)] public float uiVolume = 0.85f;
        static Sfx instance;
        AudioSource[] voices;
        const int UiVoices = 4;
        readonly System.Random variation = new System.Random();
        double burstStart;
        int burstCount;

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
                bool ui = i < UiVoices;
                src.spatialBlend = ui ? 0f : 1f;
                src.priority = ui ? 32 : 128;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 3f;
                src.maxDistance = 55f;
                src.dopplerLevel = 0f;
                voices[i] = src;
            }
            if (Boom == null) Build();
        }

        void OnDestroy() { if (instance == this) instance = null; }

        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, bool flat = false)
        {
            if (instance == null || clip == null) return;
            var src = instance.AvailableVoice(flat);
            if (!src) return;
            src.transform.position = pos;
            src.pitch = flat ? pitch : pitch * (0.96f + 0.08f * (float)instance.variation.NextDouble());
            float gain = flat ? instance.uiVolume : instance.worldVolume;
            if (!flat && GameLoop.Instance && GameLoop.Instance.State != RunState.Running) gain *= 0.24f;
            src.volume = volume * gain;
            src.clip = clip;
            src.Play();
        }

        public static void PlayUI(AudioClip clip, float volume = 0.6f) => Play(clip, Vector3.zero, volume, 1f, true);

        AudioSource AvailableVoice(bool ui)
        {
            // Keep menu and scoring cues audible during busy chain reactions.
            int first = ui ? 0 : UiVoices;
            int end = ui ? UiVoices : voices.Length;
            for (int i = first; i < end; i++)
                if (!voices[i].isPlaying) return voices[i];
            return ui ? voices[0] : null;
        }

        public static void PlayBlast(Vector3 at, bool mega, bool small)
        {
            if (!instance) return;
            double now = AudioSettings.dspTime;
            if (now - instance.burstStart > 0.06)
            {
                instance.burstStart = now;
                instance.burstCount = 0;
            }
            if (++instance.burstCount > 3 && !mega) return;
            Play(mega ? Mega : small ? Pop : Boom, at, mega ? 0.95f : small ? 0.45f : 0.72f);
        }

        const float Tau = 2f * Mathf.PI;

        // Integrate a linear pitch glide so a downward sweep never reverses direction.
        static float Glide(float t, float start, float end, float length)
        {
            float sweep = Mathf.Min(t, length);
            return Mathf.Sin(Tau * (end * t + (start - end) * sweep * (1f - 0.5f * sweep / length)));
        }

        static float Chime(float t, float hz)
        {
            if (t <= 0f) return 0f;
            float phase = Tau * hz * t;
            return (Mathf.Sin(phase) + 0.2f * Mathf.Sin(phase * 2f)) *
                Mathf.Min(1f, t * 240f) * Mathf.Exp(-9f * t) * 0.38f;
        }

        static void Build()
        {
            var rng = new System.Random(7);
            float Noise() => (float)(rng.NextDouble() * 2 - 1);

            AudioClip Impact(string name, float length, float start, float end)
            {
                float rumble = 0f;
                return Make(name, length, t =>
                {
                    float u = t / length;
                    float noise = Noise();
                    rumble += (noise - rumble) * (0.02f + 0.28f * Mathf.Exp(-7f * u));
                    float body = Glide(t, start, end, length * 0.27f);
                    float snap = noise * Mathf.Exp(-65f * u);
                    return (0.52f * body + 0.85f * rumble + 0.2f * snap) * Mathf.Exp(-5.8f * u);
                });
            }

            Boom = Impact("boom", 0.72f, 138f, 46f);
            Mega = Impact("mega", 1.1f, 104f, 34f);
            Pop = Impact("pop", 0.32f, 220f, 82f);
            Land = Impact("land", 0.16f, 125f, 68f);
            float low = 0f, high = 0f;
            Launch = Make("launch", 0.34f, t =>
            {
                float noise = Noise();
                high += (noise - high) * (0.22f + t);
                low += (noise - low) * (0.04f + t * 0.35f);
                return (high - low) * 1.2f * Mathf.Exp(-10f * t)
                    + Glide(t, 520f, 180f, 0.1f) * 0.22f * Mathf.Exp(-30f * t);
            });
            Boing = Make("boing", 0.42f, t =>
                Glide(t, 180f, 620f, 0.12f) * 0.48f * Mathf.Exp(-18f * t)
                + Glide(Mathf.Max(0, t - 0.1f), 620f, 240f, 0.22f) * 0.32f * Mathf.Exp(-12f * Mathf.Max(0, t - 0.1f)));
            Pad = Make("pad", 0.38f, t => (Glide(t, 180f, 900f, 0.34f) * 0.32f
                + Glide(t, 300f, 1400f, 0.34f) * 0.17f) * Mathf.Exp(-9f * t));
            Whistle = Make("whistle", 1.05f, t =>
            {
                float phase = 750f * (1f - Mathf.Exp(-2f * t)) + 0.5f * Mathf.Sin(Tau * 7f * t);
                return Mathf.Sin(Tau * phase) * 0.27f * Mathf.Min(1f, t * 22f) * Mathf.Clamp01((1.05f - t) * 4f);
            });
            Bonk = Make("bonk", 0.2f, t => Glide(t, 710f, 180f, 0.09f) * 0.52f * Mathf.Exp(-25f * t));
            Jump = Make("jump", 0.15f, t => Glide(t, 300f, 570f, 0.12f) * 0.34f * Mathf.Exp(-20f * t));
            Click = Make("click", 0.07f, t => (Glide(t, 910f, 580f, 0.05f) * 0.34f + Noise() * 0.1f) * Mathf.Exp(-63f * t));
            Tick = Make("tick", 0.06f, t => Mathf.Sin(Tau * 1400f * t) * 0.32f * Mathf.Exp(-60f * t));
            Moon = Make("moon", 0.96f, t => Chime(t, 392) + Chime(t - 0.12f, 587) + Chime(t - 0.24f, 784));
            Ding = Make("ding", 0.58f, t => Chime(t, 880) + Chime(t - 0.08f, 1320));
            Victory = Make("victory", 1.2f, t => Chime(t, 523) + Chime(t - 0.14f, 659)
                + Chime(t - 0.28f, 784) + Chime(t - 0.46f, 1047));
            Defeat = Make("defeat", 1.1f, t => Chime(t, 440) + Chime(t - 0.17f, 349) + Chime(t - 0.36f, 262));
        }

        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            // Short fades keep even the noise layers click-free at clip boundaries.
            for (int i = 0; i < n; i++)
            {
                float edge = Mathf.Min(1f, Mathf.Min(i / (Rate * 0.002f), (n - 1 - i) / (Rate * 0.012f)));
                data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f) * edge;
            }
            var clip = AudioClip.Create("bb_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
