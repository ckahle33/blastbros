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
    public partial class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }
        public Font displayTypeface, labelTypeface;
        TMP_FontAsset displayFont, labelFont;

        RectTransform root, hudGroup;
        TextMeshProUGUI message;
        GameObject titlePanel, pausePanel, endPanel;
        TextMeshProUGUI endBanner, endStats;
        Locker locker;
        SettingsPage settings;
        MapEditor editor;
        YeetCam yeetCam;
        Button arenasTab, customTab, playButton;
        bool customPage;
        InputAction cancel;
        Image fade;
        readonly List<(TextMeshProUGUI t, Vector3 world, float age)> words = new List<(TextMeshProUGUI, Vector3, float)>();
        readonly Stack<TextMeshProUGUI> wordPool = new Stack<TextMeshProUGUI>();
        float messageAge = 99f;
        int lastShownSecond = -1;

        // Top: score card, timer badge, leader card.
        Image timerBadge;
        TextMeshProUGUI timer, capLabel, myScore, myLabel, leadScore, leadLabel;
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
        TextMeshProUGUI rocketName, charge, buffs;
        Image purpleIcon;
        int speedSeconds = -1, shieldSeconds = -1;
        readonly List<(RectTransform rt, Image fill, Image cooldown)> slots = new List<(RectTransform, Image, Image)>();
        // Crosshair.
        CanvasGroup crossGroup;
        Image crossDot;

        GameLoop loop;

        void Awake()
        {
            if (DedicatedServer.Requested) { enabled = false; return; }
            Instance = this;
            Options.Load();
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
            editor?.Dispose();
            locker?.Dispose();
            yeetCam?.Dispose();
            if (Instance == this) Instance = null;
            foreach (var material in inkMats.Values) Destroy(material);
            if (displayFont) Destroy(displayFont);
            if (labelFont) Destroy(labelFont);
        }

        void Start()
        {
            loop = GameLoop.Instance;
            PickArena(loop.ArenaIndex);
            locker = new Locker(this, loop, root, portrait);
            cancel = InputSystem.actions.FindAction("UI/Cancel");
            if (cancel != null) cancel.performed += Cancel;
            loop.StateChanged += OnState;
            loop.PauseChanged += OnPause;
            loop.RingedOut += OnRingOut;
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

        // A match starts once per scene. For long matches ten dots show
        // fractional progress, so even a 100-point goal fits inside the card.
        void BuildPips(RectTransform row, List<Image> pips, Color on)
        {
            int count = Mathf.Min(loop.ringOutGoal, 10);
            const float d = 18f, gap = 5f;
            float w = count * d + (count - 1) * gap;
            for (int i = 0; i < count; i++)
            {
                var pip = Card(row, "Pip", Palette.Paper, new Vector2(0.5f, 0.5f), new Vector2(-w / 2 + d / 2 + i * (d + gap), 0), new Vector2(d, d), 2.5f, 0f, true);
                var fill = Card(pip.transform, "Progress", on, Vector2.one * .5f, Vector2.zero,
                    new Vector2(d, d), 0, 0, true);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.fillAmount = 0;
                pips.Add(fill);
            }
        }

        void SetPips(List<Image> pips, int score)
        {
            float progress = score * (float)pips.Count / loop.ringOutGoal;
            for (int i = 0; i < pips.Count; i++) pips[i].fillAmount = Mathf.Clamp01(progress - i);
        }

        // ---------- construction ----------

        // Keep a clear view of the live arena to the right of the menu.
        RectTransform titleLayout;
        TextMeshProUGUI arenaTitle, ruleLabel, pausedArena, fighterNumber;
        Button fewer, more, lowerCap, raiseCap;
        TMP_InputField scoreCap;
        readonly Button[] modes = new Button[4];
        readonly TextMeshProUGUI[] teamPoints = new TextMeshProUGUI[4];
        readonly List<(Image card, Image badge, TextMeshProUGUI number, TextMeshProUGUI name, TextMeshProUGUI hint, Button edit)> mapRows =
            new List<(Image, Image, TextMeshProUGUI, TextMeshProUGUI, TextMeshProUGUI, Button)>();

        void BuildTitle()
        {
            var mid = new Vector2(0.5f, 0.5f);
            titlePanel = Panel("Title", 0.08f);
            titleLayout = Rect("Picker", titlePanel.transform, mid, mid, Vector2.zero, Vector2.zero);
            titleLayout.sizeDelta = new Vector2(1920, 1080);
            var menu = Card(titleLayout, "Arena menu", Palette.Paper, mid, new Vector2(-588, 40),
                new Vector2(640, 852), 5, 10).transform;
            var name = Text(menu, "BLAST BROS", 103, mid, new Vector2(0, 338), Palette.Sun);
            Ink(name, 0.30f);
            name.rectTransform.localRotation = Quaternion.Euler(0, 0, 3f);
            name.rectTransform.sizeDelta = new Vector2(600, 140);
            name.enableAutoSizing = true;
            name.fontSizeMin = 70;
            name.fontSizeMax = 103;

            arenasTab = Button(menu, "ARENAS", mid, new Vector2(-200, 232), new Vector2(162, 53),
                () => ShowPage(false));
            customTab = Button(menu, "MY MAPS", mid, new Vector2(-5, 232), new Vector2(182, 53),
                () => ShowPage(true));
            var shuffle = Button(menu, "RANDOM", mid, new Vector2(195, 232), new Vector2(172, 53), () => {
                int count = Arenas.Maps.Length;
                PickArena(loop.ArenaIndex >= count ? Random.Range(0, count) :
                    (loop.ArenaIndex + Random.Range(1, count)) % count);
            });
            shuffle.image.color = Palette.Shadow;

            for (int i = 0; i < Arenas.Maps.Length; i++)
            {
                int index = i;
                var map = Arenas.Maps[i];
                var row = Card(menu, map.name, Color.white, mid, Vector2.zero,
                    new Vector2(564, 78), 3, 4);
                row.raycastTarget = true;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = row;
                var colors = button.colors;
                colors.highlightedColor = new Color(0.96f, 0.92f, 1f);
                colors.pressedColor = new Color(0.88f, 0.82f, 0.96f);
                button.colors = colors;
                button.onClick.AddListener(() => {
                    Sfx.PlayUI(Cue.Click);
                    if (customPage && loop.SavedMap(index) == null) EditMap(index);
                    else PickArena(customPage ? Arenas.Maps.Length + index : index);
                });
                var badge = Card(row.transform, "Badge", map.color, mid, new Vector2(-230, 0),
                    Vector2.one * 59, 3, 0, true);
                var number = Text(badge.transform, (i + 1).ToString("00"), 27, mid, Vector2.zero, Palette.Ink);
                var title = Text(row.transform, map.name, 38, mid, new Vector2(-179, 14), Palette.Ink, TextAlignmentOptions.Left);
                var hint = Text(row.transform, map.hint, 22, mid, new Vector2(-179, -18), Palette.Ink, TextAlignmentOptions.Left);
                hint.rectTransform.sizeDelta = new Vector2(448, 32);
                hint.enableAutoSizing = true;
                hint.fontSizeMin = 17;
                hint.fontSizeMax = 22;
                title.enableAutoSizing = true;
                title.fontSizeMin = 22;
                title.fontSizeMax = 38;
                var edit = Button(row.transform, "EDIT", mid, new Vector2(207, 0), new Vector2(106, 51),
                    () => EditMap(index));
                edit.image.color = Palette.Shadow;
                mapRows.Add((row, badge, number, title, hint, edit));
            }

            playButton = Button(menu, "PLAY", mid, new Vector2(-203, -336), new Vector2(156, 78), () => {
                if (customPage && loop.ArenaIndex < Arenas.Maps.Length) { EditMap(0); return; }
                CommitCap(scoreCap.text);
                Sfx.PlayUI(Cue.Start);
                loop.StartRun();
            });
            playButton.name = "StartButton";
            var online = Button(menu, "ONLINE", mid, new Vector2(-11, -336), new Vector2(189, 78), OpenNetwork);
            online.name = "OnlineButton";
            online.image.color = Palette.Shadow;
            LockerButton(titlePanel, mid, new Vector2(191, -336), new Vector2(180, 78), menu);

            SettingsButton(titlePanel, titleLayout, mid, new Vector2(804, 439), new Vector2(220, 70));
            arenaTitle = Text(titleLayout, "", 85, mid, new Vector2(342, 431), Palette.Sun);
            Ink(arenaTitle, 0.30f);
            arenaTitle.rectTransform.sizeDelta = new Vector2(654, 114);
            arenaTitle.enableAutoSizing = true;
            arenaTitle.fontSizeMin = 38;
            arenaTitle.fontSizeMax = 85;
            var tag = Card(titleLayout, "Rules", Palette.Paper, mid, new Vector2(342, 341),
                new Vector2(746, 57), 3, 4);
            ruleLabel = Text(tag.transform, "", 25, mid, Vector2.zero, Palette.Ink);
            ruleLabel.rectTransform.sizeDelta = new Vector2(712, 48);
            ruleLabel.enableAutoSizing = true;
            ruleLabel.fontSizeMin = 19;
            ruleLabel.fontSizeMax = 25;
            BuildMatchOptions(mid);
            var controls = Card(titleLayout, "Controls", Palette.Ink, mid, new Vector2(0, -465),
                new Vector2(1530, 62), 0, 0);
            Text(controls.transform, "WASD move  ·  SPACE jump (hold to hop)  ·  CLICK fire  ·  1-7 / WHEEL rockets  ·  ESC pause", 27,
                mid, Vector2.zero, Palette.Paper);
            FitTitle();
        }

        void FitTitle()
        {
            if (!titleLayout) return;
            float scale = Mathf.Min(root.rect.width / 1920f, root.rect.height / 1080f);
            titleLayout.localScale = Vector3.one * scale;
            if (networkCard) networkCard.localScale = Vector3.one * scale;
        }

        void BuildMatchOptions(Vector2 mid)
        {
            var bar = Card(titleLayout, "Match options", Palette.Paper, mid, new Vector2(337, -342),
                new Vector2(1130, 127), 4, 7).transform;
            var step = new Vector2(54, 54);
            Text(bar, "FIGHTERS", 22, mid, new Vector2(-447, 38), Palette.Ink);
            fighterNumber = Text(bar, "", 42, mid, new Vector2(-447, -13), Palette.Ink);
            fewer = Button(bar, "-", mid, new Vector2(-517, -12), step,
                () => ChangeMatch(-1, loop.TeamCount));
            more = Button(bar, "+", mid, new Vector2(-377, -12), step,
                () => ChangeMatch(1, loop.TeamCount));

            Text(bar, "SCORE CAP", 22, mid, new Vector2(-202, 38), Palette.Ink);
            lowerCap = Button(bar, "-", mid, new Vector2(-286, -12), step, () => ChangeCap(loop.ringOutGoal - 1));
            raiseCap = Button(bar, "+", mid, new Vector2(-118, -12), step, () => ChangeCap(loop.ringOutGoal + 1));
            lowerCap.name = "Lower score cap";
            raiseCap.name = "Raise score cap";
            lowerCap.image.color = raiseCap.image.color = Palette.Shadow;
            var box = Card(bar, "Score cap", Palette.FloorLight, mid, new Vector2(-202, -12),
                new Vector2(86, 55), 2, 0);
            box.raycastTarget = true;
            var viewport = Rect("Value", box.transform, Vector2.zero, Vector2.one, new Vector2(4, 0), new Vector2(-4, 0));
            viewport.gameObject.AddComponent<RectMask2D>();
            var value = Text(viewport, "", 37, mid, Vector2.zero, Palette.Ink);
            Stretch(value.rectTransform);
            scoreCap = box.gameObject.AddComponent<TMP_InputField>();
            scoreCap.targetGraphic = box;
            scoreCap.textViewport = viewport;
            scoreCap.textComponent = value;
            scoreCap.lineType = TMP_InputField.LineType.SingleLine;
            scoreCap.keyboardType = TouchScreenKeyboardType.NumberPad;
            scoreCap.characterValidation = TMP_InputField.CharacterValidation.Digit;
            scoreCap.characterLimit = 3;
            scoreCap.onEndEdit.AddListener(CommitCap);

            Text(bar, "MODE", 22, mid, new Vector2(237, 38), Palette.Ink);
            for (int i = 0; i < modes.Length; i++)
            {
                int teams = i == 0 ? 0 : i + 1;
                modes[i] = Button(bar, i == 0 ? "FFA" : teams + " TEAMS", mid,
                    new Vector2(i == 0 ? -7 : -16 + i * 160, -12), new Vector2(i == 0 ? 106 : 140, 54),
                    () => ChangeMatch(0, teams));
            }
        }

        void CommitCap(string text) => ChangeCap(int.TryParse(text, out int value) ? value : loop.ringOutGoal);

        void ChangeCap(int value)
        {
            if (!loop || loop.State != RunState.Ready) return;
            loop.SetScoreCap(value);
            RefreshRules();
        }

        void ChangeMatch(int delta, int teams)
        {
            loop.ConfigureMatch(loop.FighterCount + delta, teams);
            RefreshRules();
        }

        void RefreshRules()
        {
            scoreCap.SetTextWithoutNotify(loop.ringOutGoal.ToString());
            lowerCap.interactable = loop.ringOutGoal > GameLoop.MinScoreCap;
            raiseCap.interactable = loop.ringOutGoal < GameLoop.MaxScoreCap;
            fighterNumber.text = loop.FighterCount.ToString();
            fewer.interactable = loop.FighterCount > loop.MinimumFighters;
            more.interactable = loop.FighterCount < GameLoop.MaxFighters;
            fewer.image.color = more.image.color = Palette.Shadow;
            for (int i = 0; i < modes.Length; i++)
                modes[i].image.color = loop.TeamCount == (i == 0 ? 0 : i + 1) ? Palette.Accent : Palette.Shadow;
            if (customPage && loop.ArenaIndex < Arenas.Maps.Length)
            {
                ruleLabel.text = "Choose an empty slot to start building.";
                return;
            }
            int duration = Mathf.CeilToInt(loop.matchSeconds);
            string mode = "FREE FOR ALL";
            if (loop.TeamCount > 0)
            {
                mode = "";
                for (int i = 0; i < loop.TeamCount; i++)
                    mode += (i == 0 ? "" : "v") + ((loop.FighterCount + loop.TeamCount - i - 1) / loop.TeamCount);
            }
            string penalty = loop.TeamCount > 0 ? "   ·   UNASSISTED FALL -1" : "";
            ruleLabel.text = $"{mode}   ·   FIRST TO {loop.ringOutGoal}{penalty}   ·   {duration / 60}:{duration % 60:00}";
        }

        void EditMap(int slot)
        {
            // The grid is only needed when someone opens the builder.
            editor ??= new MapEditor(this, root, titlePanel, loop, ShowPage);
            editor.Open(slot);
        }

        void ShowPage(bool custom)
        {
            int count = Arenas.Maps.Length;
            if (!custom) { PickArena(loop.ArenaIndex < count ? loop.ArenaIndex : 0); return; }
            if (loop.ArenaIndex >= count) { PickArena(loop.ArenaIndex); return; }
            for (int i = 0; i < UserMap.Slots; i++)
                if (loop.SavedMap(i) != null) { PickArena(count + i); return; }
            RefreshPicker(true);
        }

        void PickArena(int index)
        {
            loop.SelectArena(index);
            RefreshPicker(loop.ArenaIndex >= Arenas.Maps.Length);
        }

        void RefreshPicker(bool custom)
        {
            customPage = custom;
            int active = loop.ArenaIndex;
            bool empty = custom && active < Arenas.Maps.Length;
            customTab.image.color = custom ? Palette.Accent : Palette.Shadow;
            arenasTab.image.color = !custom ? Palette.Accent : Palette.Shadow;
            playButton.GetComponentInChildren<TextMeshProUGUI>(true).text = empty ? "BUILD" : "PLAY";
            for (int i = 0; i < mapRows.Count; i++)
            {
                var row = mapRows[i];
                bool visible = !custom || i < UserMap.Slots;
                row.card.gameObject.SetActive(visible);
                if (!visible) continue;
                row.card.rectTransform.anchoredPosition = new Vector2(0, custom ? 135 - i * 111 : 145 - i * 93);
                row.card.rectTransform.sizeDelta = new Vector2(564, custom ? 92 : 78);
                var map = Arenas.Maps[i];
                var saved = custom ? loop.SavedMap(i) : null;
                bool selected = custom ? active == i + Arenas.Maps.Length : active == i;
                var tint = saved != null ? saved.Floor : map.color;
                row.card.color = selected ? tint : Color.white;
                row.badge.color = selected ? Palette.Ink : tint;
                row.number.color = selected ? Palette.Paper : Palette.Ink;
                row.number.text = custom && saved == null ? "+" : (i + 1).ToString("00");
                row.name.text = !custom ? map.name : saved != null ? saved.name : "Create map";
                row.name.rectTransform.sizeDelta = new Vector2(saved != null ? 315 : 442, 45);
                row.hint.rectTransform.sizeDelta = new Vector2(saved != null ? 315 : 448, 32);
                row.hint.text = !custom ? map.hint : saved == null ? "Empty slot " + (i + 1) :
                    $"{saved.Side}x{saved.Side}  /  {saved.Theme}  /  {saved.Spawns} spawns";
                row.edit.gameObject.SetActive(saved != null);
            }
            pausedArena.text = loop.ArenaName.ToUpperInvariant();
            arenaTitle.text = empty ? "MAP BUILDER" : pausedArena.text;
            RefreshRules();
        }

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

            BuildTitle();

            pausePanel = Panel("Pause", 0.7f);
            pausedArena = Text(pausePanel.transform, "", 42, new Vector2(0.5f, 0.78f), Vector2.zero, Palette.Paper);
            pauseRules = Text(pausePanel.transform, "", 24, new Vector2(.5f,.55f), Vector2.zero, Palette.Paper);
            pauseHeading = Text(pausePanel.transform, "PAUSED", 120, new Vector2(0.5f, 0.65f), Vector2.zero, Palette.Sun);
            Ink(pauseHeading, 0.28f);
            Button(pausePanel.transform, "RESUME", new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(380, 90), () => loop.SetPaused(false)).name = "ResumeButton";
            LockerButton(pausePanel, new Vector2(0.5f, 0.33f), Vector2.zero, new Vector2(380, 90));
            SettingsButton(pausePanel, pausePanel.transform, new Vector2(.5f, .21f), Vector2.zero, new Vector2(380, 90));
            Button(pausePanel.transform, "QUIT TO MENU", new Vector2(0.5f, 0.09f), Vector2.zero, new Vector2(380, 90), () => loop.Restart()).name = "RestartButton";

            endPanel = Panel("End", 0.7f);
            endBanner = Text(endPanel.transform, "", 150, new Vector2(0.5f, 0.64f), Vector2.zero, Palette.Sun);
            Ink(endBanner, 0.3f);
            var statsCard = Card(endPanel.transform, "Stats", Palette.Paper, new Vector2(0.5f, 0.46f), Vector2.zero, new Vector2(1100, 130));
            endStats = Text(statsCard.transform, "", 34, new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Ink);
            Ink(endStats, 0f);
            endStats.lineSpacing = 10f;
            endStats.rectTransform.sizeDelta = new Vector2(1060, 120);
            endStats.enableAutoSizing = true;
            endStats.fontSizeMin = 25;
            endStats.fontSizeMax = 34;
            Button(endPanel.transform, "PICK ARENA", new Vector2(0.5f, 0.28f), new Vector2(-195, 0), new Vector2(370, 96), () => loop.Restart()).name = "PlayAgainButton";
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
            timer = Text(timerBadge.transform, "3:00", 58, new Vector2(0.5f, 0.5f), new Vector2(0, 10), Palette.Ink);
            Ink(timer, 0f);
            capLabel = Text(timerBadge.transform, "", 19, Vector2.one * .5f, new Vector2(0, -33), Palette.Ink);

            var mine = Card(hudGroup, "ScoreCard", Palette.Paper, top, new Vector2(-250, -88), new Vector2(290, 124));
            myLabel = CardLabel(mine.transform, "YEETS");
            myScore = CardNumber(mine.transform);
            myPipRow = PipRow(mine.transform);

            var lead = Card(hudGroup, "LeaderCard", Color.white, top, new Vector2(250, -88), new Vector2(290, 124));
            leadLabel = CardLabel(lead.transform, "LEADER");
            leadScore = CardNumber(lead.transform);
            leadPipRow = PipRow(lead.transform);
            for (int i = 0; i < teamPoints.Length; i++)
            {
                var card = Card(hudGroup, "Team score", Color.Lerp(GameLoop.TeamColor(i), Palette.Paper, .35f),
                    top, Vector2.zero, new Vector2(157, 44), 3, 3);
                teamPoints[i] = Text(card.transform, "", 24, Vector2.one * .5f, Vector2.zero, Palette.Ink);
                card.gameObject.SetActive(false);
            }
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
                var icon = Card(slot.transform, "Icon", def.color, new Vector2(0.5f, 0.5f), new Vector2(4, -4), new Vector2(46, 46), 3.5f, 0f, true);
                if (i == Rockets.Clingy)
                {
                    purpleIcon = icon;
                    charge = Text(icon.transform, "", 24, Vector2.one * .5f, Vector2.zero, Palette.Paper);
                }
                var num = Text(slot.transform, (i + 1).ToString(), 22, new Vector2(0f, 1f), new Vector2(18, -18), Palette.Ink);
                Ink(num, 0f);
                num.rectTransform.sizeDelta = new Vector2(30, 28);
                slots.Add(((RectTransform)slot.transform, slot, cd));
            }
            rocketName = Text(hudGroup, "", 42, new Vector2(0.5f, 0f), new Vector2(0, 162), Palette.Sun);
            Ink(rocketName, 0.3f);
            buffs = Text(hudGroup, "", 30, new Vector2(.5f,0), new Vector2(0,219), Palette.Paper);
            Ink(buffs,.25f);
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

        internal Button Button(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size,
            UnityEngine.Events.UnityAction onClick, bool clickSound = true)
        {
            var img = Card(parent, "Button", Palette.Accent, anchor, pos, size, 4f, 7f);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            b.colors = colors;
            if (clickSound) b.onClick.AddListener(() => Sfx.PlayUI(Cue.Click));
            b.onClick.AddListener(onClick);
            var t = Text(img.transform, label, size.y * 0.5f, new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Paper);
            t.rectTransform.sizeDelta = size;
            return b;
        }

        void LockerButton(GameObject menu, Vector2 anchor, Vector2 pos, Vector2 size, Transform parent = null)
        {
            var button = Button(parent ? parent : menu.transform, "LOCKER", anchor, pos, size, () => locker.Open(menu));
            button.name = "LockerButton";
            button.image.color = Palette.PlatformSide;
        }

        void SettingsButton(GameObject menu, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var button = Button(parent, "SETTINGS", anchor, position, size, () => {
                settings ??= new SettingsPage(this, root);
                settings.Open(menu);
            });
            button.name = "SettingsButton";
            button.image.color = Palette.Shadow;
        }

        void Cancel(InputAction.CallbackContext context)
        {
            if (editor != null && editor.IsOpen) editor.Cancel();
            else if (settings != null && settings.IsOpen) settings.Close();
            else if (locker != null && locker.IsOpen) locker.Close(false);
            else if (networkPanel && networkPanel.activeSelf && loop.State == RunState.Ready) CloseNetwork();
            else if (loop.State == RunState.Running) loop.SetPaused(!loop.MenuOpen);
        }

        void OnRectTransformDimensionsChange()
        {
            FitTitle();
            if (editor != null && editor.IsOpen) editor.Fit();
            if (settings != null && settings.IsOpen) settings.Fit();
            if (locker != null && locker.IsOpen) locker.FitPanel();
        }

        // ---------- events ----------

        void OnState(RunState s)
        {
            if (s != RunState.Running) yeetCam?.Clear();
            titlePanel.SetActive(s == RunState.Ready);
            hudGroup.gameObject.SetActive(s == RunState.Running);
            pausePanel.SetActive(false);
            endPanel.SetActive(s == RunState.Won || s == RunState.Lost);
            StartCoroutine(Fade());

            if (s == RunState.Running)
            {
                if (networkPanel) networkPanel.SetActive(false);
                pausedArena.text = loop.ArenaName.ToUpperInvariant();
                if (loop.Network != null)
                {
                    pauseHeading.text = "MATCH LIVE";
                    pausePanel.transform.Find("LockerButton").gameObject.SetActive(false);
                    pausePanel.transform.Find("SettingsButton").gameObject.SetActive(false);
                    pausePanel.transform.Find("RestartButton").GetComponentInChildren<TextMeshProUGUI>().text =
                        loop.Network.Hosting ? "END MATCH" : "LEAVE MATCH";
                }
                BuildPips(myPipRow, myPips, Palette.Accent);
                BuildPips(leadPipRow, leadPips, Palette.Sun);
                capLabel.text = "GOAL " + loop.ringOutGoal;
                Show("BLAST OFF!", Palette.Sun);
                foreach (var f in feed) { f.text.text = ""; f.chip.SetActive(false); }
                lastPct = -1;
                nameTag.text = loop.TeamCount == 0 ? loop.player.displayName.ToUpper() : "YOU  /  " + GameLoop.TeamNames[loop.player.Team];
                for (int i = 0; i < loop.TeamCount; i++)
                {
                    var card = (RectTransform)teamPoints[i].transform.parent;
                    card.anchoredPosition = new Vector2((i - (loop.TeamCount - 1) * .5f) * 174, -206);
                    card.gameObject.SetActive(true);
                }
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
                if (loop.TeamCount > 0)
                {
                    string totals = "";
                    for (int i = 0; i < loop.TeamCount; i++)
                        totals += (i == 0 ? "" : "     ") + GameLoop.TeamNames[i] + " " + loop.TeamScore(i);
                    endStats.text = totals + $"\nYOUR SCORE  {p.Score}     YEETS  {p.Yeets}     FALLS  {p.Falls}     PENALTIES  {p.FallPenalties}";
                }
                StartCoroutine(Pop(endBanner.rectTransform, 0.35f));
                Sfx.PlayUI(won ? Cue.Victory : Cue.Defeat, 0.8f);
            }
        }

        TextMeshProUGUI pauseRules;

        void OnPause(bool paused)
        {
            if (paused) pauseRules.text = $"{loop.FighterCount} FIGHTERS   ·   FIRST TO {loop.ringOutGoal}   ·   SELF DAMAGE ON" +
                (loop.TeamCount > 0 ? "   ·   FRIENDLY FIRE ON   ·   UNASSISTED FALL -1" : "");
            yeetCam?.Tick(paused);
            pausePanel.SetActive(paused);
            hudGroup.gameObject.SetActive(!paused);
        }

        void OnRingOut(Bro victim, Bro credit)
        {
            if (loop.State != RunState.Running) return;
            bool penalty = !credit && loop.TeamCount > 0;
            string line = credit ? $"{credit.displayName} YEETED {victim.displayName}" :
                $"{victim.displayName} FELL OFF" + (penalty ? "  -1" : "");
            for (int i = feed.Count - 1; i > 0; i--) feed[i].text.text = feed[i - 1].text.text;
            feed[0].text.text = line.ToUpper();
            foreach (var f in feed) f.chip.SetActive(f.text.text.Length > 0);
            if (credit == loop.player)
            {
                Show("RING OUT! +1", Palette.Sun);
                if (loop.ScoreFor(credit) < loop.ringOutGoal) Sfx.PlayUI(Cue.Ding, 0.5f);
            }
            else if (victim == loop.player)
            {
                // A client sees only its own defeated character, never the
                // reactions of other players, teammates, or bots it rings out.
                if (credit && victim.model)
                {
                    yeetCam ??= new YeetCam(this, root);
                    yeetCam.Play(victim, credit);
                }
                else Show(penalty ? "FALL! -1" : "YOU FELL OFF!", Palette.Accent);
            }
        }

        public void Show(string text, Color color)
        {
            message.text = text;
            message.color = color;
            messageAge = 0f;
        }

        public void Word(Vector3 world, string text, Color color)
        {
            if (!loop || loop.State != RunState.Running || (locker != null && locker.IsOpen)) return;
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

            if (networkPanel && networkPanel.activeSelf) RefreshNetwork();
            if (editor != null && editor.IsOpen) editor.UpdateView();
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

        void LateUpdate()
        {
            if (loop) yeetCam?.Tick(loop.Paused);
        }

        static Color PctColor(int pc) =>
            pc < 30 ? Palette.Paper : pc < 80 ? Palette.Sun : pc < 130 ? Palette.Outfit[5] : Palette.Accent;

        void UpdateHud()
        {
            var p = loop.player;

            // Timer badge: turns hot pink for the last ten seconds.
            int secs = Mathf.CeilToInt(loop.TimeLeft);
            timer.text = $"{secs / 60}:{secs % 60:00}";
            bool low = secs <= 10;
            timerBadge.color = low ? Palette.Accent : Palette.Sun;
            timer.color = low ? Palette.Paper : Palette.Ink;
            timerBadge.rectTransform.localScale = Vector3.one * (low ? 1f + 0.08f * Mathf.Max(0f, 1f - (Mathf.Ceil(loop.TimeLeft) - loop.TimeLeft) * 3f) : 1f);
            if (low && secs != lastShownSecond && secs > 0) { lastShownSecond = secs; Sfx.PlayUI(Cue.Tick, 0.5f); }

            // Score card and leader card.
            myScore.text = p.Score.ToString();
            string stat = loop.TeamCount == 0 ? "YEETS" : "YOUR SCORE";
            myLabel.text = $"{stat} · {p.Falls} {(p.Falls == 1 ? "FALL" : "FALLS")}";
            SetPips(myPips, p.Score);
            var lead = loop.Leader();
            if (loop.TeamCount > 0)
            {
                for (int i = 0; i < loop.TeamCount; i++)
                    teamPoints[i].text = GameLoop.TeamNames[i] + "  " + loop.TeamScore(i);
                leadLabel.text = GameLoop.TeamNames[p.Team] + " TEAM";
                leadScore.text = loop.TeamScore(p.Team).ToString();
                SetPips(leadPips, loop.TeamScore(p.Team));
            }
            else if (lead == null || lead.Score == 0)
            {
                leadLabel.text = "LEADER";
                leadScore.text = "-";
                SetPips(leadPips, 0);
            }
            else
            {
                leadLabel.text = "LEADER · " + (lead == p ? "YOU" : lead.displayName.ToUpper());
                leadScore.text = lead.Score.ToString();
                SetPips(leadPips, lead.Score);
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
            float ready = Mathf.Clamp01(1f - (p.NextFireTime - Time.time) / Mathf.Max(.01f, p.LastCooldown));
            charge.text = p.HasClingy ? "1" : "0";
            purpleIcon.color = p.HasClingy ? Rockets.All[Rockets.Clingy].color : Palette.Shadow;
            int speed = Mathf.Max(0, Mathf.CeilToInt(p.SpeedUntil - Time.time));
            int shield = Mathf.Max(0, Mathf.CeilToInt(p.ShieldUntil - Time.time));
            if (speed != speedSeconds || shield != shieldSeconds)
            {
                speedSeconds = speed;
                shieldSeconds = shield;
                buffs.text = (speed > 0 ? $"SPEED  {speed}s" : "") +
                    (speed > 0 && shield > 0 ? "     /     " : "") + (shield > 0 ? $"SHIELD  {shield}s" : "");
            }
            for (int i = 0; i < slots.Count; i++)
            {
                bool on = i == p.RocketIndex;
                var (rt, fill, cd) = slots[i];
                fill.color = on ? Palette.Sun : i == Rockets.Clingy ? (p.HasClingy ? Palette.PlatformDark : new Color32(162,157,179,255)) : Palette.Paper;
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
