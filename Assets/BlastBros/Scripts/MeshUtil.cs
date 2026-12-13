using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    // Primitive helpers and the shared toon materials.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MeshUtil
    {
        static Mesh cone;

        // A cone with its base at y = -0.5 and tip at y = +0.5, radius 0.5 (matches Unity primitives).
        public static Mesh Cone
        {
            get
            {
                if (cone != null) return cone;
                const int seg = 20;
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var tris = new List<int>();
                float slope = 0.5f; // radius / height for the side normal
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * 0.5f, -0.5f, Mathf.Sin(a0) * 0.5f);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * 0.5f, -0.5f, Mathf.Sin(a1) * 0.5f);
                    Vector3 n0 = new Vector3(Mathf.Cos(a0), slope, Mathf.Sin(a0)).normalized;
                    Vector3 n1 = new Vector3(Mathf.Cos(a1), slope, Mathf.Sin(a1)).normalized;
                    Vector3 nt = new Vector3(Mathf.Cos((a0 + a1) / 2), slope, Mathf.Sin((a0 + a1) / 2)).normalized;
                    int b = verts.Count;
                    verts.Add(p0); norms.Add(n0);
                    verts.Add(new Vector3(0, 0.5f, 0)); norms.Add(nt);
                    verts.Add(p1); norms.Add(n1);
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    b = verts.Count;
                    verts.Add(p0); norms.Add(Vector3.down);
                    verts.Add(p1); norms.Add(Vector3.down);
                    verts.Add(new Vector3(0, -0.5f, 0)); norms.Add(Vector3.down);
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                }
                cone = new Mesh { name = "BB_Cone" };
                cone.SetVertices(verts);
                cone.SetNormals(norms);
                cone.SetTriangles(tris, 0);
                cone.RecalculateBounds();
                return cone;
            }
        }

        public static void DestroySafe(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        public static GameObject Primitive(PrimitiveType type, Transform parent, Material mat, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static GameObject ConeObject(Transform parent, Material mat, string name = "Cone")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Cone;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // Visual-only part: a primitive with its collider removed.
        public static GameObject Part(PrimitiveType type, Transform parent, Color color, Vector3 pos, Vector3 scale, Vector3 euler = default, float outline = -1)
        {
            var go = Primitive(type, parent, MaterialCache.Toon(color, outline));
            DestroySafe(go.GetComponent<Collider>());
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            return go;
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MaterialCache
    {
        static readonly Dictionary<(Color, float), Material> toon = new Dictionary<(Color, float), Material>();
        static readonly Dictionary<(Color, Color), Material> puff = new Dictionary<(Color, Color), Material>();

        public static Material Toon(Color c, float outline = -1)
        {
            if (toon.TryGetValue((c, outline), out var m) && m != null) return m;
            m = new Material(GameLoop.Shaders.toon) { name = "BB_Toon_" + ColorUtility.ToHtmlStringRGB(c) };
            m.SetColor("_BaseColor", c);
            m.SetColor("_ShadowTint", Palette.ShadowFor(c));
            m.SetColor("_OutlineColor", Palette.Ink);
            if (outline >= 0) m.SetFloat("_OutlineWidth", outline);
            m.enableInstancing = true;
            toon[(c, outline)] = m;
            return m;
        }

        public static Material Puff(Color c, Color rim)
        {
            if (puff.TryGetValue((c, rim), out var m) && m != null) return m;
            m = new Material(GameLoop.Shaders.puff) { name = "BB_Puff_" + ColorUtility.ToHtmlStringRGB(c) };
            m.SetColor("_BaseColor", c);
            m.SetColor("_RimColor", rim);
            m.SetColor("_OutlineColor", Palette.Ink);
            m.enableInstancing = true;
            puff[(c, rim)] = m;
            return m;
        }

        public static void Clear() { toon.Clear(); puff.Clear(); }
    }
}
