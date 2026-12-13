using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    // Each layout owns its geometry, jump pads and spawn points. Only the chosen
    // layout participates in physics. The original arena remains authored in the scene.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed partial class Arenas
    {
        internal enum Map { Island, Tides, Sundae, Orbit, Saffron }
        internal readonly struct Info
        {
            public readonly string name, hint;
            public readonly Color color;
            public Info(string name, string hint, Color color)
            {
                this.name = name;
                this.hint = hint;
                this.color = color;
            }
        }

        public static readonly Info[] Maps = {
            new Info("Sky Island", "Storm the keep or hop to a corner tower.", Palette.FloorDark),
            new Info("Twin Tides", "Cross three bridges between the docks.", Palette.SkyHorizon),
            new Info("Sundae Summit", "Climb the cake or bounce to the top.", Palette.SkyBottom),
            new Info("Orbit Plaza", "Race the outer loop. Mind the gaps!", Palette.PlatformDark),
            new Info("Saffron Gate", "Climb to A or cut through the B tunnel.", new Color32(237, 192, 139, 255))
        };

        const string Preference = "BlastBros.Arena.v2";
        readonly Layout[] layouts = new Layout[Maps.Length + UserMap.Slots];
        readonly UserMap[] saved = new UserMap[UserMap.Slots];
        public UserMap Saved(int slot) => saved[slot];
        public string Name => Index < Maps.Length ? Maps[Index].name : saved[Index - Maps.Length].name;
        readonly Material originalSky, sky;
        readonly Color fog;
        public int Index { get; private set; }
        public Transform[] Spawns => layouts[Index].spawns;
        public float PreviewScale => layouts[Index].previewScale;

        public Arenas(GameObject island, Transform[] spawns)
        {
            layouts[0] = new Layout(island, spawns);
            originalSky = RenderSettings.skybox;
            fog = RenderSettings.fogColor;
            if (originalSky) sky = new Material(originalSky);
            for (int i = 0; i < saved.Length; i++) saved[i] = UserMap.Load(i);
            Select(LastSelection());
        }

        // The old picker stored custom maps at indices 4 through 7. Store them
        // as -1 through -4 so adding more built-in arenas can't change the slot.
        static int LastSelection()
        {
            int old = PlayerPrefs.GetInt("BlastBros.Arena", 0);
            int choice = PlayerPrefs.GetInt(Preference, old >= 4 ? 3 - old : old);
            return choice < 0 ? Maps.Length + (-1 - choice) : choice;
        }

        public void Replace(int slot, UserMap map)
        {
            int index = Maps.Length + slot;
            // Deactivate before deferred destruction so pads and collisions vanish now.
            if (Index == index) Select(0);
            if (layouts[index] != null) Object.Destroy(layouts[index].root);
            layouts[index] = null;
            saved[slot] = map;
            UserMap.Store(slot, map);
            if (map != null) Select(index);
            Remember();
        }

        public void Select(int index)
        {
            if (index == Index || index < 0 || index >= layouts.Length) return;
            var custom = index >= Maps.Length ? saved[index - Maps.Length] : null;
            if (index >= Maps.Length && custom == null) return;
            if (layouts[index] == null)
                layouts[index] = custom != null ? new Layout(custom) : new Layout((Map)index);
            Color tint = custom != null ? custom.Floor : Maps[index].color;
            layouts[Index].root.SetActive(false);
            Index = index;
            layouts[Index].root.SetActive(true);
            RenderSettings.fogColor = Index == 0 ? fog : Color.Lerp(Palette.SkyHorizon, tint, 0.55f);
            if (!sky) return;
            sky.SetColor("_TopColor", layouts[Index].zenith);
            sky.SetColor("_HorizonColor", RenderSettings.fogColor);
            sky.SetColor("_BottomColor", tint);
            RenderSettings.skybox = Index == 0 ? originalSky : sky;
        }

        public void Remember()
        {
            PlayerPrefs.SetInt(Preference, Index < Maps.Length ? Index : -1 - (Index - Maps.Length));
            PlayerPrefs.Save();
        }

        public void Dispose()
        {
            foreach (var layout in layouts) layout?.ReleaseMeshes();
            if (sky && RenderSettings.skybox == sky)
            {
                RenderSettings.skybox = originalSky;
                RenderSettings.fogColor = fog;
            }
            if (sky) Object.Destroy(sky);
        }

        // Build the same surfaces in a separate preview, without live pads or physics.
        internal static void DrawPreviewCell(GameObject parent, UserMap map, int index)
        {
            var preview = new Layout(parent, null);
            preview.BuildCell(map, index, true);
        }

        sealed partial class Layout
        {
            public readonly GameObject root;
            public readonly Transform[] spawns;
            public Color zenith = Palette.SkyTop;
            public float previewScale = 1f;
            readonly List<Transform> starts = new List<Transform>();

            public Layout(GameObject root, Transform[] spawns)
            {
                this.root = root;
                this.spawns = spawns;
            }

            public Layout(Map map)
            {
                root = new GameObject(Maps[(int)map].name);
                root.SetActive(false);
                switch (map)
                {
                    case Map.Tides: Docks(); break;
                    case Map.Sundae: Cake(); break;
                    case Map.Orbit: Circuit(); break;
                    case Map.Saffron: SaffronGate(); break;
                }
                spawns = starts.ToArray();
            }

            public Layout(UserMap map)
            {
                root = new GameObject(map.name);
                root.SetActive(false);
                zenith = Color.Lerp(Palette.SkyTop, map.Edge, .42f);
                for (int i = 0; i < map.Count; i++)
                {
                    if (map.cells[i] == Tile.Void) continue;
                    BuildCell(map, i, false);
                    // Only occupied cells affect the title camera, not empty borders.
                    var p = map.Center(i);
                    float span = 2 * Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) + UserMap.CellSize;
                    previewScale = Mathf.Max(previewScale, span / (UserMap.DefaultSide * UserMap.CellSize));
                }
                spawns = starts.ToArray();
            }

            public void BuildCell(UserMap map, int index, bool preview)
            {
                var pos = map.Center(index);
                float x = pos.x, z = pos.z, y = map.Top(index);
                Tile tile = map.cells[index];
                if (tile == Tile.Void) return;
                var surface = tile == Tile.Step ? Palette.PlatformDark : tile == Tile.Wall ? Palette.Shadow : map.Floor;
                float width = UserMap.CellSize - (preview ? .09f : 0);
                Floor(tile.ToString(), x, z, y, width, width, 2 + y,
                    tile == Tile.Step || tile == Tile.Wall ? Palette.PlatformSide : map.Edge, surface, preview: preview);
                if (tile == Tile.Spawn)
                {
                    if (!preview) Spawn(x, z, y);
                    else
                    {
                        // A bright landing spot and a pennant visible from the side.
                        pos.y = y;
                        Decor(PrimitiveType.Cylinder, Palette.Outfit[3], pos + Vector3.up * .08f, new Vector3(2.8f,.08f,2.8f));
                        Decor(PrimitiveType.Cube, Palette.Paper, pos + Vector3.up * .19f, new Vector3(1.65f,.05f,.38f));
                        Decor(PrimitiveType.Cube, Palette.Paper, pos + Vector3.up * .19f, new Vector3(.38f,.05f,1.65f));
                        Decor(PrimitiveType.Cylinder, Palette.Ink, pos + new Vector3(-.86f,1.45f,.56f), new Vector3(.12f,1.45f,.12f));
                        Decor(PrimitiveType.Cube, Palette.Outfit[3], pos + new Vector3(-.06f,2.39f,.56f), new Vector3(1.6f,1,.14f));
                    }
                }
                if (tile == Tile.Crate) Crate(x, z, y, preview);
                if (tile == Tile.Pad)
                {
                    var horizontal = Vector3.ClampMagnitude(new Vector3(-x, 0, -z) * .69f, 15f);
                    Pad(x, z, y, horizontal + Vector3.up * 16, preview);
                }
            }

            void Spawn(float x, float z, float floor = 0)
            {
                var point = new GameObject("Spawn " + starts.Count).transform;
                point.SetParent(root.transform, false);
                point.localPosition = new Vector3(x, floor + 0.1f, z);
                starts.Add(point);
            }

            // Positions refer to the walking surface. All sizes are full dimensions.
            void Floor(string name, float x, float z, float top, float width, float depth,
                float height, Color side, Color tile, bool round = false, bool preview = false)
            {
                var go = MeshUtil.Primitive(round ? PrimitiveType.Cylinder : PrimitiveType.Cube,
                    root.transform, MaterialCache.Toon(side, 0.003f), name);
                go.transform.localPosition = new Vector3(x, top - height / 2f, z);
                go.transform.localScale = new Vector3(width, round ? height / 2f : height, depth);
                if (preview) RemoveCollider(go);
                else if (round)
                {
                    // The default cylinder has a capsule collider with rounded ends.
                    RemoveCollider(go);
                    go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                }
                var tiles = new MaterialPropertyBlock();
                tiles.SetFloat("_Checker", 1);
                tiles.SetFloat("_CheckerScale", 1.5f);
                tiles.SetColor("_TileLight", tile);
                tiles.SetColor("_TileDark", Color.Lerp(tile, side, 0.16f));
                go.GetComponent<Renderer>().SetPropertyBlock(tiles);
            }

            static void RemoveCollider(GameObject go)
            {
                var collider = go.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
            }

            void Pad(float x, float z, float floor, Vector3 launch, bool preview = false)
            {
                var go = MeshUtil.Primitive(PrimitiveType.Cylinder, root.transform,
                    MaterialCache.Toon(Palette.Pad, 0.004f), "JumpPad");
                RemoveCollider(go);
                go.transform.localPosition = new Vector3(x, floor + 0.04f, z);
                go.transform.localScale = new Vector3(2.8f, 0.075f, 2.8f);
                if (!preview) go.AddComponent<JumpPad>().launchVelocity = launch;
                // Two chevrons show the direction of travel.
                float yaw = Mathf.Atan2(launch.x, launch.z) * Mathf.Rad2Deg;
                var rotation = Quaternion.Euler(0, yaw, 0);
                for (int i = 0; i < 2; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    var offset = rotation * new Vector3(s * 0.29f, 0.13f, 0.25f - i * 0.55f);
                    Decor(PrimitiveType.Cube, Palette.Paper, new Vector3(x, floor, z) + offset,
                        new Vector3(0.83f, 0.025f, 0.17f), new Vector3(0, yaw + s * 34, 0), 0);
                }
            }

            void Decor(PrimitiveType type, Color color, Vector3 pos, Vector3 size, Vector3 angles = default, float ink = 0.002f)
            {
                var go = MeshUtil.Primitive(type, root.transform, MaterialCache.Toon(color, ink), "Trim");
                RemoveCollider(go);
                go.transform.localPosition = pos;
                go.transform.localScale = size;
                go.transform.localEulerAngles = angles;
            }

            void Crate(float x, float z, float top = 0, bool preview = false)
            {
                Floor("Crate", x, z, top + 1.35f, 1.9f, 1.9f, 1.35f, Palette.Crate, Palette.FloorDark, preview: preview);
            }

            void Docks()
            {
                zenith = new Color32(48, 167, 198, 255);
                Color teal = new Color32(54, 141, 157, 255);
                Color mint = new Color32(185, 241, 222, 255);
                Color coral = Palette.Outfit[9];
                for (int i = -1; i <= 1; i++)
                {
                    Floor("Boardwalk", 0, i * 14, 0, 18, 6, 1.1f, Palette.Clay, Palette.FloorLight);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Decor(PrimitiveType.Cube, Palette.Crate, new Vector3(0, -0.22f, i * 14 + s * 3),
                            new Vector3(18, 0.34f, 0.16f));
                        Spawn(s * 15, i * 14);
                    }
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    Floor("Pier", s * 16, 0, 0, 14, 42, 2.4f, teal, mint);
                    Pad(s * 12, s * 8, 0, new Vector3(-s * 15, 18, 0));
                    Spawn(s * 19, -s * 9);
                    Spawn(s * 11, -s * 5);
                    Crate(s * 14, -s * 10);
                    Crate(s * 18, s * 12);
                    Crate(s * 5, -s * 14);

                    // Striped lighthouse with a golden lantern and a flared roof.
                    float x = s * 19, z = s * 3;
                    for (int i = 0; i < 4; i++)
                    {
                        var stripe = i % 2 == 0 ? coral : Palette.Paper;
                        Floor("Beacon", x, z, (i + 1) * 1.45f, 3.8f, 3.8f, 1.45f, stripe, stripe, true);
                    }
                    Floor("Gallery", x, z, 6.1f, 4.6f, 4.6f, 0.3f, Palette.Shadow, Palette.Paper, true);
                    Floor("Lantern", x, z, 7.6f, 2.5f, 2.5f, 1.5f, Palette.Sun, Palette.Paper, true);
                    Floor("Roof", x, z, 8, 3.5f, 3.5f, 0.4f, coral, coral, true);
                    Decor(PrimitiveType.Sphere, Palette.Sun, new Vector3(x, 8.3f, z), Vector3.one * 0.7f);

                    for (int i = -2; i <= 2; i++)
                        Decor(PrimitiveType.Cylinder, Palette.Clay, new Vector3(21 * s, -5, i * 9),
                            new Vector3(1.8f, 3.4f, 1.8f));
                }
                Spawn(0, 14);
                Spawn(0, -14);
            }

            void Cake()
            {
                zenith = new Color32(185, 134, 215, 255);
                Color frosting = new Color32(255, 150, 177, 255);
                Color sponge = new Color32(214, 141, 88, 255);
                Floor("Cake base", 0, 0, 0, 44, 44, 4, sponge, Palette.FloorLight, true);
                // Each step is low enough for a normal jump.
                for (int i = 1; i <= 3; i++)
                {
                    float d = 36 - i * 8;
                    Floor("Frosting", 0, 0, i * 1.1f, d, d, 1.1f, i == 2 ? sponge : frosting,
                        i == 2 ? Palette.FloorLight : Palette.SkyBottom, true);
                }
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI / 4f;
                    float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
                    if (i % 2 == 0)
                    {
                        Pad(x * 17, z * 17, 0, new Vector3(-x * 11, 16, -z * 11));
                        Spawn(x * 8, z * 8, 2.2f);
                    }
                    else
                    {
                        // Giant cupcakes along the outer rim break up long sight lines.
                        Floor("Cupcake", x * 17, z * 17, 2.1f, 3.5f, 3.5f, 2.1f, Palette.PlatformSide, Palette.Paper, true);
                        var scoop = MeshUtil.Primitive(PrimitiveType.Sphere, root.transform,
                            MaterialCache.Toon(i % 4 == 1 ? frosting : Palette.SkyHorizon), "Scoop");
                        scoop.transform.localPosition = new Vector3(x * 17, 2, z * 17);
                        scoop.transform.localScale = Vector3.one * 3.65f;
                        Decor(PrimitiveType.Sphere, Palette.Accent, new Vector3(x * 17, 3.95f, z * 17), Vector3.one * 0.75f);
                        Spawn(x * 12, z * 12, 1.1f);
                    }
                    float mid = angle + Mathf.PI / 8f;
                    Spawn(Mathf.Cos(mid) * 18, Mathf.Sin(mid) * 18);
                }
                for (int i = 0; i < 32; i++)
                {
                    float a = i * Mathf.PI / 16f;
                    Decor(PrimitiveType.Sphere, frosting, new Vector3(Mathf.Cos(a) * 21, -1.65f, Mathf.Sin(a) * 21),
                        new Vector3(4.8f, 2f, 4.8f));
                }
            }

            void Circuit()
            {
                zenith = new Color32(65, 58, 144, 255);
                Color navy = new Color32(69, 68, 131, 255);
                Color ice = new Color32(193, 228, 252, 255);
                Floor("Reactor", 0, 0, 0, 12, 12, 4, Palette.PlatformSide, Palette.PlatformLight);
                Floor("Podium", 0, 0, 1, 7, 7, 1, navy, Palette.Sun, true);

                for (int i = 0; i < 4; i++)
                {
                    // Four open quadrants separate the hub from the outside track.
                    var turn = Quaternion.Euler(0, i * 90, 0);
                    bool northSouth = i % 2 == 0;
                    var track = turn * new Vector3(0, 0, 18);
                    Floor("Outer track", track.x, track.z, 0, northSouth ? 44 : 8, northSouth ? 8 : 28,
                        2, navy, ice);
                    var spoke = turn * new Vector3(0, 0, 10);
                    Floor("Spoke", spoke.x, spoke.z, 0, northSouth ? 5 : 8, northSouth ? 8 : 5,
                        1, Palette.PlatformSide, Palette.PlatformLight);
                    Pad(spoke.x, spoke.z, 0, turn * new Vector3(12.5f, 16, 0));

                    var corner = turn * new Vector3(18, 0, 18);
                    Floor("Corner step", corner.x, corner.z, 1, 6, 6, 1, Palette.PlatformSide, Palette.PlatformLight);
                    Spawn(corner.x, corner.z, 1);
                    var start = turn * new Vector3(-6, 0, 18);
                    Spawn(start.x, start.z);
                    start = turn * new Vector3(4, 0, 4);
                    Spawn(start.x, start.z);

                    var post = turn * new Vector3(7, 0, 20);
                    Floor("Signal tower", post.x, post.z, 3.3f, 2.6f, 2.6f, 3.3f, navy, Palette.Pad);
                    Floor("Signal light", post.x, post.z, 3.7f, 2.8f, 2.8f, 0.4f, Palette.Pad, Palette.Paper);
                    Decor(PrimitiveType.Cube, Palette.Pad, turn * new Vector3(0, -0.5f, 22),
                        new Vector3(44, 0.35f, 0.15f), new Vector3(0, 90 * i, 0));

                    // Ringed planets are scenery, well outside the playable track.
                    var planet = turn * new Vector3(34, i % 2 == 0 ? 10 : -5, 48);
                    float diameter = i % 2 == 0 ? 12 : 8;
                    Decor(PrimitiveType.Sphere, i % 2 == 0 ? Palette.Outfit[9] : Palette.Pad, planet, Vector3.one * diameter);
                    Decor(PrimitiveType.Cylinder, Palette.Sun, planet, new Vector3(diameter * 1.7f, 0.12f, diameter * 1.7f),
                        new Vector3(15, 0, 23));
                }
            }
        }
    }
}
