using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlastBros
{
    public enum RunState { Ready, Running, Won, Lost }

    // The one owner of run state. The HUD, effects and anything else hang off its events.
    // Goal: be first to ring out 10 bros. Pressure: the bots want the same, and the clock runs out.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        public static class Shaders
        {
            public static Shader toon, puff;
        }

        [Header("Rules")]
        public int ringOutGoal = 10;
        public float matchSeconds = 180f;

        [Header("Scene")]
        public Bro player;
        public List<Bro> bots = new List<Bro>();
        public Transform[] spawnPoints;
        public CinemachineCamera titleCamera;
        public Shader toonShader, puffShader;
        public Shader gravityRingShader;
        [Range(0f, 1f)] public float gravityRingOpacity = 0.46f;
        public Material GravityRingMaterial { get; private set; }

        public RunState State { get; private set; } = RunState.Ready;
        public bool Paused { get; private set; }
        public float TimeLeft { get; private set; }

        public event System.Action<RunState> StateChanged;
        public event System.Action<bool> PauseChanged;
        public event System.Action<Bro, Bro> RingedOut; // victim, credited bro (may be null)

        void Awake()
        {
            Instance = this;
            Shaders.toon = toonShader;
            Shaders.puff = puffShader;
            if (gravityRingShader)
                GravityRingMaterial = new Material(gravityRingShader) { name = "BB_GravityRing" };
            MaterialCache.Clear();
            MeshUtil.SmoothSceneToonMeshes(toonShader);
            Time.timeScale = 1f;
            TimeLeft = matchSeconds;
        }

        void OnDestroy()
        {
            if (GravityRingMaterial) Destroy(GravityRingMaterial);
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            // Attract mode: the bots brawl behind the title until the player starts.
            if (player) player.gameObject.SetActive(false);
            foreach (var b in bots) if (b) b.ResetForRun();
            SetTitleCamera(true);
        }

        void Update()
        {
            if (State != RunState.Running || Paused) return;
            TimeLeft -= Time.deltaTime;
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                // Time's up: you win only if nobody has more ring-outs than you.
                int best = 0;
                foreach (var b in bots) best = Mathf.Max(best, b.Score);
                if (player.Score > best) Win(); else Lose();
            }
        }

        public IEnumerable<Bro> AllBros()
        {
            if (player) yield return player;
            foreach (var b in bots) if (b) yield return b;
        }

        public void StartRun()
        {
            if (State != RunState.Ready) return;
            if (player) player.gameObject.SetActive(true);
            foreach (var b in AllBros()) b.ResetForRun();
            TimeLeft = matchSeconds;
            SetTitleCamera(false);
            Set(RunState.Running);
        }

        public void Win() { if (State == RunState.Running) Set(RunState.Won); }
        public void Lose() { if (State == RunState.Running) Set(RunState.Lost); }

        // A fresh run: reload the scene (statics are reset in Awake/OnEnable of their owners).
        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void SetPaused(bool paused)
        {
            if (State != RunState.Running || Paused == paused) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            PauseChanged?.Invoke(paused);
        }

        void Set(RunState s)
        {
            State = s;
            if (s != RunState.Running) { Paused = false; Time.timeScale = 1f; }
            StateChanged?.Invoke(s);
        }

        void SetTitleCamera(bool on)
        {
            if (titleCamera) titleCamera.Priority = on ? 20 : 0;
        }

        public void ReportRingOut(Bro victim, Bro credit)
        {
            if (credit != null && credit != victim) credit.Score++;
            RingedOut?.Invoke(victim, credit);
            if (State != RunState.Running) return;
            if (player.Score >= ringOutGoal) Win();
            else foreach (var b in bots) if (b.Score >= ringOutGoal) { Lose(); break; }
        }

        // Spawn at the point farthest from every other living bro.
        public Vector3 PickSpawn(Bro who)
        {
            if (spawnPoints == null || spawnPoints.Length == 0) return Vector3.up;
            Vector3 best = spawnPoints[0].position;
            float bestScore = -1f;
            foreach (var sp in spawnPoints)
            {
                float nearest = 999f;
                foreach (var b in Bro.All)
                    if (b != who && b.Alive) nearest = Mathf.Min(nearest, Vector3.Distance(b.transform.position, sp.position));
                float score = nearest + Random.value * 3f;
                if (score > bestScore) { bestScore = score; best = sp.position; }
            }
            return best;
        }

        public Bro Leader()
        {
            Bro lead = null;
            foreach (var b in AllBros()) if (lead == null || b.Score > lead.Score) lead = b;
            return lead;
        }
    }
}
