using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlastBros
{
    // Comic-panel HUD and screens (title, pause, end), built from code with uGUI + TextMeshPro.
    // Listens to GameLoop; never reaches into gameplay.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        RectTransform root, hudGroup;
        TextMeshProUGUI timer, goal, leader, pct, pctLabel, message, crosshair, rocketName;
        readonly List<TextMeshProUGUI> slots = new List<TextMeshProUGUI>();
        readonly List<TextMeshProUGUI> feed = new List<TextMeshProUGUI>();
        GameObject titlePanel, pausePanel, endPanel;
        TextMeshProUGUI titlePrompt, endBanner, endStats;
        Image fade;
        readonly List<(TextMeshProUGUI t, Vector3 world, float age)> words = new List<(TextMeshProUGUI, Vector3, float)>();
        readonly Stack<TextMeshProUGUI> wordPool = new Stack<TextMeshProUGUI>();
        float messageAge = 99f;
        int lastShownSecond = -1;

        GameLoop loop;

        void Awake()
        {
            Instance = this;
            Build();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            loop = GameLoop.Instance;
            loop.StateChanged += OnState;
            loop.PauseChanged += OnPause;
            loop.RingedOut += OnRingOut;
            OnState(loop.State);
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
            crosshair = Text(hudGroup, "+", 54, new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Paper);
            timer = Text(hudGroup, "3:00", 64, new Vector2(0.5f, 1f), new Vector2(0, -60), Palette.Paper);
            goal = Text(hudGroup, "RING-OUTS 0 / 10", 34, new Vector2(0f, 1f), new Vector2(40, -50), Palette.Sun, TextAlignmentOptions.Left);
            leader = Text(hudGroup, "", 26, new Vector2(0f, 1f), new Vector2(40, -95), Palette.Paper, TextAlignmentOptions.Left);
            for (int i = 0; i < 4; i++)
                feed.Add(Text(hudGroup, "", 26, new Vector2(1f, 1f), new Vector2(-40, -140 - i * 36), Palette.Paper, TextAlignmentOptions.Right));
            pct = Text(hudGroup, "0%", 120, new Vector2(0f, 0f), new Vector2(60, 90), Palette.Paper, TextAlignmentOptions.Left);
            pctLabel = Text(hudGroup, "DAMAGE", 24, new Vector2(0f, 0f), new Vector2(64, 175), Palette.Paper, TextAlignmentOptions.Left);
            rocketName = Text(hudGroup, "", 34, new Vector2(0.5f, 0f), new Vector2(0, 120), Palette.Sun);
            for (int i = 0; i < Rockets.All.Length; i++)
                slots.Add(Text(hudGroup, (i + 1).ToString(), 34, new Vector2(0.5f, 0f), new Vector2((i - (Rockets.All.Length - 1) / 2f) * 70, 60), Palette.Paper));
            message = Text(root, "", 110, new Vector2(0.5f, 0.62f), Vector2.zero, Palette.Sun);

            var pauseBtn = Button(hudGroup, "II", new Vector2(1f, 1f), new Vector2(-70, -60), new Vector2(80, 70), () => loop.SetPaused(true));
            pauseBtn.name = "PauseButton";

            // Title: the live arena is the backdrop.
            titlePanel = Panel("Title", 0.35f);
            var name = Text(titlePanel.transform, "BLAST BROS", 190, new Vector2(0.5f, 0.6f), Vector2.zero, Palette.Accent);
            name.fontStyle = FontStyles.Bold | FontStyles.Italic;
            name.enableAutoSizing = true;
            name.fontSizeMin = 60;
            name.fontSizeMax = 190;
            name.rectTransform.sizeDelta = new Vector2(1500, 260);
            Text(titlePanel.transform, "FIRST TO 10 RING-OUTS WINS", 34, new Vector2(0.5f, 0.47f), Vector2.zero, Palette.Paper);
            titlePrompt = Text(titlePanel.transform, "CLICK TO PLAY", 40, new Vector2(0.5f, 0.25f), Vector2.zero, Palette.Paper);
            titlePrompt.characterSpacing = 12;
            Text(titlePanel.transform, "WASD move  ·  SPACE jump (hold to hop)  ·  CLICK fire  ·  1-7 / WHEEL rockets  ·  ESC pause", 24,
                new Vector2(0.5f, 0.08f), Vector2.zero, Palette.Paper);
            var startBtn = FullScreenButton(titlePanel.transform, () => { Sfx.PlayUI(Sfx.Ding); loop.StartRun(); });
            startBtn.name = "StartButton";
            startBtn.transform.SetAsFirstSibling();

            pausePanel = Panel("Pause", 0.7f);
            Text(pausePanel.transform, "PAUSED", 120, new Vector2(0.5f, 0.65f), Vector2.zero, Palette.Sun);
            Button(pausePanel.transform, "RESUME", new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(380, 90), () => loop.SetPaused(false)).name = "ResumeButton";
            Button(pausePanel.transform, "RESTART", new Vector2(0.5f, 0.33f), Vector2.zero, new Vector2(380, 90), () => loop.Restart()).name = "RestartButton";

            endPanel = Panel("End", 0.7f);
            endBanner = Text(endPanel.transform, "", 150, new Vector2(0.5f, 0.64f), Vector2.zero, Palette.Sun);
            endStats = Text(endPanel.transform, "", 36, new Vector2(0.5f, 0.46f), Vector2.zero, Palette.Paper);
            Button(endPanel.transform, "PLAY AGAIN", new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(420, 96), () => loop.Restart()).name = "PlayAgainButton";

            fade = new GameObject("Fade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fade.transform.SetParent(root, false);
            Stretch((RectTransform)fade.transform);
            fade.color = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0f);
            fade.raycastTarget = false;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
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

        static TextMeshProUGUI Text(Transform parent, string s, float size, Vector2 anchor, Vector2 pos, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = s;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.color = color;
            t.alignment = align;
            t.characterSpacing = 3;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = 0.22f;
            t.outlineColor = Palette.Ink;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(align == TextAlignmentOptions.Left ? 0f : align == TextAlignmentOptions.Right ? 1f : 0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(1600, size * 1.4f);
            return t;
        }

        GameObject Panel(string name, float dim)
        {
            var rt = Rect(name, root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, dim);
            return rt.gameObject;
        }

        static Button Button(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = Palette.Accent;
            var b = go.GetComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            b.colors = colors;
            b.onClick.AddListener(() => Sfx.PlayUI(Sfx.Click));
            b.onClick.AddListener(onClick);
            // Ink drop shadow, comic style.
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = Palette.Ink;
            sh.effectDistance = new Vector2(6, -6);
            var t = Text(go.transform, label, size.y * 0.5f, new Vector2(0.5f, 0.5f), Vector2.zero, Palette.Paper);
            t.rectTransform.sizeDelta = size;
            return b;
        }

        static Button FullScreenButton(Transform parent, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("FullScreenButton", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            go.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            var b = go.GetComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(onClick);
            return b;
        }

        // ---------- events ----------

        void OnState(RunState s)
        {
            titlePanel.SetActive(s == RunState.Ready);
            hudGroup.gameObject.SetActive(s == RunState.Running);
            pausePanel.SetActive(false);
            endPanel.SetActive(s == RunState.Won || s == RunState.Lost);
            StartCoroutine(Fade());

            if (s == RunState.Running) Show("BLAST OFF!", Palette.Sun);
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
                Sfx.PlayUI(won ? Sfx.Ding : Sfx.Whistle, 0.8f);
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
            for (int i = feed.Count - 1; i > 0; i--) feed[i].text = feed[i - 1].text;
            feed[0].text = line.ToUpper();
            if (credit == loop.player) { Show("RING OUT! +1", Palette.Sun); Sfx.PlayUI(Sfx.Ding, 0.5f); }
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
            var t = wordPool.Count > 0 ? wordPool.Pop() : Text(root, "", 60, new Vector2(0.5f, 0.5f), Vector2.zero, color);
            t.gameObject.SetActive(true);
            t.text = text;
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

            if (titlePanel.activeSelf)
            {
                var c = titlePrompt.color;
                c.a = Mathf.Lerp(0.5f, 1f, (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f) + 1f) * 0.5f);
                titlePrompt.color = c;
            }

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

        void UpdateHud()
        {
            var p = loop.player;
            int secs = Mathf.CeilToInt(loop.TimeLeft);
            timer.text = $"{secs / 60}:{secs % 60:00}";
            timer.color = secs <= 10 ? Palette.Accent : Palette.Paper;
            if (secs <= 10 && secs != lastShownSecond && secs > 0) { lastShownSecond = secs; Sfx.PlayUI(Sfx.Tick, 0.5f); }

            goal.text = $"RING-OUTS {p.Score} / {loop.ringOutGoal}";
            var lead = loop.Leader();
            leader.text = lead != null && lead != p ? $"LEADER: {lead.displayName.ToUpper()} ({lead.Score})" : "YOU'RE IN THE LEAD!";

            int pc = Mathf.RoundToInt(p.Percent);
            pct.text = p.Alive ? pc + "%" : "---";
            pct.color = Color.Lerp(Palette.Paper, Palette.Accent, Mathf.Clamp01(pc / 150f));
            float wobble = pc > 100 ? Mathf.Sin(Time.time * 30f) * 3f : 0f;
            pct.rectTransform.localRotation = Quaternion.Euler(0, 0, wobble);

            for (int i = 0; i < slots.Count; i++)
            {
                bool on = i == p.RocketIndex;
                slots[i].color = on ? Palette.Sun : new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.6f);
                slots[i].rectTransform.localScale = Vector3.one * (on ? 1.35f : 1f);
            }
            var def = Rockets.All[p.RocketIndex % Rockets.All.Length];
            float ready = Mathf.Clamp01(1f - (p.NextFireTime - Time.time) / def.cooldown);
            rocketName.text = def.name.ToUpper();
            crosshair.color = ready >= 1f ? Palette.Paper : new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.35f);
        }
    }
}
