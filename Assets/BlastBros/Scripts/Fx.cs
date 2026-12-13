using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace BlastBros
{
    // Cartoon effects: puffs, explosions, screen shake and pop-up comic words.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class Fx : MonoBehaviour
    {
        public static Fx Instance { get; private set; }
        public CinemachineImpulseSource impulse;

        class Puffy
        {
            public Transform t;
            public Vector3 vel;
            public float age, life, size;
            public bool blast;
        }

        readonly List<Puffy> live = new List<Puffy>();
        readonly Stack<GameObject> pool = new Stack<GameObject>();

        static readonly string[] Words = { "KABLAM!", "BOOM!", "POW!", "WHAM!", "KAPOW!", "BONK!", "FWOOSH!" };

        void Awake()
        {
            if (DedicatedServer.Requested) { enabled = false; return; }
            Instance = this;
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        GameObject Get(Material mat)
        {
            GameObject go;
            if (pool.Count > 0) { go = pool.Pop(); go.SetActive(true); }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Puff";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                var r = go.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static void Puff(Vector3 pos, float size, Color color, Color rim, Vector3 vel, float life)
        {
            if (Instance == null) return;
            var go = Instance.Get(MaterialCache.Puff(color, rim));
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            Instance.live.Add(new Puffy { t = go.transform, vel = vel, life = life, size = size });
        }

        public static void Explosion(Vector3 pos, float radius, Color color, Bro owner, bool mega)
        {
            if (Instance == null) return;
            var go = Instance.Get(MaterialCache.Puff(Palette.Sun, Palette.Accent));
            go.transform.position = pos;
            Instance.live.Add(new Puffy { t = go.transform, life = 0.32f, size = radius * 1.5f, blast = true });
            for (int i = 0; i < 6; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
                Puff(pos + dir * 0.3f, Random.Range(0.6f, 1.2f) * radius * 0.28f, Palette.Paper,
                    Color.Lerp(Palette.Paper, Palette.Sun, 0.55f), dir * Random.Range(2f, 6f), Random.Range(0.5f, 0.9f));
            }
            for (int i = 0; i < 3; i++)
            {
                Puff(pos, Random.Range(0.15f, 0.3f), color, Palette.Sun, Random.onUnitSphere * Random.Range(6f, 12f) + Vector3.up * 4f, 0.5f);
            }
            Shake(pos, mega ? 1.6f : 1f);
            // Comic words only for blasts near you (or Mega Yeets), at most one every 0.4s,
            // so the screen doesn't fill with overlapping text.
            var cam = Camera.main;
            bool near = cam != null && Vector3.Distance(cam.transform.position, pos) < 22f;
            if ((mega || near) && Time.time - lastWordTime > 0.4f)
            {
                lastWordTime = Time.time;
                Hud.Instance?.Word(pos, mega ? "YEET!" : Words[Random.Range(0, Words.Length)], color);
            }
        }

        static float lastWordTime = -99f;

        public void ClearPuffs()
        {
            foreach (var puff in live)
            {
                puff.t.gameObject.SetActive(false);
                pool.Push(puff.t.gameObject);
            }
            live.Clear();
            lastWordTime = -99f;
        }

        public static void Shake(Vector3 pos, float strength)
        {
            if (Instance == null || Instance.impulse == null) return;
            var cam = Camera.main;
            float dist = cam ? Vector3.Distance(cam.transform.position, pos) : 0f;
            float k = strength * (Options.Shake * .01f) * Mathf.Clamp01(1f - dist / 30f);
            if (k <= 0.02f) return;
            Instance.impulse.GenerateImpulseWithVelocity(Random.insideUnitSphere.normalized * 0.35f * k);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.age += dt;
                float k = p.age / p.life;
                if (k >= 1f)
                {
                    p.t.gameObject.SetActive(false);
                    pool.Push(p.t.gameObject);
                    live.RemoveAt(i);
                    continue;
                }
                if (p.blast)
                {
                    // Pop out fast, hold, then shrink away.
                    float s = k < 0.35f ? Ease.OutBack(k / 0.35f) : 1f - Ease.InQuad((k - 0.35f) / 0.65f);
                    p.t.localScale = Vector3.one * p.size * Mathf.Max(0.01f, s);
                }
                else
                {
                    p.vel *= 1f - 2.5f * dt;
                    p.t.position += p.vel * dt;
                    float s = k < 0.15f ? Ease.OutBack(k / 0.15f) : 1f - Ease.InQuad((k - 0.15f) / 0.85f);
                    p.t.localScale = Vector3.one * p.size * Mathf.Max(0.01f, s);
                }
            }
        }
    }

    public static class Ease
    {
        public static float OutBack(float t) { t = Mathf.Clamp01(t); const float c = 1.70158f; float u = t - 1f; return 1f + (c + 1f) * u * u * u + c * u * u; }
        public static float InQuad(float t) { t = Mathf.Clamp01(t); return t * t; }
        public static float OutQuad(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
    }
}
