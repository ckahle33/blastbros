using UnityEngine;

namespace BlastBros
{
    // A simple brawler: picks a target, keeps a comfortable distance, strafes, avoids edges,
    // and fires at the target's feet with a little lead and a little sloppiness.
    [RequireComponent(typeof(Bro))]
    public class BotBrain : MonoBehaviour
    {
        [Range(0, 1)] public float skill = 0.5f;
        public float preferredRange = 13f;

        Bro bro;
        Bro target;
        float retargetT, strafeT, thinkT, jumpT;
        int strafeDir = 1;
        Vector3 wish;
        Vector3 waypoint;
        Vector3 lastPos;
        float stuckT;

        void Awake() { bro = GetComponent<Bro>(); }

        public void ResetDecisions()
        {
            target = null;
            wish = Vector3.zero;
            waypoint = lastPos = transform.position;
            retargetT = strafeT = thinkT = jumpT = stuckT = 0;
        }

        void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null || loop.Paused || !bro.Alive) { bro.moveInput = Vector2.zero; return; }
            bool fighting = loop.State == RunState.Running || loop.State == RunState.Ready;
            if (!fighting) { bro.moveInput = Vector2.zero; bro.jumpHeld = false; return; }

            float dt = Time.deltaTime;
            retargetT -= dt;
            if (!target || !target.Alive || target.transform.position.y < -2f || retargetT <= 0) PickTarget();

            thinkT -= dt;
            if (thinkT <= 0)
            {
                thinkT = loop.Routes != null ? .115f : Random.Range(0.15f, 0.3f);
                Think(loop.Routes);
            }

            if (target != null)
            {
                Vector3 aim = AimAt(target);
                Vector3 to = aim - bro.EyePosition;
                float wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float wantPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                float turn = Mathf.Lerp(160f, 420f, skill) * dt;
                bro.yaw = Mathf.MoveTowardsAngle(bro.yaw, wantYaw, turn);
                bro.pitch = Mathf.MoveTowards(bro.pitch, wantPitch, turn);

                bool facing = Mathf.Abs(Mathf.DeltaAngle(bro.yaw, wantYaw)) < 8f;
                if (facing && to.magnitude < 45f && to.magnitude > 4f && HasLineOfSight(aim))
                {
                    var sloppy = aim + Random.insideUnitSphere * Mathf.Lerp(2.5f, 0.6f, skill);
                    if (Time.time >= bro.NextFireTime) bro.RocketIndex = ChooseRocket(to.magnitude);
                    if ((sloppy - bro.Center).magnitude > Rockets.All[bro.RocketIndex].radius + .45f)
                        Launcher.TryFire(bro, sloppy);
                }
            }

            // Preserve the chosen path across bridges even while turning to face a rival.
            if (loop.Routes != null)
            {
                var steer = loop.Routes.Steer(bro, waypoint, out bool jump);
                var input = Quaternion.Euler(0, -bro.yaw, 0) * steer;
                bro.moveInput = new Vector2(input.x, input.z);
                bro.jumpHeld = jump;
                return;
            }
            Vector3 local = Quaternion.Euler(0, -bro.yaw, 0) * wish;
            bro.moveInput = Vector2.Lerp(bro.moveInput, new Vector2(local.x, local.z), dt * 8f);

