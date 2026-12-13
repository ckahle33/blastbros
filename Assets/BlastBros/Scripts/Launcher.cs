using UnityEngine;

namespace BlastBros
{
    // Fires the bro's selected rocket. Shared by the player and the bots.
    public static class Launcher
    {
        public static bool TryFire(Bro bro, Vector3 aimPoint)
        {
            if (!bro.Alive || Time.time < bro.NextFireTime) return false;
            var def = Rockets.All[bro.RocketIndex % Rockets.All.Length];
            if (def == Rockets.All[Rockets.Clingy])
            {
                if (!bro.HasClingy) return false;
                bro.SpendClingy();
            }
            bro.LastCooldown = def.cooldown;
            bro.NextFireTime = Time.time + def.cooldown;

            var rot = Quaternion.Euler(bro.pitch, bro.yaw, 0);
            Vector3 muzzle = bro.EyePosition + rot * new Vector3(0.28f, -0.22f, 0.55f);
            Vector3 dir = aimPoint - muzzle;
            if (dir.sqrMagnitude < 1f) dir = bro.AimDirection;
            Rocket.Fire(def, bro, muzzle, dir);
            Sfx.Launch(def, muzzle, bro.isPlayer);
            return true;
        }

        // Where the crosshair points: the first thing hit along the aim ray (ignoring the shooter).
        public static Vector3 AimPoint(Bro bro, Vector3 origin, Vector3 dir)
        {
            var hits = Physics.RaycastAll(origin, dir, 300f, ~0, QueryTriggerInteraction.Ignore);
            float best = 300f;
            foreach (var h in hits)
            {
                if (h.collider.GetComponent<Bro>() == bro) continue;
                if (h.distance < best) best = h.distance;
            }
            return origin + dir * best;
        }
    }
}
