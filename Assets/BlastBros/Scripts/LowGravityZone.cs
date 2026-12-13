using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    // Moon Rocket leaves one of these behind: gravity drops to 18% inside it.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class LowGravityZone : MonoBehaviour
    {
        static readonly List<LowGravityZone> zones = new List<LowGravityZone>();
        public float radius = 8f;
        public float life = 6f;
        float age;

        void OnEnable() => zones.Add(this);
        void OnDisable() => zones.Remove(this);

        public static bool Contains(Vector3 p)
        {
            foreach (var z in zones)
                if ((p - z.transform.position).sqrMagnitude < z.radius * z.radius) return true;
            return false;
        }

        public static void Spawn(Vector3 at, float radius, float life)
        {
            var go = new GameObject("LowGravityZone");
            go.transform.position = at;
            var zone = go.AddComponent<LowGravityZone>();
            zone.radius = radius;
            zone.life = life;
            // A flat ring marks the zone; little sparkles drift up through it.
            var ring = MeshUtil.Primitive(PrimitiveType.Cylinder, go.transform, MaterialCache.Puff(Palette.SkyHorizon, Palette.Paper));
            ring.transform.localScale = new Vector3(radius * 2, 0.04f, radius * 2);
            Object.Destroy(ring.GetComponent<Collider>());
        }

        void Update()
        {
            age += Time.deltaTime;
            if (Random.value < Time.deltaTime * 14f)
            {
                var p = transform.position + Random.insideUnitSphere * radius * 0.8f;
                p.y = transform.position.y + Random.Range(0f, 2f);
                Fx.Puff(p, 0.25f, Palette.Paper, Palette.SkyHorizon, Vector3.up * 2.5f, 1.2f);
            }
            float k = Mathf.Clamp01(Mathf.Min(age * 4f, (life - age) * 2f));
            transform.localScale = Vector3.one * Mathf.Max(0.01f, k);
            if (age > life) Destroy(gameObject);
        }
    }
}