            // Hop now and then (and when stuck).
            jumpT -= dt;
            bro.jumpHeld = jumpT < 0.1f && jumpT > 0f;
            if (jumpT <= 0) jumpT = Random.Range(1.2f, 3.5f);
        }

        void PickTarget()
        {
            retargetT = Random.Range(3f, 6f);
            target = null;
            float best = float.MaxValue;
            foreach (var b in Bro.All)
            {
                if (b == bro || !b.Alive || bro.AlliedWith(b) || b.transform.position.y < -2f) continue;
                // Prefer close bros and anyone with a high damage %.
                float score = Vector3.Distance(b.transform.position, bro.transform.position) - b.Percent * 0.05f + Random.value * 8f;
                if (score < best) { best = score; target = b; }
            }
        }

        void Think(GridRoutes routes)
        {
            Vector3 pos = bro.transform.position;
            Vector3 desired = Vector3.zero;

            if (target != null)
            {
                Vector3 to = target.transform.position - pos;
                to.y = 0;
                float d = to.magnitude;
                Vector3 toN = d > 0.01f ? to / d : Vector3.forward;
                if (d > preferredRange + 4f) desired += toN;
                else if (d < preferredRange - 4f) desired -= toN;
                strafeT -= thinkT;
                if (strafeT <= 0) { strafeT = Random.Range(1f, 2.5f); strafeDir = Random.value < 0.5f ? -1 : 1; }
                desired += Vector3.Cross(Vector3.up, toN) * strafeDir * 0.8f;
            }

            if (routes != null)
            {
                bool duel = target && (target.Center - bro.Center).sqrMagnitude < 17 * 17 &&
                    HasLineOfSight(target.Center);
                waypoint = routes.Waypoint(pos, target ? target.transform.position : pos,
                    duel ? desired : Vector3.zero);
                return;
            }

            // Stay on the island: drift toward the middle when far out, and refuse steps into the void.
            Vector3 home = -new Vector3(pos.x, 0, pos.z);
            if (home.magnitude > 14f) desired += home.normalized * 0.6f;
            if (desired.sqrMagnitude > 0.001f)
            {
                desired.Normalize();
                // On a pier or the outer loop, going toward the origin can cross a gap.
                if (bro.Grounded && !GroundAhead(pos, desired))
                {
                    var along = Vector3.Cross(Vector3.up, desired) * strafeDir;
                    if (GroundAhead(pos, along)) desired = along;
                    else if (GroundAhead(pos, -along)) desired = -along;
                    else if (GroundAhead(pos, -desired)) desired = -desired;
                    else desired = Vector3.zero;
                }
            }

            // Stuck against something: jump.
            if ((pos - lastPos).magnitude < 0.1f && desired.sqrMagnitude > 0.1f) { stuckT += 0.2f; if (stuckT > 0.6f) { jumpT = 0.05f; stuckT = 0; } }
            else stuckT = 0;
            lastPos = pos;

            wish = desired;
        }

        bool GroundAhead(Vector3 pos, Vector3 dir)
        {
            Vector3 probe = pos + dir * 2.5f + Vector3.up * 1f;
            return Physics.Raycast(probe, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
        }

        Vector3 AimAt(Bro t)
        {
            float dist = Vector3.Distance(t.Center, bro.EyePosition);
            var def = Rockets.All[bro.RocketIndex % Rockets.All.Length];
            float travel = dist / Mathf.Max(5f, def.speed);
            Vector3 lead = t.velocity * travel * Mathf.Lerp(0.3f, 0.85f, skill);
            lead.y = 0;
            // Aim at the feet when they're on the ground: splash does the work.
            Vector3 point = t.transform.position + lead + Vector3.up * (t.Grounded ? 0.15f : 0.9f);
            return point;
        }

        int ChooseRocket(float dist)
        {
            if (bro.HasClingy) return Rockets.Clingy;
            float r = Random.value;
            if (dist > 8f && dist < 13f && r < 0.25f) return 6;
            if (r < 0.45f) return 0;                        // Old Faithful
            int slot = Random.Range(1, Rockets.All.Length - 2);
            return slot >= Rockets.Clingy ? slot + 1 : slot;
        }

        bool HasLineOfSight(Vector3 point)
        {
            Vector3 from = bro.EyePosition;
            Vector3 to = point - from;
            if (!Physics.Raycast(from, to.normalized, out var hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore)) return true;
            var hitBro = hit.collider.GetComponent<Bro>();
            if (hitBro) return !bro.AlliedWith(hitBro);
            return hit.distance > to.magnitude - 1.5f;
        }
    }
}
