using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BlastBros
{
    // One miniature set for the comic cut-in. No changes to the gameplay
    // camera, the defeated fighter, the time scale or the player's input.
    internal sealed class YeetCam
    {
        readonly RectTransform overlay, bar;
        readonly TextMeshProUGUI credit;
        readonly RawImage view;
        readonly Camera chase;
        readonly RaycastHit[] hits = new RaycastHit[12];
        RenderTexture scene;
        Bro subject, rival;
        float heading;
        bool active;
        readonly RectTransform root, frame;
        readonly TextMeshProUGUI label, shout;
        readonly GameObject studio;
        readonly Camera lens;
        readonly RenderTexture target;
        readonly BroModel actor;
        readonly Transform face, burst;
        readonly Mesh rays;
        readonly Transform[] pupils = new Transform[2], brows = new Transform[2], whites = new Transform[2];
        readonly GameObject[] poses = new GameObject[3];
        readonly Transform[] mouths = new Transform[3];
        readonly Transform[] swirls = new Transform[2];
        readonly Transform[] drops = new Transform[3];
        int take = -1;
        float direction = -1;

        public YeetCam(Hud hud, RectTransform root)
        {
            this.root = root;
            Vector2 mid = Vector2.one * .5f;
            overlay = Hud.Rect("Local death cam", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            overlay.gameObject.SetActive(false);
            view = Hud.Rect("Action", overlay, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero)
                .gameObject.AddComponent<RawImage>();
            view.raycastTarget = false;
            chase = new GameObject("Death cam").AddComponent<Camera>();
            chase.enabled = false;
            chase.nearClipPlane = .08f;
            chase.farClipPlane = 500;
            chase.allowHDR = false;
            chase.fieldOfView = 57;
            chase.depth = -11;
            Hud.Rect("Top", overlay, new Vector2(0, 1), Vector2.one, new Vector2(0, -61), Vector2.zero)
                .gameObject.AddComponent<Image>().color = Palette.Ink;
            var top = hud.Text(overlay, "YEET CAM", 32, new Vector2(.5f, 1), new Vector2(0, -30), Palette.Sun);
            top.characterSpacing = 6;
            var strip = Hud.Rect("Bottom", overlay, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 100));
            strip.gameObject.AddComponent<Image>().color = Palette.Ink;
            credit = hud.Text(strip, "", 42, mid, new Vector2(0, 11), Palette.Paper);
            credit.rectTransform.sizeDelta = new Vector2(950, 65);
            credit.enableAutoSizing = true;
            credit.fontSizeMin = 23;
            credit.fontSizeMax = 42;
            credit.richText = false;
            bar = Hud.Rect("Respawn", strip, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 12));
            bar.pivot = new Vector2(0, .5f);
            bar.gameObject.AddComponent<Image>().color = Palette.Sun;
            frame = Hud.Card(overlay, "Yeet cam", Palette.Paper, mid, Vector2.zero,
                new Vector2(502, 342), 6, 9).rectTransform;
            var image = Hud.Rect("Close up", frame, Vector2.zero, Vector2.one,
                Vector2.one * 11, -Vector2.one * 11).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            var tag = Hud.Card(frame, "Victim", Palette.Ink, mid, new Vector2(-117, 158),
                new Vector2(232, 57), 0, 0);
            label = hud.Text(tag.transform, "YOU", 38, mid, Vector2.zero, Palette.Paper);
            label.rectTransform.sizeDelta = new Vector2(212, 51);
            label.enableAutoSizing = true;
            label.fontSizeMin = 21;
            label.fontSizeMax = 38;
            label.richText = false;
            shout = hud.Text(frame, "", 68, mid, new Vector2(111, -147), Palette.Sun);
            shout.rectTransform.sizeDelta = new Vector2(320, 84);
            shout.rectTransform.localRotation = Quaternion.Euler(0, 0, 8);

            studio = new GameObject("Yeet cam studio");
            studio.SetActive(false);
            studio.transform.SetPositionAndRotation(Vector3.up * 1050, Quaternion.Euler(0, 155, 0));
            actor = Child(studio.transform, "Double").gameObject.AddComponent<BroModel>();
            actor.enabled = false;
            face = Child(studio.transform, "Expressions");
            BuildFaces();
            burst = Child(studio.transform, "Speed lines");
            burst.localPosition = new Vector3(0, .93f, -1.2f);
            rays = BurstMesh();
            burst.gameObject.AddComponent<MeshFilter>().sharedMesh = rays;
            var renderer = burst.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial = MaterialCache.Toon(new Color32(255, 219, 125, 255), 0);
            lens = Child(studio.transform, "Close-up camera").gameObject.AddComponent<Camera>();
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color32(247, 142, 81, 255);
            lens.fieldOfView = 32;
            lens.nearClipPlane = .08f;
            lens.farClipPlane = 8;
            lens.allowHDR = false;
            lens.depth = -10;
            target = new RenderTexture(768, 512, 24) { name = "Yeet cam", antiAliasing = 2 };
            image.texture = lens.targetTexture = target;
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        // A radial fan behind the actor keeps the silhouette crisp as the camera moves.
        static Mesh BurstMesh()
        {
            const int count = 26;
            var v = new Vector3[3 * count];
            var indices = new int[v.Length];
            Vector3 Ray(float a) => new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            for (int i = 0; i < count; i++)
            {
                float a = 2 * Mathf.PI * i / count;
                v[3 * i] = Ray(a) * (.39f + .15f * (i % 3));
                v[3 * i + 1] = Ray(a - .06f) * 4;
                v[3 * i + 2] = Ray(a + .06f) * 4;
            }
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = new Mesh { name = "Yeet sunburst", vertices = v, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        static Transform Oval(Transform parent, Color color, float x, float y, float z, float w, float h, float d, float angle = 0)
        {
            return MeshUtil.Part(PrimitiveType.Sphere, parent, color, new Vector3(x, y, z), new Vector3(w, h, d),
                new Vector3(0, 0, angle), 0).transform;
        }

        static Transform Stroke(Transform parent, Color color, float x, float y, float z, float width, float thickness, float angle)
        {
            return MeshUtil.Part(PrimitiveType.Capsule, parent, color, new Vector3(x, y, z),
                new Vector3(thickness, width / 2, thickness), new Vector3(0, 0, 90 + angle), 0).transform;
        }

        void BuildFaces()
        {
            for (int i = 0; i < 3; i++)
            {
                poses[i] = Child(face, new[] { "Panic", "Dizzy", "Clenched" }[i]).gameObject;
                mouths[i] = Child(poses[i].transform, "Mouth");
            }
            for (int i = 0; i < 2; i++)
            {
                int s = i * 2 - 1;
                float x = s * .148f;
                whites[i] = Child(face, "Eye");
                whites[i].localPosition = new Vector3(x, .03f, 0);
                Oval(whites[i], Palette.Ink, 0, 0, 0, .307f, .35f, .132f);
                Oval(whites[i], Palette.Paper, 0, 0, .018f, .281f, .324f, .142f);
                pupils[i] = Oval(whites[i], Palette.Ink, 0, 0, .098f, .081f, .104f, .042f);
                Oval(pupils[i], Palette.Paper, .11f, .16f, .48f, .29f, .23f, .08f);
                swirls[i] = Child(whites[i], "Spiral");
                // Tapered comic spiral, built once and rotated around the eye.
                Vector3 previous = Vector3.zero;
                for (int j = 1; j <= 22; j++)
                {
                    float a = j * .51f;
                    Vector3 next = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (.0052f * j);
                    Vector3 p = (previous + next) * .5f;
                    Stroke(swirls[i], Palette.Ink, p.x, p.y, .101f, (next - previous).magnitude + .02f, .021f,
                        Mathf.Atan2(next.y - previous.y, next.x - previous.x) * Mathf.Rad2Deg);
                    previous = next;
                }
                brows[i] = Stroke(face, Palette.Ink, x, .215f, .062f, .16f, .035f, 0);
                Stroke(poses[2].transform, Palette.Ink, x, .092f, .019f, .194f, .046f, s * 34);
                Stroke(poses[2].transform, Palette.Ink, x, -.01f, .019f, .194f, .046f, -s * 34);
                for (int j = -1; j <= 1; j++)
                    Stroke(face, Palette.Accent, s * .273f + j * .032f, -.116f, -.01f, .063f, .015f, -24);
            }

            // A cavernous scream with two teeth and a bouncing tongue.
            var mouth = mouths[0];
            Oval(mouth, Palette.Ink, 0, 0, 0, .225f, .208f, .06f);
            Oval(mouth, Palette.Accent, 0, -.05f, .025f, .145f, .077f, .025f);
            for (int i = -1; i <= 1; i += 2)
                Oval(mouth, Palette.Paper, i * .034f, .064f, .031f, .061f, .053f, .019f);

            mouth = mouths[1];
            Oval(mouth, Palette.Ink, 0, 0, 0, .262f, .132f, .06f);
            Stroke(mouth, Palette.Ink, .025f, -.067f, .033f, .176f, .106f, -68);
            Stroke(mouth, Palette.Accent, .025f, -.067f, .048f, .151f, .083f, -68);
            Stroke(mouth, Palette.Outfit[9], .018f, -.067f, .09f, .08f, .012f, -68);

            mouth = mouths[2];
            Stroke(mouth, Palette.Ink, 0, 0, 0, .372f, .165f, 0);
            Stroke(mouth, Palette.Paper, 0, 0, .024f, .338f, .122f, 0);
            for (int j = -2; j <= 2; j++) Stroke(mouth, Palette.Ink, j * .061f, 0, .083f, .114f, .008f, 90);
            Stroke(mouth, Palette.Ink, 0, 0, .085f, .327f, .009f, 0);
            for (int i = 0; i < drops.Length; i++)
                drops[i] = Oval(face, Palette.SkyHorizon, 0, 0, 0, .042f, .097f, .052f);
        }

        public void Play(Bro local, Bro opponent)
        {
            subject = local;
            rival = opponent;
            active = true;
            take = (take + 1) % poses.Length;
            direction = -direction;
            heading = opponent.yaw;
            credit.text = "YEETED BY  " + rival.displayName.ToUpperInvariant();
            shout.text = take == 0 ? "AAAH!" : take == 1 ? "WHOA!" : "OOF!";
            // Detach the expression rig before the old portrait is recycled.
            face.SetParent(studio.transform, false);
            face.SetParent(actor.BuildPortrait(local.model.outfit), false);
            face.localPosition = new Vector3(0, .635f, .452f);
            for (int i = 0; i < poses.Length; i++) poses[i].SetActive(i == take);
            for (int i = 0; i < 2; i++)
            {
                pupils[i].gameObject.SetActive(take == 0);
                swirls[i].gameObject.SetActive(take == 1);
                whites[i].gameObject.SetActive(take != 2);
            }
            int height = Mathf.Clamp(Screen.height, 360, 900);
            int width = Mathf.RoundToInt(height * Mathf.Clamp(Screen.width / (float)Mathf.Max(1, Screen.height), .6f, 3f));
            if (!scene || scene.width != width || scene.height != height)
            {
                ReleaseScene();
                scene = new RenderTexture(width, height, 24) { name = "Death cam view" };
                view.texture = chase.targetTexture = scene;
            }
            Tick(false);
        }

        public void Tick(bool paused)
        {
            if (!active) return;
            if (!subject || subject.Alive) { Clear(); return; }
            if (paused) { Show(false); return; }
            Show(true);
            float t = Mathf.Max(0, Bro.RespawnDelay - subject.RespawnRemaining);
            TrackRival(t);
            Animate(t);
        }

        void Show(bool visible)
        {
            studio.SetActive(visible);
            overlay.gameObject.SetActive(visible);
            chase.enabled = visible;
        }

        void TrackRival(float t)
        {
            if (!rival || !rival.Alive || rival.Center.y < -3)
            {
                // A double ring-out can remove the camera target mid-shot.
                chase.transform.position = new Vector3(18, 24, 24);
                chase.transform.LookAt(Vector3.up);
                return;
            }
            heading = Mathf.LerpAngle(heading, rival.yaw, 1 - Mathf.Exp(-4 * Time.deltaTime));
            Vector3 focus = rival.Center + Vector3.up * .25f;
            var turn = Quaternion.Euler(0, heading, 0);
            Vector3 arm = turn * new Vector3(.75f, 2.25f, -5.4f);
            float distance = arm.magnitude;
            int n = Physics.SphereCastNonAlloc(focus, .19f, arm.normalized, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!hits[i].collider.GetComponentInParent<Bro>()) distance = Mathf.Min(distance, hits[i].distance - .06f);
            if (distance < 1.1f)
            {
                // In tight corners use the opponent's eye line.
                chase.transform.SetPositionAndRotation(rival.EyePosition, turn);
                return;
            }
            var pos = focus + arm.normalized * distance;
            var facing = Quaternion.LookRotation(focus - pos) * Quaternion.Euler(-4, -12 * Ease.OutQuad(t / .6f), 0);
            chase.transform.SetPositionAndRotation(pos, facing);
        }

        void Animate(float t)
        {
            float zoom = Ease.OutBack(t / .36f);
            float aside = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.24f, .72f, t));
            float exit = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Bro.RespawnDelay - .16f, Bro.RespawnDelay, t));
            float size = Mathf.Min(root.rect.width / 1920, root.rect.height / 1080);
            bar.localScale = new Vector3(Mathf.Clamp01(1 - t / Bro.RespawnDelay), 1, 1);
            frame.localScale = Vector3.one * size * Mathf.Lerp(2.02f, 1.17f, aside) * (1 - .24f * exit);
            frame.anchoredPosition = new Vector2(root.rect.width * (-.287f * aside - .48f * exit), size * (21 - 48 * aside));
            frame.localRotation = Quaternion.Euler(0, 0, -4 + 8 * (1 - zoom));
            shout.rectTransform.localScale = Vector3.one * Ease.OutBack((t - .12f) / .18f);
            actor.PosePortrait(t, direction);
            burst.localRotation = Quaternion.Euler(0, 0, t * 21 * direction);
            lens.transform.localPosition = new Vector3(0, .94f, 2.99f - .79f * zoom + .28f * aside);
            lens.transform.localRotation = Quaternion.Euler(0, 180, 0);
            float wobble = Mathf.Sin(t * 18);
            float surprise = Ease.OutBack(t / .2f);
            for (int i = 0; i < 2; i++)
            {
                int s = i * 2 - 1;
                float stretch = Mathf.Max(.14f, surprise + s * .064f * wobble);
                whites[i].localScale = new Vector3(.98f, stretch, 1);
                pupils[i].localPosition = new Vector3(s * (.052f * wobble - .035f),
                    .032f * Mathf.Cos(t * 14 + s * 1.2f), .096f);
                swirls[i].localRotation = Quaternion.Euler(0, 0, t * s * 440);
                brows[i].localPosition = new Vector3(s * .148f, .205f + .018f * s * wobble, .062f);
                brows[i].localRotation = Quaternion.Euler(0, 0, 90 + s * (take == 2 ? 24 : -21) + wobble * 7);
            }
            mouths[take].localPosition = new Vector3(.016f * wobble, -.192f, .065f);
            mouths[take].localRotation = Quaternion.Euler(0, 0, wobble * 8);
            mouths[take].localScale = new Vector3(1 + .06f * wobble, .38f + .61f * surprise + .12f * wobble, 1);
            for (int i = 0; i < drops.Length; i++)
            {
                int sign = i == 1 ? -1 : 1;
                float k = Mathf.Repeat(t * 2.1f + i * .33f, 1);
                drops[i].localPosition = new Vector3(sign * (.31f + .26f * k), .087f + .49f * k - .53f * k * k, .027f);
                drops[i].localRotation = Quaternion.Euler(0, 0, -sign * (40 + 70 * k));
                drops[i].localScale = new Vector3(.042f, .097f, .052f) * Mathf.Sin(k * Mathf.PI);
            }
        }

        public void Clear()
        {
            if (!active) return;
            active = false;
            Show(false);
            subject = rival = null;
        }

        void ReleaseScene()
        {
            if (chase) chase.targetTexture = null;
            if (scene) { scene.Release(); Object.Destroy(scene); }
        }

        public void Dispose()
        {
            ReleaseScene();
            if (chase) Object.Destroy(chase.gameObject);
            if (lens) lens.targetTexture = null;
            if (target) { target.Release(); Object.Destroy(target); }
            if (rays) Object.Destroy(rays);
            if (studio) Object.Destroy(studio);
            if (overlay) Object.Destroy(overlay.gameObject);
        }
    }
}
