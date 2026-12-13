using UnityEngine;
using UnityEngine.UI;

namespace BlastBros
{
    // A private diorama above the arena. It never participates in the running match.
    internal sealed class MapViewport
    {
        readonly GameObject studio;
        readonly Camera camera;
        readonly RenderTexture target;
        readonly RectTransform view;
        struct Visual
        {
            public GameObject root;
            public Tile kind;
            public int height;
            public Bounds column, prop;
        }

        readonly Transform[] outlines = new Transform[2];
        Visual[] cells = new Visual[0];
        UserMap grid;
        float HalfSize => (grid?.Side ?? UserMap.DefaultSide) * UserMap.CellSize * .5f;
        const float EmptyY = -1.7f;
        float yaw, pitch, zoom;
        Vector3 focus;
        int theme = -1;

        public MapViewport(RawImage image)
        {
            view = image.rectTransform;
            studio = new GameObject("Map preview");
            studio.SetActive(false);
            studio.transform.position = Vector3.up * 2400;
            camera = new GameObject("Builder camera").AddComponent<Camera>();
            camera.transform.SetParent(studio.transform, false);
            camera.orthographic = true;
            camera.nearClipPlane = .5f;
            camera.farClipPlane = 180;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(34, 32, 65, 255);
            camera.allowHDR = false;
            target = new RenderTexture(1536, 1104, 24) { name = "3D map", antiAliasing = 2 };
            image.texture = camera.targetTexture = target;
            for (int i = 0; i < outlines.Length; i++)
            {
                var ring = new GameObject("Brush outline").transform;
                ring.SetParent(studio.transform, false);
                for (int j = 0; j < 4; j++)
                {
                    var turn = Quaternion.Euler(0, j * 90, 0);
                    var part = MeshUtil.Part(PrimitiveType.Cube, ring, i == 0 ? Palette.Sun : Palette.Accent,
                        turn * new Vector3(0, 0, 1.87f), new Vector3(3.95f, .12f, .22f), turn.eulerAngles, .002f);
                    if (part.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
                }
                outlines[i] = ring;
                ring.gameObject.SetActive(false);
            }
        }

        public void Open()
        {
            studio.SetActive(true);
            Reset(false);
        }

        public void Close()
        {
            Highlight(-1, false);
            studio.SetActive(false);
        }

        public void Dispose()
        {
            if (camera) camera.targetTexture = null;
            if (studio) Object.Destroy(studio);
            if (target) { target.Release(); Object.Destroy(target); }
        }

        public void Reset(bool top)
        {
            yaw = top ? 0 : 40;
            pitch = top ? 90 : 55;
            focus = Vector3.up * 1.25f;
            zoom = 1;
            Position();
        }

        public void Zoom(float factor)
        {
            zoom = Mathf.Clamp(zoom * factor, .72f, 3.75f * grid.Side / UserMap.DefaultSide);
            Position();
        }

        public void Drag(Vector2 delta, bool pan)
        {
            if (pan)
            {
                var turn = Quaternion.Euler(0, yaw, 0);
                float scale = camera.orthographicSize * 2 / view.rect.height;
                focus -= turn * new Vector3(delta.x, 0, delta.y / Mathf.Sin(pitch * Mathf.Deg2Rad)) * scale;
                focus.x = Mathf.Clamp(focus.x, -HalfSize, HalfSize);
                focus.z = Mathf.Clamp(focus.z, -HalfSize, HalfSize);
            }
            else
            {
                yaw += delta.x * .31f;
                pitch = Mathf.Clamp(pitch - delta.y * .26f, 21, 90);
            }
            Position();
        }

        void Position()
        {
            float angle = yaw * Mathf.Deg2Rad;
            float half = HalfSize * (Mathf.Abs(Mathf.Sin(angle)) + Mathf.Abs(Mathf.Cos(angle)));
            float elevation = pitch * Mathf.Deg2Rad;
            float bounds = Mathf.Max(half / target.width * target.height, half * Mathf.Sin(elevation) + 5 * Mathf.Cos(elevation));
            camera.orthographicSize = (bounds + 1.7f) / zoom;
            camera.transform.localRotation = Quaternion.Euler(pitch, yaw, 0);
            // An orthographic pan only needs to move across the image plane.
            // Keep both ends of the longest diagonal inside the clip planes.
            Vector3 forward = camera.transform.forward;
            float depth = Mathf.Max(57, half * Mathf.Cos(elevation) + 13);
            camera.transform.localPosition = Vector3.ProjectOnPlane(focus, forward) - forward * depth;
        }

        public void Sync(UserMap map)
        {
            bool resized = cells.Length != map.Count;
            if (resized)
            {
                // Reuse meshes in the shared center. Their world positions stay fixed.
                var next = new Visual[map.Count];
                for (int i = 0; i < cells.Length; i++)
                {
                    int dest = UserMap.Remap(i, grid.Side, map.Side);
                    if (dest >= 0) next[dest] = cells[i];
                    else Remove(cells[i].root);
                }
                cells = next;
            }
            grid = map;
            if (resized)
            {
                Highlight(-1, false);
                zoom = 1;
                focus = Vector3.up * 1.25f;
                Position();
            }
            for (int i = 0; i < cells.Length; i++) Draw(map, i);
            theme = map.theme;
        }

        static void Remove(GameObject root)
        {
            if (!root) return;
            root.SetActive(false);
            Object.Destroy(root);
        }

        public void Draw(UserMap map, int index)
        {
            Tile tile = map.cells[index];
            ref var visual = ref cells[index];
            if (visual.root && visual.kind == tile && visual.height == map.levels[index] &&
                (theme == map.theme || tile == Tile.Void)) return;
            Remove(visual.root);
            var cell = visual.root = new GameObject("Cell");
            cell.transform.SetParent(studio.transform, false);
            visual.kind = tile;
            visual.height = map.levels[index];
            Vector3 p = map.Center(index);
            bool empty = tile == Tile.Void;
            float top = empty ? EmptyY : map.Top(index);
            if (empty)
            {
                var go = MeshUtil.Part(PrimitiveType.Cube, cell.transform, new Color32(75, 73, 119, 255),
                    p + Vector3.up * (EmptyY - .06f), new Vector3(3.84f, .12f, 3.84f), Vector3.zero, 0);
                if (go.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
            }
            else Arenas.DrawPreviewCell(cell, map, index);

            // Picking uses the actual elevated columns, including their exposed sides.
            var center = p + Vector3.up * ((top - 2) * .5f);
            visual.column = new Bounds(center, new Vector3(UserMap.CellSize, top + 2, UserMap.CellSize));
            if (tile == Tile.Crate)
                visual.prop = new Bounds(p + Vector3.up * (top + .675f), new Vector3(1.9f, 1.35f, 1.9f));
            if (tile == Tile.Spawn)
                visual.prop = new Bounds(p + new Vector3(-.12f, top + 2.38f, .56f), new Vector3(1.8f, 1.1f, .2f));
        }

        public int Pick(Vector2 screen)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(view, screen, null, out var point) ||
                !view.rect.Contains(point)) return -1;
            Vector2 uv = Rect.PointToNormalized(view.rect, point);
            var ray = camera.ViewportPointToRay(uv);
            ray.origin -= studio.transform.position;
            int best = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].column.IntersectRay(ray, out float t) && t < nearest) { best = i; nearest = t; }
                if ((cells[i].kind == Tile.Crate || cells[i].kind == Tile.Spawn) &&
                    cells[i].prop.IntersectRay(ray, out t) && t < nearest) { best = i; nearest = t; }
            }
            return best;
        }

        public int Mirror(int index) => index + grid.Side - 1 - 2 * (index % grid.Side);

        public void Highlight(int index, bool mirrored)
        {
            for (int n = 0; n < outlines.Length; n++)
            {
                int id = n == 0 || index < 0 ? index : Mirror(index);
                bool show = id >= 0 && (n == 0 || mirrored && id != index);
                var ring = outlines[n];
                if (show != ring.gameObject.activeSelf) ring.gameObject.SetActive(show);
                if (show) ring.localPosition = grid.Center(id) + Vector3.up * (cells[id].column.max.y + .115f);
            }
        }
    }
}
