using UnityEngine;

namespace BlastBros
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class Sfx : MonoBehaviour
    {
        [Range(0f, 1f)] public float worldVolume = 0.75f;
        [Range(0f, 1f)] public float uiVolume = 0.85f;
        static Sfx instance;
        static AudioClip[][] bank;
        readonly int[] lastTake = new int[(int)Cue.Count];
        AudioSource[] voices;
        float[] levels;
        const int UiVoices = 5;
        const int Preview = UiVoices;
        const int LocalStart = Preview + 1;
        const int WorldStart = LocalStart + 3;
        readonly System.Random variation = new System.Random();
        double burstStart;
        int burstCount;

        void Awake()
        {
            if (DedicatedServer.Requested) { enabled = false; return; }
            voices = new AudioSource[29];
            levels = new float[voices.Length];
            for (int i = 0; i < voices.Length; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.priority = i < WorldStart ? 32 : 128;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 3f;
                src.maxDistance = 48f;
                src.dopplerLevel = 0f;
                voices[i] = src;
            }
        }

        void OnEnable()
        {
            instance = this;
            if (bank != null && bank[0][0]) return;
            bank = new AudioClip[(int)Cue.Count][];
            LoadPair("OldFaithful", Cue.Launch, Cue.Boom);
            LoadPair("Boing", Cue.Spring, Cue.SpringBlast);
            LoadPair("PartyPopper", Cue.Confetti, Cue.Party);
            LoadPair("Clingy", Cue.Seek, Cue.SeekBlast);
            LoadPair("GumBomb", Cue.Bubble, Cue.Splatter);
            LoadPair("MoonRocket", Cue.Lift, Cue.LunarBlast);
            LoadPair("MegaYeet", Cue.Jumbo, Cue.Mega);
            LoadTakes(Cue.Pop, "Explosions/Bomblet", 3);
            SoundBank.Build((cue, data) => {
                var clip = AudioClip.Create("bb_" + cue, data.Length, 1, SoundBank.Rate, false);
                clip.SetData(data, 0);
                bank[(int)cue] = new[] { clip };
            }, cue => bank[(int)cue] != null);
        }

        static void LoadPair(string name, Cue launch, Cue blast)
        {
            LoadTakes(launch, "Launches/" + name, 2);
            LoadTakes(blast, "Explosions/" + name, 3);
        }

        static void LoadTakes(Cue cue, string path, int count)
        {
            var clips = new AudioClip[count];
            for (int i = 0; i < count; i++)
            {
                string key = $"BlastBrosAudio/{path}_{i + 1}";
                clips[i] = Resources.Load<AudioClip>(key);
                if (clips[i]) continue;
                Debug.LogWarning($"Missing {key}. Using the synthesized {cue} sound.");
                return;
            }
            bank[(int)cue] = clips;
        }

        AudioClip NextTake(Cue cue)
        {
            int key = (int)cue;
            var clips = bank[key];
            if (clips.Length == 1) return clips[0];
            // Zero denotes a fresh pool. Otherwise skip the last index without retries.
            int last = lastTake[key] - 1;
            int pick = variation.Next(last < 0 ? clips.Length : clips.Length - 1);
            if (last >= 0 && pick >= last) pick++;
            lastTake[key] = pick + 1;
            return clips[pick];
        }

        void OnDisable() { if (instance == this) instance = null; }

        // Store each voice's pre-fader level so a drag also adjusts sounds in progress.
        float Gain(int index)
        {
            if (Options.Muted) return 0f;
            float trim = index < UiVoices ? uiVolume : worldVolume;
            int channel = index < UiVoices ? Options.Interface : Options.Effects;
            float gain = Options.Master * channel * .0001f;
            return trim * gain * Mathf.Sqrt(gain);
        }

        internal static void ApplyMix()
        {
            if (!instance || instance.levels == null) return;
            for (int i = 0; i < instance.voices.Length; i++)
                instance.voices[i].volume = instance.levels[i] * instance.Gain(i);
        }

        void Trigger(int index, Cue cue, Vector3 position, float volume, float pitch, bool spatial)
        {
            var src = voices[index];
            levels[index] = volume;
            src.volume = volume * Gain(index);
            if (src.volume <= 0f) return;
            src.transform.position = position;
            src.spatialBlend = spatial ? 1f : 0f;
            src.pitch = pitch;
            src.clip = NextTake(cue);
            // Give full-size impacts a little more reach on the large arenas.
            src.maxDistance = spatial && IsBlast(cue) ? 64f : 48f;
            src.Play();
        }

        internal static void Play(Cue cue, Vector3 pos, float volume = 1f, float pitch = 1f, bool local = false)
        {
            if (!instance || instance.levels == null || Options.Muted) return;
            var loop = GameLoop.Instance;
            if (loop && loop.State != RunState.Running) volume *= .2f;
            int index = instance.AvailableVoice(false, local);
            if (index < 0) return;
            float spread = bank[(int)cue].Length > 1 ? .022f : .05f;
            pitch *= 1f + spread * (2f * (float)instance.variation.NextDouble() - 1f);
            instance.Trigger(index, cue, pos, volume, pitch, !local);
        }

        internal static void PlayUI(Cue cue, float volume = .6f)
        {
            if (!instance || instance.levels == null) return;
            instance.Trigger(instance.AvailableVoice(true), cue, Vector3.zero, volume, 1, false);
        }

        internal static void Test(Cue cue)
        {
            if (instance && instance.levels != null)
                instance.Trigger(Preview, cue, Vector3.zero, .72f, 1, false);
        }

        int AvailableVoice(bool ui, bool local = false)
        {
            // Keep the player's own sounds audible even during a full chain reaction.
            if (local)
                for (int i = LocalStart; i < WorldStart; i++)
                    if (!voices[i].isPlaying) return i;
            int first = ui ? 0 : WorldStart;
            int end = ui ? UiVoices : voices.Length;
            for (int i = first; i < end; i++)
                if (!voices[i].isPlaying) return i;
            return ui ? 0 : -1;
        }

        internal static void Launch(RocketDef def, Vector3 at, bool player)
        {
            Cue cue = def.googly ? Cue.Jumbo : def.lowGravityZone > 0 ? Cue.Lift :
                def.sticky ? Cue.Bubble : def.homing > 0 ? Cue.Seek :
                def.split > 0 ? Cue.Confetti : def.bounces > 0 ? Cue.Spring : Cue.Launch;
            Play(cue, at, player ? .76f : .47f, local: player);
        }

        static bool IsBlast(Cue cue) => cue == Cue.Boom || cue == Cue.Mega || cue == Cue.Party ||
            cue == Cue.Splatter || cue == Cue.SpringBlast || cue == Cue.SeekBlast || cue == Cue.LunarBlast;

        internal static void PlayBlast(Vector3 at, RocketDef def)
        {
            if (!instance) return;
            double now = AudioSettings.dspTime;
            if (now - instance.burstStart > .07)
            {
                instance.burstStart = now;
                instance.burstCount = 0;
            }
            int count = ++instance.burstCount;
            bool small = def == Rockets.Bomblet;
            if (count > 3 && small) return;
            Cue cue = def.googly ? Cue.Mega : small ? Cue.Pop : def.split > 0 ? Cue.Party :
                def.sticky ? Cue.Splatter : def.lowGravityZone > 0 ? Cue.LunarBlast :
                def.homing > 0 ? Cue.SeekBlast : def.bounces > 0 ? Cue.SpringBlast : Cue.Boom;
            float volume = def.googly ? .92f : small ? .44f : .78f;
            Play(cue, at, volume / Mathf.Sqrt(count));
        }
    }
}
