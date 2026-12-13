using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlastBros
{
    public enum RunState { Ready, Running, Won, Lost }

    // The one owner of run state. The HUD, effects and anything else hang off its events.
    // The first fighter or team to reach the score cap wins.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public partial class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        public static class Shaders
        {
            public static Shader toon, puff;
        }

        [Header("Rules")]
        [Range(MinScoreCap, MaxScoreCap)] public int ringOutGoal = 10;
        public float matchSeconds = 180f;

        [Header("Scene")]
        public Bro player;
        public List<Bro> bots = new List<Bro>();
        public Transform[] spawnPoints;
        public GameObject originalArena;
        Arenas arenas;
        internal GridRoutes Routes { get; private set; }
        GridRoutes BuildRoutes() => ArenaIndex < Arenas.Maps.Length ? null :
            new GridRoutes(arenas.Saved(ArenaIndex - Arenas.Maps.Length));
        internal UserMap SavedMap(int slot) => arenas.Saved(slot);
        internal string ArenaName => arenas.Name;
        internal float PreviewScale => arenas?.PreviewScale ?? 1f;
        public int ArenaIndex { get; private set; }
        Transform[] activeSpawns;
        public CinemachineCamera titleCamera;
        public Shader toonShader, puffShader;
        public Shader gravityRingShader;
        [Range(0f, 1f)] public float gravityRingOpacity = 0.46f;
        public Material GravityRingMaterial { get; private set; }

        public RunState State { get; private set; } = RunState.Ready;
        public bool Paused { get; private set; }
        public float TimeLeft { get; private set; }
        internal MatchSession Network { get; private set; }
        internal SteamRoom Steam { get; private set; }
        internal bool IsGuest => Network?.Guest == true;
        internal bool MenuOpen => Paused || Network?.MenuOpen == true;
        internal MatchSession NewSession() => Network = new MatchSession(this);

        internal void Disconnect(string reason = null)
        {
            Network?.Dispose();
            Network = null;
            if (State == RunState.Running)
            {
                Restart();
                return;
            }
            if (Hud.Instance) Hud.Instance.NetworkClosed(reason);
        }

        internal void ApplyClock(float seconds) => TimeLeft = seconds;
        internal void ApplyTeamScore(int team, int score) => teamScores[team] = score;
        internal void RemoteRingOut(Bro victim, Bro credit) => RingedOut?.Invoke(victim, credit);
        internal void FinishGuest() => Set(AheadAtTimeout() ? RunState.Won : RunState.Lost);

        public event System.Action<RunState> StateChanged;
        public event System.Action<bool> PauseChanged;
        public event System.Action<Bro, Bro> RingedOut; // victim, credited bro (may be null)

        void BindScene()
        {
            Instance = this;
            Shaders.toon = toonShader;
            Shaders.puff = puffShader;
        }

        void Awake()
        {
            BindScene();
            if (gravityRingShader)
                GravityRingMaterial = new Material(gravityRingShader) { name = "BB_GravityRing" };
            MaterialCache.Clear();
            MeshUtil.SmoothSceneToonMeshes(toonShader);
            if (!originalArena) originalArena = GameObject.Find("Arena");
            arenas = new Arenas(originalArena, spawnPoints);
            ArenaIndex = arenas.Index;
            activeSpawns = arenas.Spawns;
            Routes = BuildRoutes();
            PrepareRoster();
            Time.timeScale = 1f;
            TimeLeft = matchSeconds;
        }

        // Unity restores scene fields after recompiling in Play Mode but skips Awake.
        // Restore the material dependencies before any actors can emit effects.
        void OnEnable() => BindScene();

        void OnDestroy()
        {
            Network?.Dispose();
            Steam?.Dispose();
            arenas?.Dispose();
            if (GravityRingMaterial) Destroy(GravityRingMaterial);
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            // Attract mode: the bots brawl behind the title until the player starts.
            if (player) player.gameObject.SetActive(false);
            foreach (var b in bots) if (b) b.ResetForRun();
            SetTitleCamera(true);
            if (DedicatedServer.Requested) DedicatedServer.Start(this);
            else Steam = new SteamRoom(this);
        }

        void Update()
        {
#if UNITY_EDITOR
            // A reload loses the runtime menu callbacks. Rebuild the title only,
            // leaving games already in progress on their existing geometry.
            if (arenas == null && State == RunState.Ready)
            {
                enabled = false;
                Restart();
                return;
            }
#endif
            Steam?.Tick();
            Network?.Tick();
            if (State != RunState.Running || Paused || IsGuest) return;
            TimeLeft -= Time.deltaTime;
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                if (AheadAtTimeout()) Win(); else Lose();
            }
        }

        void LateUpdate() => Network?.LateTick();

        public IEnumerable<Bro> AllBros()
        {
            if (player) yield return player;
            foreach (var b in bots) if (b) yield return b;
        }

        public void SelectArena(int index)
        {
            if (State != RunState.Ready || index == ArenaIndex) return;
            arenas.Select(index);
            if (ArenaIndex != arenas.Index) ApplyArena();
        }

        internal void SaveMap(int slot, UserMap map)
        {
            if (State != RunState.Ready) return;
            arenas.Replace(slot, map);
            ApplyArena();
        }

        void ApplyArena()
        {
            ArenaIndex = arenas.Index;
            activeSpawns = arenas.Spawns;
            Routes = BuildRoutes();
            ResetArena();
            foreach (var b in bots) if (b) b.ResetForRun();
        }

        // Title-screen bots brawl on the actual level. Remove their lingering effects
        // immediately, including zones that would otherwise affect the next match.
        void ResetArena()
        {
            ClearObjects<Rocket>();
            ClearObjects<LowGravityZone>();
            if (Fx.Instance) Fx.Instance.ClearPuffs();
            foreach (var ball in BeachBall.All)
                if (ball) ball.GetComponent<BeachBall>().ResetPosition();
            Physics.SyncTransforms();
        }

        static void ClearObjects<T>() where T : MonoBehaviour
        {
            foreach (var item in Object.FindObjectsByType<T>(FindObjectsInactive.Exclude))
            {
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
        }

        public void StartRun()
        {
            if (State != RunState.Ready) return;
            if (Network == null || Network.Hosting && !Network.Dedicated)
            {
                SaveRules();
                arenas.Remember();
            }
            ResetArena();
            if (player) player.gameObject.SetActive(true);
            AssembleRoster();
            foreach (var b in AllBros()) b.ResetForRun();
            arenas.PlacePickups();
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
            if (State != RunState.Running || MenuOpen == paused) return;
            if (Network?.Live == true)
            {
                Network.MenuOpen = paused;
                PauseChanged?.Invoke(paused);
                return;
            }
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
            if (State != RunState.Running || Paused || !victim || IsGuest) return;
            if (credit == victim || victim.AlliedWith(credit)) credit = null;
            victim.Falls++;
            if (credit)
            {
                credit.Score++;
                if (TeamCount > 0) teamScores[credit.Team]++;
            }
            else if (TeamCount > 0)
            {
                // An uncredited fall costs one point even at zero. A credited
                // yeet already awards its point to the opposing team.
                victim.FallPenalties++;
                victim.Score--;
                teamScores[victim.Team]--;
            }
            RingedOut?.Invoke(victim, credit);
            if (!credit || ScoreFor(credit) < ringOutGoal) return;
            if (credit == player || player.AlliedWith(credit)) Win(); else Lose();
        }

        // Spawn at the point farthest from every other living bro.
        public Vector3 PickSpawn(Bro who)
        {
            var points = activeSpawns ?? spawnPoints;
            if (points == null || points.Length == 0) return Vector3.up;
            Vector3 best = points[0].position;
            float bestScore = -1f;
            for (int i = 0; i < points.Length + extraSpawns.Count; i++)
            {
                var spot = i < points.Length ? points[i].position : extraSpawns[i - points.Length];
                float nearest = 999f;
                foreach (var b in Bro.All)
                    if (b != who && b.Alive && b.Controller && b.Controller.enabled)
                        nearest = Mathf.Min(nearest, Vector3.Distance(b.transform.position, spot));
                float score = nearest + Random.value * Mathf.Min(.8f, nearest * .12f);
                if (score > bestScore) { bestScore = score; best = spot; }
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
