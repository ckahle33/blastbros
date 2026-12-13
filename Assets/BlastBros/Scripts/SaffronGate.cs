using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    internal sealed partial class Arenas
    {
        sealed partial class Layout
        {
            // Saffron Gate is a floating market. West climbs to a rooftop court,
            // east runs under a gallery, and the two pads meet above the main gate.
            readonly Color sand = new Color32(236, 207, 161, 255);
            readonly Color plaster = new Color32(238, 212, 173, 255);
            readonly Color adobe = new Color32(211, 151, 104, 255);
            readonly Color brick = new Color32(167, 104, 77, 255);
            readonly Color shade = new Color32(58, 63, 79, 255);
            readonly Color cedar = new Color32(117, 72, 54, 255);
            readonly Color gold = new Color32(232, 170, 71, 255);
            readonly Color rust = new Color32(193, 73, 50, 255);
            readonly Color jade = new Color32(39, 126, 133, 255);
            readonly Color ivory = new Color32(255, 240, 196, 255);

            void SaffronGate()
            {
                zenith = new Color32(76, 157, 195, 255);
                previewScale = 1.16f;
                var art = new MarketArt();

                art.Box(brick, new Vector3(0, -5, 0), new Vector3(48, 1, 34));
                art.Box(adobe, new Vector3(0, -6, 0), new Vector3(40, 1, 28));
                Floor("Market street", 0, 0, 0, 30, 44, 4.5f, brick, sand);
                for (int s = -1; s <= 1; s += 2)
                {
                    Floor("Outer lane", 21 * s, 0, 0, 12, 38, 4.5f, brick, sand);
                    art.Box(adobe, new Vector3(0, -1, s * 22), new Vector3(30, .45f, .15f));
                    art.Box(adobe, new Vector3(s * 27, -1, 0), new Vector3(.15f, .45f, 38));
                    // Two open approaches to the bridge, with room to run past the pad.
                    Pad(s * 2.4f, s * 15, 0, new Vector3(-s * 1.8f, 19, -s * 11.8f));
                    Spawn(-s * 4.5f, s * 18.5f);
                    Spawn(s * 12, s * 18);
                    Spawn(-s * 11, s * 3.6f);
                    Spawn(s * 19, s * 14);
                    Spawn(s * 23, -s * 10, s < 0 ? 1.8f : 0);
                    Spawn(s * 3, -s * 7);

                    Tower(art, 24 * s, 15 * s, s > 0 ? jade : rust);
                    Palm(art, 22 * s, 17 * s, 0, s);
                    PackingCase(art, -s * 4.5f, s * 12, 0);
                    PackingCase(art, s * 12, s * 15.8f, 0);
                }

                // A is reached from the open long lane or from the back street.
                Floor("A terrace", -20.5f, 12.5f, 1.8f, 13, 13, 1.8f, adobe, plaster);
                for (int i = 0; i < 6; i++)
                {
                    float h = (i + 1) * .3f;
                    Floor("Long steps", -20, 1.05f + i * .9f, h, 6, .9f, h, adobe, sand);
                    Floor("Back steps", -9.05f - i * .9f, 17.2f, h, .9f, 3.6f, h, adobe, sand);
                }
                PackingCase(art, -23, -6.8f, 0);
                PackingCase(art, -23, -4.7f, 0);
                PackingCase(art, -23, -5.75f, 1.25f);
                PackingCase(art, -16.5f, 8.3f, 1.8f);
                PackingCase(art, -17, 15.4f, 1.8f);
                PackingCase(art, 16.5f, -12, 0);
                PackingCase(art, 16.5f, -14.1f, 0);
                PackingCase(art, 16.5f, -13, 1.25f);
                PackingCase(art, 23.7f, -6, 0);
                Court(art, new Vector3(-20.2f, 1.8f, 11.8f), true);
                Court(art, new Vector3(20.2f, 0, -10.5f), false);
                Palm(art, -25, 17, 1.8f, 1);
                Palm(art, 24.5f, -16.5f, 0, -1);

                // Four short blocks divide the side routes from mid. Each ends
                // well before the crossing so bots can change lanes at either end.
                Shop(art, -10, -10.6f, 5.6f, 8, 4, rust);
                Shop(art, 10, 11, 6, 7, 4.4f, jade);
                Shop(art, -10, 10.4f, 6, 7.2f, 3.9f, rust);
                Shop(art, 10, -10.8f, 6, 6, 3.3f, jade);
                // Jumpable ledges on both courts lead onto the adjacent shops.
                Floor("A balcony", -13.8f, 11, 2.85f, 1.6f, 4.2f, 1.05f, brick, plaster);
                for (int i = 0; i < 2; i++)
                    Floor("B balcony", 10, -17.1f + 2.2f * i, 1.1f * (i + 1), 5, 2.2f, 1.1f * (i + 1), adobe, plaster);

                Gate(art);
                Gallery(art);
                Skyline(art);
                art.Build(this);
            }

            void Gate(MarketArt art)
            {
                Floor("Gate walk", 0, 0, 6.1f, 15, 5, .9f, adobe, ivory);
                Arch(art, 0, 0, 3.3f, 2.35f, 2.7f, 5.2f, 4.9f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = 5.4f * s;
                    Color fabric = s < 0 ? rust : jade;
                    Floor("Gate pier", x, 0, 5.2f, 4.2f, 5, 5.2f, plaster, plaster);
                    art.Box(adobe, new Vector3(x, .33f, 0), new Vector3(4.27f, .66f, 5.08f));
                    art.Box(brick, new Vector3(x, 4.85f, 0), new Vector3(4.38f, .24f, 5.14f));
                    art.Box(fabric, new Vector3(x, 5.52f, 0), new Vector3(4.3f, .33f, 5.12f));
                    for (int face = -1; face <= 1; face += 2)
                    {
                        var center = new Vector3(x, 2.62f, face * 2.57f);
                        art.Box(fabric, center, new Vector3(2.4f, 2.85f, .14f));
                        Letter(art, center + new Vector3(0, .23f, face * .09f), Quaternion.Euler(0, face < 0 ? 0 : 180, 0), s < 0);
                        for (int d = -1; d <= 1; d += 2)
                            art.Box(ivory, center + new Vector3(0, -.99f + d * .15f, face * .09f),
                                new Vector3(.62f, .11f, .04f), Quaternion.Euler(0, 0, -d * s * 29));
                    }
                    // The two studded doors stand open against the inside of the arch.
                    var door = new Vector3(s * 3.14f, 1.5f, 0);
                    Floor("Cedar door", door.x, 0, 3, .32f, 4.6f, 3, cedar, cedar);
                    for (int j = -3; j <= 3; j++)
                        art.Box(j % 2 == 0 ? brick : cedar, door + new Vector3(-s * .16f, 0, j * .64f), new Vector3(.09f, 2.96f, .61f));
                    for (int j = -1; j <= 1; j++)
                    {
                        art.Box(shade, door + new Vector3(-s * .24f, j * 1.12f, 0), new Vector3(.1f, .18f, 4.65f));
                        for (int k = -2; k <= 2; k++)
                            art.Box(gold, door + new Vector3(-s * .31f, j * 1.12f, k * .85f), Vector3.one * .11f);
                    }
                    Bunting(art, new Vector3(-10, 5.7f, 9 * s), new Vector3(10, 5.9f, 9 * s));
                }
            }

            void Gallery(MarketArt art)
            {
                // An open side passage halfway along the covered route leads to mid.
                Floor("Gallery roof", 19.5f, 1, 4.65f, 9, 10, .65f, adobe, plaster);
                Floor("Gallery outer wall", 23.25f, 1, 4, 1.5f, 10, 4, plaster, plaster);
                for (int s = -1; s <= 1; s += 2)
                {
                    Floor("Gallery column", 15.75f, 1 + s * 3.5f, 4, 1.5f, 3, 4, plaster, plaster);
                    Arch(art, 19.5f, 1 + s * 4.4f, 3, 2.32f, 1.55f, 4, 1.18f);
                    art.Box(jade, new Vector3(19.5f, 4.31f, 1 + s * 5), new Vector3(9, .25f, .13f));
                }
                // These stairs ascend from the north yard to the tunnel roof.
                for (int i = 0; i < 4; i++)
                    Floor("Gallery steps", 16.7f, 11.95f - 1.7f * i, (i + 1) * 1.16f, 3.4f, 1.7f, (i + 1) * 1.16f, adobe, sand);
                for (int i = -1; i <= 1; i++)
                {
                    art.Box(jade, new Vector3(22.48f, 1.85f, 1 + i * 2.6f), new Vector3(.05f, 1.4f, 1.4f), Quaternion.Euler(45, 0, 0));
                    art.Box(ivory, new Vector3(22.44f, 1.85f, 1 + i * 2.6f), new Vector3(.06f, .8f, .8f), Quaternion.Euler(45, 0, 0));
                }
            }

            void Shop(MarketArt art, float x, float z, float w, float d, float h, Color cloth)
            {
                Floor("Souk", x, z, h, w, d, h, x * z > 0 ? adobe : plaster, sand);
                art.Box(brick, new Vector3(x, .31f, z), new Vector3(w + .08f, .62f, d + .08f));
                art.Box(ivory, new Vector3(x, h - .26f, z), new Vector3(w + .25f, .25f, d + .25f));
                for (int face = -1; face <= 1; face += 2)
                {
                    float front = z + face * d / 2;
                    for (int i = -1; i <= 1; i++)
                    {
                        float u = x + i * 1.48f;
                        art.Box(shade, new Vector3(u, h - .99f, front), new Vector3(.68f, .95f, .1f));
                        art.Box(cloth, new Vector3(u, h - 1.54f, front), new Vector3(.93f, .14f, .31f));
                    }
                }
                float side = -Mathf.Sign(x);
                float wall = x + side * w / 2;
                art.Box(cedar, new Vector3(wall, 1.16f, z), new Vector3(.11f, 2.32f, 2.6f));
                for (int i = -4; i <= 4; i++)
                {
                    var c = i % 2 == 0 ? cloth : ivory;
                    art.Box(c, new Vector3(wall + side * .65f, 2.65f, z + i * .49f),
                        new Vector3(1.45f, .13f, .49f), Quaternion.Euler(0, 0, -side * 15));
                    art.Box(c, new Vector3(wall + side * 1.33f, 2.36f, z + i * .49f), new Vector3(.12f, .28f, .49f));
                }
            }

            void PackingCase(MarketArt art, float x, float z, float y)
            {
                Floor("Date crate", x, z, y + 1.25f, 2, 2, 1.25f, brick, adobe);
                for (int i = 0; i < 4; i++)
                {
                    var turn = Quaternion.Euler(0, i * 90, 0);
                    var origin = new Vector3(x, y + .625f, z) + turn * Vector3.forward * 1.01f;
                    for (int j = -1; j <= 1; j += 2)
                        art.Box(cedar, origin + Vector3.up * j * .51f, new Vector3(2, .15f, .06f), turn);
                    art.Box(adobe, origin, new Vector3(1.96f, .14f, .05f), turn * Quaternion.Euler(0, 0, 28));
                }
            }

            void Court(MarketArt art, Vector3 p, bool a)
            {
                var color = a ? rust : jade;
                art.Disc(color, p + Vector3.up * .012f, 7.4f, .02f);
                art.Disc(sand, p + Vector3.up * .025f, 6.92f, .02f);
                art.Box(color, p + Vector3.up * .04f, new Vector3(3.8f, .014f, 3.8f), Quaternion.Euler(0, 45, 0));
                Letter(art, p + Vector3.up * .066f, Quaternion.Euler(90, 0, 0), a, 1.55f);
            }

            void Letter(MarketArt art, Vector3 p, Quaternion turn, bool a, float scale = 1)
            {
                void Stroke(float x, float y, float w, float h, float angle = 0) =>
                    art.Box(ivory, p + turn * new Vector3(x, y, 0) * scale, new Vector3(w * scale, h * scale, .035f),
                        turn * Quaternion.Euler(0, 0, angle));
                if (a)
                {
                    Stroke(-.32f, 0, .3f, 1.76f, -21);
                    Stroke(.32f, 0, .3f, 1.76f, 21);
                    Stroke(0, -.19f, .9f, .28f);
                }
                else
                {
                    Stroke(-.47f, 0, .31f, 1.7f);
                    for (int i = -1; i <= 1; i++) Stroke(-.06f, i * .71f, 1.04f, .28f);
                    for (int i = -1; i <= 1; i += 2) Stroke(.45f, i * .36f, .31f, .65f);
                }
            }

            // A curved opening with the visible underside and collision built from
            // the same profile. Only stone above the opening is solid.
            void Arch(MarketArt art, float x, float z, float half, float spring, float rise, float top, float depth)
            {
                const int count = 14;
                var v = new List<Vector3>();
                var triangles = new List<int>();
                void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    int n = v.Count;
                    v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                    triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
                    triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 3);
                }
                Vector3 Point(int i)
                {
                    float t = Mathf.PI * i / count;
                    return new Vector3(x - half * Mathf.Cos(t), spring + rise * Mathf.Sin(t), z - depth / 2);
                }
                var back = Vector3.forward * depth;
                for (int i = 0; i < count; i++)
                {
                    var a = Point(i);
                    var b = Point(i + 1);
                    var c = new Vector3(b.x, top, b.z);
                    var d = new Vector3(a.x, top, a.z);
                    Quad(a, d, c, b);
                    Quad(a + back, b + back, c + back, d + back);
                    Quad(a, b, b + back, a + back);
                    var turn = Quaternion.FromToRotation(Vector3.right, b - a);
                    var keystone = (a + b) * .5f + turn * Vector3.up * .145f;
                    var size = new Vector3((b - a).magnitude * 1.04f, .36f, .19f);
                    var color = i % 2 == 0 ? ivory : adobe;
                    art.Box(color, keystone, size, turn);
                    art.Box(color, keystone + back, size, turn);
                }
                var mesh = new Mesh { name = "Arch" };
                mesh.SetVertices(v);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                InstallMesh(root.transform, mesh, plaster).AddComponent<MeshCollider>().sharedMesh = mesh;
            }

            void Tower(MarketArt art, float x, float z, Color tile)
            {
                Floor("Lookout", x, z, 7, 4, 4, 7, adobe, adobe);
                Floor("Cornice", x, z, 7.35f, 4.4f, 4.4f, .35f, plaster, plaster);
                for (int j = 0; j < 4; j++)
                {
                    var turn = Quaternion.Euler(0, j * 90, 0);
                    for (int i = -1; i <= 1; i++)
                        art.Box(shade, new Vector3(x, 5.65f, z) + turn * new Vector3(i, 0, 2), new Vector3(.51f, 1.45f, .1f), turn);
                }
                art.Box(tile, new Vector3(x, 4.52f, z), new Vector3(4.12f, .32f, 4.12f));
                var dome = MeshUtil.Primitive(PrimitiveType.Sphere, root.transform, MaterialCache.Toon(tile, .002f), "Dome");
                dome.transform.localPosition = new Vector3(x, 7.4f, z);
                dome.transform.localScale = Vector3.one * 4;
                art.Box(gold, new Vector3(x, 9.7f, z), new Vector3(.11f, 1.4f, .11f));
                art.Ball(gold, new Vector3(x, 10.25f, z), Vector3.one * .5f);
            }

            void Palm(MarketArt art, float x, float z, float y, int tilt)
            {
                Floor("Date palm", x, z, y + 5, .6f, .6f, 5, cedar, cedar);
                var crown = new Vector3(x, y + 5, z);
                for (int i = 0; i < 9; i++)
                {
                    var turn = Quaternion.Euler(0, i * 40 + tilt * 12, 0);
                    Color leaf = i % 2 == 0 ? new Color32(65, 135, 100, 255) : new Color32(115, 158, 85, 255);
                    float lift = i % 3 * .28f;
                    art.Box(leaf, crown + turn * new Vector3(0, .25f + lift / 2, .8f), new Vector3(.57f, .18f, 1.93f),
                        turn * Quaternion.Euler(-16 - lift * 29, 0, 0));
                    art.Box(leaf, crown + turn * new Vector3(0, .1f + lift, 2.02f), new Vector3(.52f, .15f, 1.54f),
                        turn * Quaternion.Euler(35, 0, 0));
                }
                art.Ball(gold, crown - Vector3.up * .25f, Vector3.one * .86f);
            }

            void Bunting(MarketArt art, Vector3 from, Vector3 to)
            {
                art.Box(cedar, from - Vector3.up, new Vector3(.12f, 2.2f, .12f));
                art.Box(cedar, to - Vector3.up, new Vector3(.12f, 2.2f, .12f));
                Vector3 start = from;
                for (int i = 1; i <= 16; i++)
                {
                    float t = i / 16f;
                    var end = Vector3.Lerp(from, to, t) - Vector3.up * (4 * t * (1 - t) * 1.2f);
                    var p = (start + end) / 2;
                    art.Box(cedar, p, new Vector3((end - start).magnitude, .044f, .044f), Quaternion.FromToRotation(Vector3.right, end - start));
                    art.Box(i % 3 == 0 ? rust : i % 3 == 1 ? gold : jade, p - Vector3.up * .34f, new Vector3(.52f, .52f, .04f), Quaternion.Euler(0, 0, 45));
                    start = end;
                }
            }

            // Distant floating districts are silhouette only and never catch a fall.
            void Skyline(MarketArt art)
            {
                Color haze = new Color32(207, 173, 146, 255);
                Color limestone = new Color32(235, 210, 177, 255);
                for (int i = 0; i < 11; i++)
                {
                    var spin = Quaternion.Euler(0, i * 360f / 11, 0);
                    Vector3 p = spin * Vector3.forward * (124 + i % 3 * 15);
                    p.y = -19 - i % 4 * 3;
                    art.Box(haze, p - Vector3.up * 6, new Vector3(34, 12, 24), spin);
                    art.Box(haze, p - Vector3.up * 16, new Vector3(22, 9, 17), spin);
                    for (int j = -2; j <= 2; j++)
                    {
                        float h = 6 + (i * 7 + j * 3 + 11) % 9;
                        var b = p + spin * new Vector3(j * 6, h / 2, j % 2 * 4);
                        art.Box(j % 2 == 0 ? limestone : haze, b, new Vector3(6, h, 8), spin);
                    }
                    float height = 18 + (i * 3) % 11;
                    art.Box(limestone, p + Vector3.up * (height / 2), new Vector3(6, height, 6), spin);
                    art.Box(haze, p + Vector3.up * (height - .25f), new Vector3(6.6f, .6f, 6.6f), spin);
                    art.Ball(i % 2 == 0 ? jade : brick, p + Vector3.up * height, new Vector3(6, 7, 6));
                    art.Box(haze, p + Vector3.up * (height + 4), new Vector3(.36f, 4, .36f), spin);
                }
            }

            List<Mesh> masonry;

            GameObject InstallMesh(Transform parent, Mesh mesh, Color color)
            {
                masonry ??= new List<Mesh>();
                masonry.Add(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = MaterialCache.Toon(color, 0);
                return go;
            }

            public void ReleaseMeshes()
            {
                if (masonry == null) return;
                foreach (var mesh in masonry) Object.Destroy(mesh);
                masonry.Clear();
            }

            // Group the small static details by color instead of keeping hundreds
            // of renderers and temporary colliders active during the match.
            sealed class MarketArt
            {
                readonly Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                readonly Mesh sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                readonly Mesh cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
                readonly Dictionary<Color, List<CombineInstance>> batches = new Dictionary<Color, List<CombineInstance>>();

                void Add(Mesh part, Color color, Vector3 p, Vector3 size, Quaternion rotation)
                {
                    if (!batches.TryGetValue(color, out var batch))
                        batches[color] = batch = new List<CombineInstance>();
                    batch.Add(new CombineInstance { mesh = part, transform = Matrix4x4.TRS(p, rotation, size) });
                }

                public void Box(Color c, Vector3 p, Vector3 size, Quaternion? turn = null) =>
                    Add(cube, c, p, size, turn ?? Quaternion.identity);
                public void Ball(Color c, Vector3 p, Vector3 size) => Add(sphere, c, p, size / 2, Quaternion.identity);
                public void Disc(Color c, Vector3 p, float width, float height) =>
                    Add(cylinder, c, p, new Vector3(width, height, width) / 2, Quaternion.identity);

                public void Build(Layout layout)
                {
                    foreach (var pair in batches)
                    {
                        var mesh = new Mesh { name = "Market trim" };
                        mesh.CombineMeshes(pair.Value.ToArray());
                        layout.InstallMesh(layout.root.transform, mesh, pair.Key);
                    }
                }
            }
        }
    }
}
