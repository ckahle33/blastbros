using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlastBros
{
    // Comic-panel HUD and screens (title, pause, end), built from code with uGUI + TextMeshPro.
    // Every panel is a rounded paper card with an ink outline and an ink drop shadow, like a
    // comic-book caption box. Listens to GameLoop; never reaches into gameplay.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }
        public Font displayTypeface, labelTypeface;
        TMP_FontAsset displayFont, labelFont;

        RectTransform root, hudGroup;
        TextMeshProUGUI message;
        GameObject titlePanel, pausePanel, endPanel;
        TextMeshProUGUI endBanner, endStats;
        Locker locker;
        InputAction cancel;
        Image fade;
        readonly List<(TextMeshProUGUI t, Vector3 world, float age)> words = new List<(TextMeshProUGUI, Vector3, float)>();
        readonly Stack<TextMeshProUGUI> wordPool = new Stack<TextMeshProUGUI>();
        float messageAge = 99f;
        int lastShownSecond = -1;

        // Top: score card, timer badge, leader card.
        Image timerBadge;
        TextMeshProUGUI timer, myScore, myLabel, leadScore, leadLabel;
        RectTransform myPipRow, leadPipRow;
        readonly List<Image> myPips = new List<Image>(), leadPips = new List<Image>();
        // Kill feed chips.
        readonly List<(GameObject chip, TextMeshProUGUI text)> feed = new List<(GameObject, TextMeshProUGUI)>();
        // Bottom left: player card.
        RectTransform playerCard;
        RawImage portrait;
        TextMeshProUGUI nameTag, pct, knockback;
        int lastPct = -1;
        float shakeT;
        // Bottom center: rocket bar.
        TextMeshProUGUI rocketName;
        readonly List<(RectTransform rt, Image fill, Image cooldown)> slots = new List<(RectTransform, Image, Image)>();
        // Crosshair.
        CanvasGroup crossGroup;
        Image crossDot;

        GameLoop loop;

        void Awake()
        {
            Instance = this;
            displayFont = CreateFont(displayTypeface);
            labelFont = CreateFont(labelTypeface);
            Build();
        }

        static TMP_FontAsset CreateFont(Font source)
        {
            if (!source) return null;
            var font = TMP_FontAsset.CreateFontAsset(source);
            if (font) font.name = source.name + " SDF";
            return font;
        }

        void OnDestroy()
        {
            if (cancel != null) cancel.performed -= Cancel;
            locker?.Dispose();
            if (Instance == this) Instance = null;
            foreach (var material in inkMats.Values) Destroy(material);
            if (displayFont) Destroy(displayFont);
            if (labelFont) Destroy(labelFont);
        }

        void Start()
        {
            loop = GameLoop.Instance;
            locker = new Locker(this, loop, root, portrait);
            cancel = InputSystem.actions.FindAction("UI/Cancel");
            if (cancel != null) cancel.performed += Cancel;
            loop.StateChanged += OnState;
            loop.PauseChanged += OnPause;
            loop.RingedOut += OnRingOut;
            BuildPips(myPipRow, myPips, loop.ringOutGoal, Palette.Accent);
            BuildPips(leadPipRow, leadPips, loop.ringOutGoal, Palette.Sun);
            OnState(loop.State);
        }

        // ---------- comic UI kit ----------

        static Sprite round, circle;
        static Sprite Round => round != null ? round : (round = MakeRound(64, 22f, true));
        static Sprite Circle => circle != null ? circle : (circle = MakeRound(128, 64f, false));

        // A white antialiased rounded square (9-sliced) or circle, generated once.
        static Sprite MakeRound(int size, float radius, bool sliced)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "BB_UIRound" };
            float h = size / 2f, inner = h - radius;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - h) - inner, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - h) - inner, 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            var border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        // A comic card: fill color, ink outline, ink drop shadow.
        internal static Image Card(Transform parent, string name, Color fill, Vector2 anchor, Vector2 pos, Vector2 size,
            float ink = 4f, float drop = 6f, bool isCircle = false, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = isCircle ? Circle : Round;
            img.type = isCircle ? Image.Type.Simple : Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = false;
            if (ink > 0) { var o = go.AddComponent<Outline>(); o.effectColor = Palette.Ink; o.effectDistance = new Vector2(ink, ink); }
            if (drop > 0) { var s = go.AddComponent<Shadow>(); s.effectColor = Palette.Ink; s.effectDistance = new Vector2(drop, -drop); }
            return img;
        }

        // Which color a filled pip uses, per pip row.
        readonly Dictionary<RectTransform, Color> pipOn = new Dictionary<RectTransform, Color>();

        void BuildPips(RectTransform row, List<Image> pips, int count, Color on)
        {
            foreach (var p in pips) if (p) Destroy(p.gameObject);
            pips.Clear();
            const float d = 18f, gap = 5f;
            float w = count * d + (count - 1) * gap;
            for (int i = 0; i < count; i++)
            {
                var pip = Card(row, "Pip", Palette.Paper, new Vector2(0.5f, 0.5f), new Vector2(-w / 2 + d / 2 + i * (d + gap), 0), new Vector2(d, d), 2.5f, 0f, true);
                pips.Add(pip);
            }
            pipOn[row] = on;
        }

        void SetPips(RectTransform row, List<Image> pips, int n)
        {
            var on = pipOn.TryGetValue(row, out var c) ? c : Palette.Accent;
            for (int i = 0; i < pips.Count; i++) pips[i].color = i < n ? on : Palette.Paper;
        }

        // ---------- construction ----------

        void Build()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            if (!GetComponent<GraphicRaycaster>()) gameObject.AddComponent<GraphicRaycaster>();

            root = (RectTransform)transform;
            hudGroup = Rect("HUD", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            BuildCrosshair();
            BuildTop();
            BuildFeed();
            BuildPlayerCard();
            BuildRocketBar();

            message = Text(root, "", 110, new Vector2(0.5f, 0.62f), Vector2.zero, Palette.Sun);
            Ink(message, 0.28f);

            var pauseBtn = Button(hudGroup, "II", new Vector2(1f, 1f), new Vector2(-70, -62), new Vector2(84, 74), () => loop.SetPaused(true));
            pauseBtn.name = "PauseButton";

            // Title: the live arena is the backdrop.
            titlePanel = Panel("Title", 0.35f);
            var name = Text(titlePanel.transform, "BLAST BROS", 190, new Vector2(0.5f, 0.6f), Vector2.zero, Palette.Sun);
            name.enableAutoSizing = true;
            name.fontSizeMin = 60;
            name.fontSizeMax = 190;
            Ink(name, 0.3f);
            name.rectTransform.sizeDelta = new Vector2(1500, 260);
            name.rectTransform.anchoredPosition = new Vector2(0, 42);
            name.rectTransform.localRotation = Quaternion.Euler(0, 0, 4f);
            var tag = Card(titlePanel.transform, "Tagline", Palette.Paper, new Vector2(0.5f, 0.47f), Vector2.zero, new Vector2(760, 70));
            Ink(Text(tag.transform, "FIRST TO 10 RING-OUTS WINS", 34, new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Ink), 0f);
            Button(titlePanel.transform, "PLAY", new Vector2(0.5f, 0.27f), new Vector2(-177, 0), new Vector2(320, 100),
                () => { Sfx.PlayUI(Sfx.Ding); loop.StartRun(); }).name = "StartButton";
            LockerButton(titlePanel, new Vector2(0.5f, 0.27f), new Vector2(177, 0), new Vector2(320, 100));
            var controls = Card(titlePanel.transform, "Controls", Palette.Ink, new Vector2(0.5f, 0.08f),
                Vector2.zero, new Vector2(1350, 60), 0, 0);
            Text(controls.transform, "WASD move  ·  SPACE jump (hold to hop)  ·  CLICK fire  ·  1-7 / WHEEL rockets  ·  ESC pause", 27,
                new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Paper);

            pausePanel = Panel("Pause", 0.7f);
            Ink(Text(pausePanel.transform, "PAUSED", 120, new Vector2(0.5f, 0.65f), Vector2.zero, Palette.Sun), 0.28f);
            Button(pausePanel.transform, "RESUME", new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(380, 90), () => loop.SetPaused(false)).name = "ResumeButton";
            LockerButton(pausePanel, new Vector2(0.5f, 0.33f), Vector2.zero, new Vector2(380, 90));
            Button(pausePanel.transform, "RESTART", new Vector2(0.5f, 0.21f), Vector2.zero, new Vector2(380, 90), () => loop.Restart()).name = "RestartButton";

            endPanel = Panel("End", 0.7f);
            endBanner = Text(endPanel.transform, "", 150, new Vector2(0.5f, 0.64f), Vector2.zero, Palette.Sun);
            Ink(endBanner, 0.3f);
            var statsCard = Card(endPanel.transform, "Stats", Palette.Paper, new Vector2(0.5f, 0.46f), Vector2.zero, new Vector2(1100, 130));
            endStats = Text(statsCard.transform, "", 34, new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Ink);
            Ink(endStats, 0f);
            endStats.lineSpacing = 10f;
            endStats.rectTransform.sizeDelta = new Vector2(1060, 120);
            Button(endPanel.transform, "PLAY AGAIN", new Vector2(0.5f, 0.28f), new Vector2(-195, 0), new Vector2(370, 96), () => loop.Restart()).name = "PlayAgainButton";
            LockerButton(endPanel, new Vector2(0.5f, 0.28f), new Vector2(195, 0), new Vector2(340, 96));

            fade = new GameObject("Fade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fade.transform.SetParent(root, false);
            Stretch((RectTransform)fade.transform);
            fade.color = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0f);
            fade.raycastTarget = false;
        }

        void BuildCrosshair()
        {
            var g = Rect("Crosshair", hudGroup, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            crossGroup = g.gameObject.AddComponent<CanvasGroup>();
            crossGroup.blocksRaycasts = false;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                var tick = Card(g, "Tick", Palette.Paper, new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 21f, new Vector2(9, 20), 2.5f, 0f);
                tick.pixelsPerUnitMultiplier = 5f; // small corners for a small part
                tick.rectTransform.localRotation = Quaternion.Euler(0, 0, -i * 90f);
            }
            crossDot = Card(g, "Dot", Palette.Paper, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(13, 13), 2.5f, 0f, true);
        }

        void BuildTop()
        {
            var top = new Vector2(0.5f, 1f);
            timerBadge = Card(hudGroup, "TimerBadge", Palette.Sun, top, new Vector2(0, -92), new Vector2(150, 150), 5f, 7f, true);
            timer = Text(timerBadge.transform, "3:00", 58, new Vector2(0.5f, 0.5f), new Vector2(0, -2), Palette.Ink);
            Ink(timer, 0f);

            var mine = Card(hudGroup, "ScoreCard", Palette.Paper, top, new Vector2(-250, -88), new Vector2(290, 124));
            myLabel = CardLabel(mine.transform, "YEETS");
            myScore = CardNumber(mine.transform);
            myPipRow = PipRow(mine.transform);

            var lead = Card(hudGroup, "LeaderCard", Color.white, top, new Vector2(250, -88), new Vector2(290, 124));
            leadLabel = CardLabel(lead.transform, "FIRST TO 10");
            leadScore = CardNumber(lead.transform);
            leadPipRow = PipRow(lead.transform);
        }

        TextMeshProUGUI CardLabel(Transform card, string s)
        {
            var t = Text(card, s, 24, new Vector2(0.5f, 1f), new Vector2(0, -22), Palette.Ink);
            Ink(t, 0f);
            t.rectTransform.sizeDelta = new Vector2(270, 30);
            t.enableAutoSizing = true;
            t.fontSizeMin = 18;
            t.fontSizeMax = 24;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        TextMeshProUGUI CardNumber(Transform card)
        {
            var t = Text(card, "0", 56, new Vector2(0.5f, 0.5f), new Vector2(0, 2), Palette.Ink);
            Ink(t, 0f);
            return t;
        }

        static RectTransform PipRow(Transform card)
        {
            var row = Rect("Pips", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            row.anchoredPosition = new Vector2(0, 22);
            return row;
        }

        void BuildFeed()
        {
            for (int i = 0; i < 4; i++)
            {
                var chip = Card(hudGroup, "FeedChip", Palette.Paper, new Vector2(1f, 1f), new Vector2(-40, -150 - i * 58), new Vector2(200, 46), 3f, 4f, false, new Vector2(1f, 0.5f));
                chip.pixelsPerUnitMultiplier = 1.6f;
                var layout = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(18, 18, 6, 6);
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                var fit = chip.gameObject.AddComponent<ContentSizeFitter>();
                fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var t = Text(chip.transform, "", 24, new Vector2(1f, 0.5f), Vector2.zero, Palette.Ink, TextAlignmentOptions.Right);
                Ink(t, 0f);
                t.characterSpacing = 1;
                chip.gameObject.SetActive(false);
                feed.Add((chip.gameObject, t));
            }
        }

        void BuildPlayerCard()
        {
            playerCard = Rect("PlayerCard", hudGroup, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            playerCard.pivot = Vector2.zero;
            playerCard.sizeDelta = new Vector2(620, 260);

            var frame = Card(playerCard, "Portrait", Palette.Paper, Vector2.zero, new Vector2(26, 30), new Vector2(144, 144), 5f, 7f, false, Vector2.zero);
            portrait = Rect("Outfit", frame.transform, Vector2.zero, Vector2.one, Vector2.one * 7, -Vector2.one * 7).gameObject.AddComponent<RawImage>();
            portrait.raycastTarget = false;

            var tagCard = Card(playerCard, "NameTag", Palette.Ink, Vector2.zero, new Vector2(188, 196), new Vector2(220, 40), 0f, 0f, false, Vector2.zero);
            tagCard.pixelsPerUnitMultiplier = 1.6f;
            nameTag = Text(tagCard.transform, "YOU", 24, new Vector2(0f, 0.5f), new Vector2(16, 0), Palette.Paper, TextAlignmentOptions.Left);
            Ink(nameTag, 0f);
            nameTag.rectTransform.sizeDelta = new Vector2(190, 36);
            nameTag.overflowMode = TextOverflowModes.Ellipsis;

            pct = Text(playerCard, "0%", 132, Vector2.zero, new Vector2(182, 118), Palette.Paper, TextAlignmentOptions.Left);
            Ink(pct, 0.3f);
            pct.characterSpacing = 0;

            var kb = Card(playerCard, "Knockback", Palette.Paper, Vector2.zero, new Vector2(188, 30), new Vector2(250, 40), 3f, 4f, false, Vector2.zero);
            kb.pixelsPerUnitMultiplier = 1.6f;
            knockback = Text(kb.transform, "KNOCKBACK x1.0", 22, new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Ink);
            Ink(knockback, 0f);
            knockback.rectTransform.sizeDelta = new Vector2(240, 36);
        }

        void BuildRocketBar()
        {
            int n = Rockets.All.Length;
            const float size = 92f, step = 106f;
            for (int i = 0; i < n; i++)
            {
                var def = Rockets.All[i];
                var slot = Card(hudGroup, "Slot" + (i + 1), Palette.Paper, new Vector2(0.5f, 0f), new Vector2((i - (n - 1) / 2f) * step, 72), new Vector2(size, size), 4f, 5f);
                var cd = new GameObject("Cooldown", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                cd.transform.SetParent(slot.transform, false);
                var cdrt = (RectTransform)cd.transform;
                cdrt.anchorMin = Vector2.zero; cdrt.anchorMax = Vector2.one;
                cdrt.offsetMin = new Vector2(7, 7); cdrt.offsetMax = new Vector2(-7, -7);
                cd.color = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.5f);
                cd.type = Image.Type.Filled;
                cd.fillMethod = Image.FillMethod.Vertical;
                cd.fillOrigin = (int)Image.OriginVertical.Bottom;
                cd.fillAmount = 0f;
                cd.raycastTarget = false;
                Card(slot.transform, "Icon", def.color, new Vector2(0.5f, 0.5f), new Vector2(4, -4), new Vector2(46, 46), 3.5f, 0f, true);
                var num = Text(slot.transform, (i + 1).ToString(), 22, new Vector2(0f, 1f), new Vector2(18, -18), Palette.Ink);
                Ink(num, 0f);
                num.rectTransform.sizeDelta = new Vector2(30, 28);
                slots.Add(((RectTransform)slot.transform, slot, cd));
            }
            rocketName = Text(hudGroup, "", 42, new Vector2(0.5f, 0f), new Vector2(0, 162), Palette.Sun);
            Ink(rocketName, 0.3f);
        }

        internal static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        internal TextMeshProUGUI Text(Transform parent, string s, float size, Vector2 anchor, Vector2 pos, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            var font = size >= 36 ? displayFont : labelFont;
            if (font) t.font = font;
            t.text = s;
            t.fontSize = size;
            t.fontStyle = font ? FontStyles.Normal : FontStyles.Bold;
            t.color = color;
            t.alignment = align;
            t.characterSpacing = 0;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            if (size >= 36 && color != Palette.Ink) Ink(t, 0.22f);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(align == TextAlignmentOptions.Left ? 0f : align == TextAlignmentOptions.Right ? 1f : 0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(1600, size * 1.4f);
            return t;
        }

        // Shared font materials with an ink outline and a small ink drop shadow, one per width.
        // (The project's font uses TMP's mobile SDF shader, which only draws outlines and
        // underlays with their keywords on; setting outlineWidth alone does nothing there.)
        readonly Dictionary<(TMP_FontAsset, float), Material> inkMats = new Dictionary<(TMP_FontAsset, float), Material>();

        void Ink(TextMeshProUGUI t, float width)
        {
            if (t.font == null) return;
            if (width <= 0f) { t.fontSharedMaterial = t.font.material; return; }
            if (!inkMats.TryGetValue((t.font, width), out var m) || m == null)
            {
                m = new Material(t.font.material) { name = "BB_Ink_" + width };
                m.EnableKeyword(ShaderUtilities.Keyword_Outline);
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
                m.SetColor(ShaderUtilities.ID_OutlineColor, Palette.Ink);
                m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                m.SetColor(ShaderUtilities.ID_UnderlayColor, Palette.Ink);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.28f);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.34f);
                m.SetFloat(ShaderUtilities.ID_UnderlayDilate, width);
                inkMats[(t.font, width)] = m;
            }
            t.fontSharedMaterial = m;
        }

        GameObject Panel(string name, float dim)
        {
            var rt = Rect(name, root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, dim);
            return rt.gameObject;
        }

        Button Button(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var img = Card(parent, "Button", Palette.Accent, anchor, pos, size, 4f, 7f);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            b.colors = colors;
            b.onClick.AddListener(() => Sfx.PlayUI(Sfx.Click));
            b.onClick.AddListener(onClick);
            var t = Text(img.transform, label, size.y * 0.5f, new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Paper);
            t.rectTransform.sizeDelta = size;
            return b;
        }

        void LockerButton(GameObject menu, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var button = Button(menu.transform, "LOCKER", anchor, pos, size, () => locker.Open(menu));
            button.name = "LockerButton";
            button.image.color = Palette.PlatformSide;
        }

        void Cancel(InputAction.CallbackContext context)
        {
            if (locker.IsOpen) locker.Close(false);
            else if (loop.State == RunState.Running) loop.SetPaused(!loop.Paused);
        }

        void OnRectTransformDimensionsChange()
        {
            if (locker != null && locker.IsOpen) locker.FitPanel();
        }

        // ---------- events ----------

        void OnState(RunState s)
        {
            titlePanel.SetActive(s == RunState.Ready);
            hudGroup.gameObject.SetActive(s == RunState.Running);
            pausePanel.SetActive(false);
            endPanel.SetActive(s == RunState.Won || s == RunState.Lost);
            StartCoroutine(Fade());

            if (s == RunState.Running)
            {
                Show("BLAST OFF!", Palette.Sun);
                foreach (var f in feed) { f.text.text = ""; f.chip.SetActive(false); }
                lastPct = -1;
                nameTag.text = loop.player.displayName.ToUpper();
                locker.RefreshPortrait();
            }
            if (s == RunState.Won || s == RunState.Lost)
            {
                messageAge = 99f;
                bool won = s == RunState.Won;
                endBanner.text = won ? "YOU WIN!" : "YEETED...";
                endBanner.color = won ? Palette.Sun : Palette.Accent;
                var p = loop.player;
                var lead = loop.Leader();
                endStats.text = $"YOUR RING-OUTS: {p.Score}     TIMES YOU FELL: {p.Falls}\n" +
                                (won ? "TOP BRO ON THE ISLAND" : $"{lead.displayName.ToUpper()} TOOK THE CROWN WITH {lead.Score}");
                StartCoroutine(Pop(endBanner.rectTransform, 0.35f));
                Sfx.PlayUI(won ? Sfx.Victory : Sfx.Defeat, 0.8f);
            }
        }

        void OnPause(bool paused)
        {
            pausePanel.SetActive(paused);
            hudGroup.gameObject.SetActive(!paused);
        }

        void OnRingOut(Bro victim, Bro credit)
        {
            if (loop.State != RunState.Running) return;
            string line = credit != null ? $"{credit.displayName} YEETED {victim.displayName}" : $"{victim.displayName} FELL OFF";
            for (int i = feed.Count - 1; i > 0; i--) feed[i].text.text = feed[i - 1].text.text;
            feed[0].text.text = line.ToUpper();
            foreach (var f in feed) f.chip.SetActive(f.text.text.Length > 0);
            if (credit == loop.player)
            {
                Show("RING OUT! +1", Palette.Sun);
                if (credit.Score < loop.ringOutGoal) Sfx.PlayUI(Sfx.Ding, 0.5f);
            }
            else if (victim == loop.player) Show("YOU GOT YEETED!", Palette.Accent);
        }

        public void Show(string text, Color color)
        {
            message.text = text;
            message.color = color;
            messageAge = 0f;
        }

        public void Word(Vector3 world, string text, Color color)
        {
            if (locker != null && locker.IsOpen) return;
            var t = wordPool.Count > 0 ? wordPool.Pop() : Text(root, "", 60, new Vector2(0.5f, 0.5f), Vector2.zero, color);
            t.gameObject.SetActive(true);
            t.text = text;
            Ink(t, 0.28f);
            t.color = Color.Lerp(color, Palette.Sun, 0.5f);
            t.rectTransform.localRotation = Quaternion.Euler(0, 0, Random.Range(-14f, 14f));
            words.Add((t, world + Vector3.up * 1.2f, 0f));
        }

        IEnumerator Fade()
        {
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.3f)
            {
                var c = fade.color; c.a = 1f - Ease.OutQuad(t); fade.color = c;
                yield return null;
            }
            var e = fade.color; e.a = 0; fade.color = e;
        }

        static IEnumerator Pop(RectTransform rt, float duration)
        {
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / duration)
            {
                rt.localScale = Vector3.one * Ease.OutBack(t);
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        // ---------- per frame ----------

        void Update()
        {
            if (loop == null) return;

            if (hudGroup.gameObject.activeSelf) UpdateHud();

            messageAge += Time.unscaledDeltaTime;
            float mk = messageAge / 1.4f;
            message.gameObject.SetActive(mk < 1f);
            if (mk < 1f)
            {
                float s = mk < 0.2f ? Ease.OutBack(mk / 0.2f) : 1f;
                message.rectTransform.localScale = Vector3.one * s;
                var c = message.color; c.a = mk > 0.75f ? 1f - (mk - 0.75f) / 0.25f : 1f; message.color = c;
            }

            var cam = Camera.main;
            for (int i = words.Count - 1; i >= 0; i--)
            {
                var (t, world, age) = words[i];
                age += Time.deltaTime;
                if (age > 0.8f || cam == null)
                {
                    t.gameObject.SetActive(false);
                    wordPool.Push(t);
                    words.RemoveAt(i);
                    continue;
                }
                words[i] = (t, world, age);
                Vector3 sp = cam.WorldToScreenPoint(world + Vector3.up * age * 1.2f);
                if (sp.z < 0) { t.gameObject.SetActive(false); continue; }
                t.gameObject.SetActive(true);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var local);
                t.rectTransform.localPosition = local;
                float dist = Vector3.Distance(cam.transform.position, world);
                float size = Mathf.Clamp(14f / Mathf.Max(1f, dist), 0.35f, 1.4f);
                float pop = age < 0.15f ? Ease.OutBack(age / 0.15f) : 1f;
                t.rectTransform.localScale = Vector3.one * size * pop;
                var c = t.color; c.a = age > 0.55f ? 1f - (age - 0.55f) / 0.25f : 1f; t.color = c;
            }
        }

        static Color PctColor(int pc) =>
            pc < 30 ? Palette.Paper : pc < 80 ? Palette.Sun : pc < 130 ? Palette.Outfit[5] : Palette.Accent;

        void UpdateHud()
        {
            var p = loop.player;
            int goal = loop.ringOutGoal;

            // Timer badge: turns hot pink for the last ten seconds.
            int secs = Mathf.CeilToInt(loop.TimeLeft);
            timer.text = $"{secs / 60}:{secs % 60:00}";
            bool low = secs <= 10;
            timerBadge.color = low ? Palette.Accent : Palette.Sun;
            timer.color = low ? Palette.Paper : Palette.Ink;
            timerBadge.rectTransform.localScale = Vector3.one * (low ? 1f + 0.08f * Mathf.Max(0f, 1f - (Mathf.Ceil(loop.TimeLeft) - loop.TimeLeft) * 3f) : 1f);
            if (low && secs != lastShownSecond && secs > 0) { lastShownSecond = secs; Sfx.PlayUI(Sfx.Tick, 0.5f); }

            // Score card and leader card.
            myScore.text = p.Score.ToString();
            myLabel.text = $"YEETS · {p.Falls} {(p.Falls == 1 ? "FALL" : "FALLS")}";
            SetPips(myPipRow, myPips, p.Score);
            var lead = loop.Leader();
            if (lead == null || lead.Score == 0)
            {
                leadLabel.text = $"FIRST TO {goal}";
                leadScore.text = "-";
                SetPips(leadPipRow, leadPips, 0);
            }
            else
            {
                leadLabel.text = "LEADER · " + (lead == p ? "YOU" : lead.displayName.ToUpper());
                leadScore.text = lead.Score.ToString();
                SetPips(leadPipRow, leadPips, lead.Score);
            }

            // Player card: damage %, knockback multiplier, a shake on every hit.
            int pc = Mathf.RoundToInt(p.Percent);
            if (pc != lastPct)
            {
                if (pc > lastPct && lastPct >= 0) shakeT = 0.35f;
                lastPct = pc;
                pct.color = PctColor(pc);
                knockback.text = $"KNOCKBACK x{1f + pc / 90f:0.0}";
            }
            pct.text = p.Alive ? pc + "%" : "---";
            float wobble = pc > 100 ? Mathf.Sin(Time.time * 30f) * 3f : 0f;
            pct.rectTransform.localRotation = Quaternion.Euler(0, 0, wobble);
            shakeT = Mathf.Max(0f, shakeT - Time.unscaledDeltaTime);
            float k = shakeT / 0.35f;
            playerCard.anchoredPosition = k > 0 ? new Vector2(Mathf.Sin(Time.unscaledTime * 70f), Mathf.Cos(Time.unscaledTime * 55f) * 0.5f) * 9f * k : Vector2.zero;

            // Rocket bar: selected slot pops up in sun yellow; its cooldown drains from the top.
            var def = Rockets.All[p.RocketIndex % Rockets.All.Length];
            float ready = Mathf.Clamp01(1f - (p.NextFireTime - Time.time) / def.cooldown);
            for (int i = 0; i < slots.Count; i++)
            {
                bool on = i == p.RocketIndex;
                var (rt, fill, cd) = slots[i];
                fill.color = on ? Palette.Sun : Palette.Paper;
                float s = Mathf.Lerp(rt.localScale.x, on ? 1.16f : 1f, Time.unscaledDeltaTime * 18f);
                rt.localScale = Vector3.one * s;
                cd.fillAmount = on ? 1f - ready : 0f;
            }
            rocketName.text = def.name.ToUpper();

            // Crosshair: dot in the rocket's color, faded while reloading.
            crossDot.color = def.color;
            crossGroup.alpha = ready >= 1f ? 1f : 0.4f;
        }
    }
}
