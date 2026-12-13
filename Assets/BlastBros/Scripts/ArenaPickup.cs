using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    internal enum Reward { Clingy, Speed, Shield, Heal }

    // One reusable stand per reward. Scaled game time freezes both the effect
    // and the respawn countdown when the player opens the pause menu.
    public sealed class ArenaPickup : MonoBehaviour
    {
        Reward reward;
        Transform icon;
        Color tint;
        string notice;
        float availableAt;
        Camera view;
        internal Reward Kind => reward;
        internal bool Visible
        {
            get => icon.gameObject.activeSelf;
            set { if (Visible != value) icon.gameObject.SetActive(value); }
        }

        internal static void Place(Transform root, Reward type, Vector3 floor, float delay = 0)
        {
            var go = new GameObject(type + " pickup");
            go.transform.SetParent(root, false);
            go.transform.localPosition = floor;
            var item = go.AddComponent<ArenaPickup>();
            item.reward = type;
            item.availableAt = Time.time + delay;
            item.Build();
            item.icon.gameObject.SetActive(delay == 0);
            // MeshUtil removes primitive colliders at end of frame. Immediately
            // disable them as well so a shot on the first frame passes through.
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        void Build()
        {
            (tint, notice) = reward switch
            {
                Reward.Clingy => (Rockets.All[Rockets.Clingy].color, "CLINGY  [4]"),
                Reward.Speed => (Palette.Sun, "SPEED UP!"),
                Reward.Shield => (Palette.SkyHorizon, "SHIELD!"),
                _ => (Palette.Outfit[3], "HEALED!")
            };
            MeshUtil.Part(PrimitiveType.Cylinder, transform, tint, Vector3.up * .04f, new Vector3(1.72f, .035f, 1.72f));
            MeshUtil.Part(PrimitiveType.Cylinder, transform, Palette.Ink, Vector3.up * .08f, new Vector3(1.42f, .015f, 1.42f));
            icon = new GameObject("Token").transform;
            icon.SetParent(transform, false);
            icon.localPosition = Vector3.up * 1.25f;
            if (reward == Reward.Clingy)
            {
                var prize = Rocket.BuildVisual(icon, Rockets.All[Rockets.Clingy]);
                prize.localRotation = Quaternion.Euler(-90, 0, -22);
                prize.localScale = Vector3.one * 1.95f;
                return;
            }

            MeshUtil.Part(PrimitiveType.Cylinder, icon, tint, Vector3.zero, new Vector3(1.37f, .13f, 1.37f),
                new Vector3(90, 0, 0), .005f);
            void Mark(float x, float y, float w, float h, float tilt = 0) =>
                MeshUtil.Part(PrimitiveType.Cube, icon, Palette.Ink, new Vector3(x, y, -.15f),
                    new Vector3(w, h, .065f), new Vector3(0, 0, tilt), 0);
            if (reward == Reward.Speed)
            {
                for (int i = -1; i <= 1; i += 2)
                    for (int s = -1; s <= 1; s += 2)
                        Mark(i * .21f, s * .17f, .18f, .48f, 36 * s);
            }
            else if (reward == Reward.Shield)
            {
                Mark(0, .09f, .76f, .61f);
                Mark(0, -.1f, .52f, .52f, 45);
                MeshUtil.Part(PrimitiveType.Cube, icon, Palette.Paper, new Vector3(0, .05f, -.2f),
                    new Vector3(.29f, .29f, .05f), new Vector3(0, 0, 45), 0);
            }
            else { Mark(0, 0, .29f, .88f); Mark(0, 0, .88f, .29f); }
        }

        void Update()
        {
            var loop = GameLoop.Instance;
            if (!loop || loop.State != RunState.Running || loop.Paused || !icon || Time.time < availableAt) return;
            if (loop.IsGuest && !Visible) return;
            if (!Visible) Visible = true;
            icon.localPosition = Vector3.up * (1.25f + .13f * Mathf.Sin(Time.time * 3.5f));
            if (!view) view = Camera.main;
            if (view) icon.rotation = view.transform.rotation;
            if (reward == Reward.Clingy) icon.Rotate(0, Time.time * 95, 0);
            if (loop.IsGuest) return;

            foreach (var b in Bro.All)
            {
                if (!b.Alive || (b.Center - (transform.position + Vector3.up)).sqrMagnitude > 1.35f * 1.35f) continue;
                if (!b.Collect(reward)) continue;
                icon.gameObject.SetActive(false);
                availableAt = Time.time + (reward == Reward.Clingy ? 24f : 15f);
                Sfx.Play(Cue.Ding, b.Center, b.isPlayer ? .68f : .24f, 1.15f, b.isPlayer);
                if (b.isPlayer && Hud.Instance) Hud.Instance.Show(notice, tint);
                for (int i = 0; i < 7; i++)
                    Fx.Puff(b.Center, .28f, tint, Palette.Paper, Random.insideUnitSphere * 3f, .4f);
                break;
            }
        }
    }

    internal sealed partial class Arenas
    {
        // Fixed landmarks for the five authored arenas. User maps use their
        // actual walking heights and keep pickups away from pads and cover.
        public void PlacePickups()
        {
            var parent = layouts[Index].root.transform;
            if (Index >= Maps.Length)
            {
                PlaceOnGrid(parent, saved[Index - Maps.Length]);
                return;
            }
            void Place(Vector3 purple, Vector3 speed, Vector3 shield, Vector3 heal)
            {
                ArenaPickup.Place(parent, Reward.Clingy, purple);
                ArenaPickup.Place(parent, Reward.Speed, speed);
                ArenaPickup.Place(parent, Reward.Shield, shield);
                ArenaPickup.Place(parent, Reward.Heal, heal);
            }
            switch ((Map)Index)
            {
                case Map.Island:
                    Place(new Vector3(3.5f, 2.4f, 0), new Vector3(-12, 0, 0), new Vector3(12, 0, 0), new Vector3(0, 0, -16));
                    break;
                case Map.Tides:
                    Place(Vector3.zero, new Vector3(-15, 0, 6), new Vector3(15, 0, -6), new Vector3(6, 0, 14));
                    break;
                case Map.Sundae:
                    Place(new Vector3(0, 3.3f, 0), new Vector3(5, 2.2f, 5), new Vector3(-5, 2.2f, -5), new Vector3(-8, 1.1f, 8));
                    break;
                case Map.Orbit:
                    Place(Vector3.up, new Vector3(0, 0, 18), new Vector3(0, 0, -18), new Vector3(18, 0, 0));
                    break;
                case Map.Saffron:
                    Place(Vector3.zero, new Vector3(-20, 1.8f, 11.8f), new Vector3(20, 0, -10.5f), new Vector3(19.5f, 0, 1));
                    break;
            }
        }

        static void PlaceOnGrid(Transform parent, UserMap map)
        {
            var sites = new List<Vector3>();
            var starts = new List<Vector3>();
            var frontier = new Queue<int>();
            var seen = new bool[map.Count];
            for (int i = 0; i < map.Count; i++)
            {
                if (map.cells[i] != Tile.Spawn) continue;
                seen[i] = true;
                frontier.Enqueue(i);
                starts.Add(map.Center(i) + Vector3.up * map.Top(i));
            }
            // Hand-edited boards can include unreachable decorative islands.
            // Search out from the spawn tiles using ordinary jumps only.
            while (frontier.Count > 0)
            {
                int i = frontier.Dequeue();
                if (map.cells[i] == Tile.Floor || map.cells[i] == Tile.Step)
                    sites.Add(map.Center(i) + Vector3.up * map.Top(i));
                void Visit(int k)
                {
                    if (seen[k] || map.cells[k] == Tile.Void || map.cells[k] == Tile.Wall ||
                        Mathf.Abs(map.Top(k) - map.Top(i)) > UserMap.Rise + .01f) return;
                    seen[k] = true;
                    frontier.Enqueue(k);
                }
                if (i % map.Side > 0) Visit(i - 1);
                if (i % map.Side < map.Side - 1) Visit(i + 1);
                if (i >= map.Side) Visit(i - map.Side);
                if (i + map.Side < map.Count) Visit(i + map.Side);
            }
            var chosen = new List<Vector3>();
            for (int j = 0; j < 4; j++)
            {
                // A small map may consist entirely of spawn cells. Delay those
                // rewards so the initial spawn draw never grants a free pickup.
                bool fallback = sites.Count == 0;
                var pool = fallback ? starts : sites;
                if (pool.Count == 0) break;
                float best = float.MinValue;
                int index = 0;
                for (int k = 0; k < pool.Count; k++)
                {
                    float score = -pool[k].sqrMagnitude;
                    if (chosen.Count > 0)
                    {
                        score = float.MaxValue;
                        foreach (var other in chosen) score = Mathf.Min(score, (other - pool[k]).sqrMagnitude);
                        if (!fallback)
                            foreach (var start in starts) score = Mathf.Min(score, 2 * (start - pool[k]).sqrMagnitude);
                    }
                    if (score > best) { best = score; index = k; }
                }
                ArenaPickup.Place(parent, (Reward)j, pool[index], fallback ? 5f : 0f);
                chosen.Add(pool[index]);
                pool.RemoveAt(index);
            }
        }
    }
}
