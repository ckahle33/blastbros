using UnityEngine;

namespace BlastBros
{
    // A rocket in flight. Moves itself with sphere casts so fast rockets never tunnel through walls.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class Rocket : MonoBehaviour
    {
        public RocketDef def;
        public Bro owner;
        Vector3 velocity;
        int bouncesLeft;
        float age, trailT;
        bool stuck;
        Transform stuckTo;
        Bro target;
        Vector3 stuckOffset;
        Transform visual;

        const float MaxLife = 8f;
        static readonly RaycastHit[] hits = new RaycastHit[8];

        public static Rocket Fire(RocketDef def, Bro owner, Vector3 from, Vector3 dir)
        {
            var go = new GameObject("Rocket_" + def.name);
            go.transform.position = from;
            var r = go.AddComponent<Rocket>();
            r.def = def;
            r.owner = owner;
            r.velocity = dir.normalized * def.speed;
            if (def.homing > 0) r.PickTarget();
            r.bouncesLeft = def.bounces;
            r.visual = BuildVisual(go.transform, def);
            if (GameLoop.Instance) GameLoop.Instance.Network?.Track(r);
            return r;
        }

        // The locker uses the same artwork without a live Rocket component.
        internal static Transform BuildVisual(Transform parent, RocketDef def)
        {
            var visual = new GameObject("Visual").transform;
            visual.SetParent(parent, false);
            visual.localScale = Vector3.one * def.scale;
            float o = 0.006f;
            MeshUtil.Part(PrimitiveType.Capsule, visual, def.color, Vector3.zero, new Vector3(0.22f, 0.3f, 0.22f), new Vector3(90, 0, 0), o);
            var nose = MeshUtil.ConeObject(visual, MaterialCache.Toon(Palette.Paper, o), "Nose");
            nose.transform.localPosition = new Vector3(0, 0, 0.36f);
            nose.transform.localScale = new Vector3(0.22f, 0.2f, 0.22f);
            nose.transform.localEulerAngles = new Vector3(90, 0, 0);
            for (int i = 0; i < 3; i++)
            {
                var fin = MeshUtil.Part(PrimitiveType.Cube, visual, Palette.Ink, Vector3.zero, new Vector3(0.03f, 0.16f, 0.14f), Vector3.zero, 0);
                fin.transform.localRotation = Quaternion.Euler(0, 0, i * 120f);
                fin.transform.localPosition = fin.transform.localRotation * new Vector3(0, 0.13f, -0.22f);
            }
            if (def.googly)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var eye = MeshUtil.Part(PrimitiveType.Sphere, visual, Palette.Paper, new Vector3(0.07f * s, 0.1f, 0.2f), Vector3.one * 0.11f, default, 0.004f);
                    MeshUtil.Part(PrimitiveType.Sphere, eye.transform, Palette.Ink, new Vector3(0, 0.1f, 0.35f), Vector3.one * 0.5f, default, 0);
                }
            }
            foreach (var rend in visual.GetComponentsInChildren<Renderer>())
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return visual;
        }

        void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.Paused) return;
            float dt = Time.deltaTime;
            age += dt;
            if ((def.fuse > 0 && age >= def.fuse) || age > MaxLife) { Explode(transform.position, Vector3.up); return; }

            if (stuck)
            {
                if (stuckTo != null) transform.position = stuckTo.TransformPoint(stuckOffset);
                visual.localScale = Vector3.one * def.scale * (1f + Mathf.Sin(age * 30f) * 0.12f);
                return;
            }

            velocity.y -= def.gravity * dt;
            if (target) Home(dt);

            Vector3 step = velocity * dt;
            float radius = 0.15f * def.scale;
            int n = Physics.SphereCastNonAlloc(transform.position, radius, step.normalized, hits, step.magnitude, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider.GetComponentInParent<Rocket>() != null) continue;
                var bro = h.collider.GetComponent<Bro>();
                // Allow the shot to clear its owner before it can bounce back.
                if (bro != null && bro == owner && age < .12f) continue;
                if (h.distance < bestDist) { best = h; bestDist = h.distance; }
            }

            if (bestDist < float.MaxValue)
            {
                var hitBro = best.collider.GetComponent<Bro>();
                Vector3 at = best.distance > 0 ? transform.position + step.normalized * best.distance : transform.position;
                Vector3 normal = best.distance > 0 ? best.normal : -step.normalized;
                if (hitBro == null && bouncesLeft > 0)
                {
                    bouncesLeft--;
                    velocity = Vector3.Reflect(velocity, normal) * 0.82f;
                    transform.position = at + normal * 0.02f;
                    Sfx.Play(Cue.Boing, at, def == Rockets.Bomblet ? .17f : .54f, 1.22f - .14f * bouncesLeft);
                    return;
                }
                if (def.sticky)
                {
                    stuck = true;
                    stuckTo = best.collider.transform;
                    transform.position = at;
                    stuckOffset = stuckTo.InverseTransformPoint(at);
                    age = 0f;
                    Sfx.Play(Cue.Stick, at, 0.7f);
                    return;
                }
                Explode(at, normal);
                return;
            }

            transform.position += step;
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);

            trailT -= dt;
            if (trailT <= 0)
            {
                trailT = 0.035f;
                Fx.Puff(transform.position - velocity.normalized * 0.3f * def.scale, 0.22f * def.scale, Palette.Paper,
                    Color.Lerp(Palette.Paper, def.color, 0.4f), Random.insideUnitSphere * 0.6f, 0.45f);
            }
        }

        // Only a well-aimed shot gets help. A miss cannot pick up a new rival.
        void PickTarget()
        {
            Vector3 forward = velocity.normalized;
            float best = .85f;
            foreach (var b in Bro.All)
            {
                if (b == owner || !b.Alive || b.AlliedWith(owner)) continue;
                Vector3 delta = b.Center - transform.position;
                float alignment = Vector3.Dot(delta.normalized, forward);
                if (alignment <= best || delta.magnitude > def.speed * def.fuse) continue;
                if (Physics.Linecast(transform.position, b.Center, out var hit, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponent<Bro>() != b) continue;
                best = alignment;
                target = b;
            }
        }

        void Home(float dt)
        {
            Vector3 direction = (target.Center - transform.position).normalized;
            if (!target.Alive || Vector3.Dot(direction, velocity.normalized) < .5f)
            {
                target = null;
                return;
            }
            velocity = Vector3.RotateTowards(velocity, direction * def.speed, def.homing * dt, 0f);
        }

        public void Explode(Vector3 at, Vector3 normal)
        {
            if (GameLoop.Instance) GameLoop.Instance.Network?.Impact(this, at);
            Blast.Explode(at, def, owner);
            if (def.split > 0)
            {
                for (int i = 0; i < def.split; i++)
                {
                    float a = i * Mathf.PI * 2f / def.split;
                    var dir = new Vector3(Mathf.Cos(a), 1.3f, Mathf.Sin(a)) + normal * 0.5f;
                    Fire(Rockets.Bomblet, owner, at + normal * 0.3f, dir);
                }
            }
            if (def.lowGravityZone > 0) LowGravityZone.Spawn(at, 8f, def.lowGravityZone);
            Destroy(gameObject);
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Blast
    {
        static readonly Collider[] near = new Collider[32];

        public static void Explode(Vector3 at, RocketDef def, Bro owner)
        {
            Fx.Explosion(at, def.radius, def.color, owner, def.googly);
            Sfx.PlayBlast(at, def);

            foreach (var bro in Bro.All)
            {
                if (!bro.Alive) continue;
                Vector3 to = bro.Center - at;
                float d = to.magnitude;
                if (d > def.radius) continue;
                // Line of sight: walls soak the blast.
                if (d > 0.5f && Physics.Raycast(at, to.normalized, out var block, d - 0.45f, ~0, QueryTriggerInteraction.Ignore)
                    && block.collider.GetComponent<Bro>() == null) continue;

                float falloff = 1f - (d / def.radius) * 0.6f;
                Vector3 dir = (d > 0.01f ? to / d : Vector3.up) + Vector3.up * 0.35f;
                dir.Normalize();
                bro.TakeBlast(dir * (def.knockback * falloff), def.damage * falloff, owner);
            }

            int n = Physics.OverlapSphereNonAlloc(at, def.radius * 1.5f, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var rb = near[i].attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                Vector3 to = rb.worldCenterOfMass - at;
                float falloff = 1f - Mathf.Clamp01(to.magnitude / (def.radius * 1.5f));
                rb.AddForce((to.normalized + Vector3.up * 0.5f).normalized * def.knockback * 1.3f * falloff, ForceMode.VelocityChange);
            }
        }
    }
}
