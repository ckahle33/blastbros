using UnityEngine;

namespace BlastBros
{
    // One rocket type. Numbers carried over from the browser prototype.
    [System.Serializable]
    public class RocketDef
    {
        public string name;
        public float speed = 32f;       // m/s
        public float radius = 4.2f;     // blast radius (m)
        public float damage = 16f;      // % added to the victim
        public float knockback = 15f;   // m/s at the blast center
        public float cooldown = 0.75f;  // s between shots
        public float gravity;           // m/s^2 pulling the rocket down
        public int bounces;             // bounces off walls/floor before exploding
        public float fuse;              // seconds until it explodes on its own (0 = never)
        public int split;               // bomblets released on explosion
        public float homing;            // turn rate toward the initial target (rad/s)
        public bool sticky;             // sticks to what it hits, then explodes after the fuse
        public float lowGravityZone;    // seconds of low-gravity zone left behind (0 = none)
        public float scale = 1f;        // visual size
        public bool googly;             // googly eyes on the rocket
        public Color color = Color.white;
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Rockets
    {
        public const int Clingy = 3;
        public static readonly RocketDef[] All =
        {
            new RocketDef { name = "Old Faithful", speed = 32, radius = 4.2f, damage = 16, knockback = 15, cooldown = 0.75f, color = Palette.Accent },
            new RocketDef { name = "Boing", speed = 24, radius = 3.8f, damage = 14, knockback = 14, cooldown = 0.8f, gravity = 9, bounces = 3, fuse = 2.6f, color = Palette.Pad },
            new RocketDef { name = "Party Popper", speed = 26, radius = 3.4f, damage = 10, knockback = 11, cooldown = 1.1f, split = 6, color = Palette.Sun },
            // One shot per purple pickup. Keep the hit worthwhile but allow a dodge.
            new RocketDef { name = "Clingy", speed = 15, radius = 3.8f, damage = 14, knockback = 13, cooldown = 1.1f, homing = 2, fuse = 2.4f, color = Palette.Outfit[4] },
            new RocketDef { name = "Gum Bomb", speed = 22, radius = 4.6f, damage = 18, knockback = 16, cooldown = 1.1f, gravity = 6, sticky = true, fuse = 1.3f, color = Palette.Outfit[0] },
            new RocketDef { name = "Moon Rocket", speed = 26, radius = 3.6f, damage = 10, knockback = 9, cooldown = 1.2f, lowGravityZone = 6, color = Palette.Paper },
            new RocketDef { name = "Mega Yeet", speed = 11, radius = 7, damage = 5, knockback = 24, cooldown = 2.2f, scale = 2.3f, googly = true, color = Palette.Outfit[5] },
        };

        // Bomblet used by Party Popper.
        public static readonly RocketDef Bomblet = new RocketDef
        {
            name = "Bomblet", speed = 9, radius = 2.8f, damage = 6, knockback = 9, gravity = 18, bounces = 1, fuse = 0.9f, scale = 0.5f, color = Palette.Sun,
        };
    }
}
