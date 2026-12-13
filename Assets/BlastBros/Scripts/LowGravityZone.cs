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
        Renderer ring;
        MaterialPropertyBlock properties;
        static readonly int Opacity = Shader.PropertyToID("_Opacity");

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
            zone.CreateRing();
            Sfx.Play(Cue.Moon, at, 0.39f);
        }

        void CreateRing()
        {
            var loop = GameLoop.Instance;
            if (!loop || !loop.GravityRingMaterial) return;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Gravity Ring";
            var collider = quad.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            quad.transform.SetParent(transform, false);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = Vector3.one * (radius * 2f);
            ring = quad.GetComponent<Renderer>();
            ring.sharedMaterial = loop.GravityRingMaterial;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            UpdateOpacity();
        }

        void UpdateOpacity()
        {
            if (!ring || !GameLoop.Instance) return;
            // The renderer survives a Play Mode reload, but its managed property block does not.
            properties ??= new MaterialPropertyBlock();
            // Keep the boundary at its gameplay radius throughout the fade.
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Min(age / 0.22f, (life - age) / 0.65f));
            properties.SetFloat(Opacity, GameLoop.Instance.gravityRingOpacity * fade);
            ring.SetPropertyBlock(properties);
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
            UpdateOpacity();
            if (age > life) Destroy(gameObject);
        }
    }
}
