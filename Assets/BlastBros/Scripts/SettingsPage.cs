using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BlastBros.Hud;

namespace BlastBros
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class Options
    {
        const string Key = "BlastBros.Settings.";
        public static int Master = 100, Effects = 100, Interface = 100, Sensitivity = 100, Shake = 100;
        public static bool Muted, Invert;

        public static void Load()
        {
            int Read(string name, int min = 0, int max = 100) =>
                Mathf.Clamp(PlayerPrefs.GetInt(Key + name, 100), min, max);
            Master = Read(nameof(Master));
            Effects = Read(nameof(Effects));
            Interface = Read(nameof(Interface));
            Sensitivity = Read(nameof(Sensitivity), 25, 200);
            Shake = Read(nameof(Shake));
            Muted = PlayerPrefs.GetInt(Key + nameof(Muted)) == 1;
            Invert = PlayerPrefs.GetInt(Key + nameof(Invert)) == 1;
            Sfx.ApplyMix();
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(Key + nameof(Master), Master);
            PlayerPrefs.SetInt(Key + nameof(Effects), Effects);
            PlayerPrefs.SetInt(Key + nameof(Interface), Interface);
            PlayerPrefs.SetInt(Key + nameof(Sensitivity), Sensitivity);
            PlayerPrefs.SetInt(Key + nameof(Shake), Shake);
            PlayerPrefs.SetInt(Key + nameof(Muted), Muted ? 1 : 0);
            PlayerPrefs.SetInt(Key + nameof(Invert), Invert ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    internal sealed class SettingsPage
    {
        readonly Hud hud;
        readonly RectTransform root, card;
        readonly GameObject panel;
        readonly Vector2 mid = Vector2.one * .5f;
        readonly Button mute, invert, test;
        readonly Slider master, effects, ui, sensitivity, shake;
        readonly (Cue cue, string label)[] samples = {
            (Cue.Boom, "Old Faithful"), (Cue.SpringBlast, "Boing"), (Cue.Party, "Party Popper"),
            (Cue.SeekBlast, "Clingy"), (Cue.Splatter, "Gum Bomb"), (Cue.LunarBlast, "Moon Rocket"),
            (Cue.Mega, "Mega Yeet"), (Cue.Pop, "Bomblet"), (Cue.Pad, "Jump pad"), (Cue.Whistle, "Ring-out")
        };
        GameObject menu, previous;
        int sample;
        float nextSound;

        public bool IsOpen => panel.activeSelf;

        public SettingsPage(Hud hud, RectTransform root)
        {
            this.hud = hud;
            this.root = root;
            panel = Rect("Settings", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            panel.AddComponent<Image>().color = new Color(.07f, .04f, .16f, .78f);
            panel.SetActive(false);
            card = Card(panel.transform, "Settings card", Palette.Paper, mid, Vector2.zero,
                new Vector2(1080, 924), 6, 11).rectTransform;
            hud.Text(card, "SETTINGS", 84, mid, new Vector2(-475, 378), Palette.Sun, TextAlignmentOptions.Left);
            mute = Action("MUTE ALL", 143, 379, 210, () => {
                Options.Muted = !Options.Muted;
                Refresh();
                if (!Options.Muted) Sfx.PlayUI(Cue.Click);
            });
            var preview = hud.Text(card, "", 23, mid, new Vector2(-21, -381), Palette.Shadow);
            test = Action("TEST FX", 374, 379, 196, () => {
                var item = samples[sample];
                sample = (sample + 1) % samples.Length;
                preview.text = item.label;
                Sfx.Test(item.cue);
            }, false);

            Section("AUDIO", 276, Palette.SkyHorizon);
            master = Row("Master volume", 201, Options.Master, Palette.Sun, v => Options.Master = v);
            effects = Row("Game effects", 124, Options.Effects, Palette.Pad, v => Options.Effects = v);
            ui = Row("Menus & alerts", 47, Options.Interface, Palette.PlatformSide, v => Options.Interface = v);

            Section("CONTROLS", -36, Palette.PlatformDark);
            sensitivity = Row("Look sensitivity", -113, Options.Sensitivity, Palette.Sun, v => Options.Sensitivity = v, 25, 200);
            shake = Row("Camera shake", -190, Options.Shake, Palette.Pad, v => Options.Shake = v);
            Label("Invert Y axis", -470, -266);
            invert = Action("", 368, -266, 208, () => { Options.Invert = !Options.Invert; Refresh(); });
            Action("DEFAULTS", -345, -381, 250, Reset);
            var done = Action("DONE", 329, -381, 284, Close);
            done.image.color = Palette.Accent;
            Refresh();
        }

        void Label(string text, float x, float y) =>
            hud.Text(card, text, 32, mid, new Vector2(x, y), Palette.Ink, TextAlignmentOptions.Left);

        void Section(string title, float y, Color color)
        {
            var band = Card(card, title, color, mid, new Vector2(0, y), new Vector2(960, 51), 0, 0);
            hud.Text(band.transform, title, 29, mid, new Vector2(-450, 0), Palette.Ink, TextAlignmentOptions.Left);
        }

        Button Action(string text, float x, float y, float width, UnityEngine.Events.UnityAction action, bool clickSound = true)
        {
            var b = hud.Button(card, text, mid, new Vector2(x, y), new Vector2(width, 64), action, clickSound);
            b.image.color = Palette.Shadow;
            return b;
        }

        Slider Row(string title, float y, int initial, Color color, System.Action<int> set, int min = 0, int max = 100)
        {
            Label(title, -470, y);
            var readout = hud.Text(card, initial + "%", 31, mid, new Vector2(470, y), Palette.Ink, TextAlignmentOptions.Right);
            var hit = Rect(title, card, mid, mid, new Vector2(-165, y - 31), new Vector2(341, y + 31));
            hit.gameObject.AddComponent<Image>().color = Color.clear;
            var track = Card(hit, "Track", Palette.PlatformLight, mid, Vector2.zero, new Vector2(468, 22), 3, 0);
            track.pixelsPerUnitMultiplier = 2;
            var fill = Card(track.transform, "Level", color, mid, Vector2.zero, Vector2.zero, 0, 0);
            fill.pixelsPerUnitMultiplier = 2;
            var knob = Card(track.transform, "Handle", Palette.Paper, mid, Vector2.zero, new Vector2(40, 40), 4, 2, true);
            Card(knob.transform, "Dot", color, mid, Vector2.zero, Vector2.one * 22, 0, 0, true);
            var slider = hit.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = knob.rectTransform;
            // Slider stretches the handle along the vertical axis of the track.
            knob.rectTransform.sizeDelta = new Vector2(40, 18);
            slider.targetGraphic = knob;
            var colors = slider.colors;
            colors.highlightedColor = colors.selectedColor = Palette.FloorDark;
            slider.colors = colors;
            slider.SetValueWithoutNotify(initial);
            slider.onValueChanged.AddListener(value => {
                set((int)value);
                readout.text = (int)value + "%";
                Refresh();
                if (Time.unscaledTime < nextSound || Options.Muted) return;
                nextSound = Time.unscaledTime + .15f;
                if (slider == effects || slider == master) Sfx.Test(Cue.Jump);
                else if (slider == ui) Sfx.PlayUI(Cue.Click);
            });
            return slider;
        }

        void Refresh()
        {
            Sfx.ApplyMix();
            mute.GetComponentInChildren<TextMeshProUGUI>(true).text = Options.Muted ? "UNMUTE" : "MUTE ALL";
            mute.image.color = Options.Muted ? Palette.Accent : Palette.Shadow;
            invert.GetComponentInChildren<TextMeshProUGUI>(true).text = Options.Invert ? "ON" : "OFF";
            invert.image.color = Options.Invert ? Palette.PlatformSide : Palette.Shadow;
            test.interactable = !Options.Muted && Options.Master > 0 && Options.Effects > 0;
        }

        void Reset()
        {
            nextSound = Time.unscaledTime + .15f;
            master.value = effects.value = ui.value = sensitivity.value = shake.value = 100;
            Options.Muted = Options.Invert = false;
            Refresh();
            Sfx.PlayUI(Cue.Ding);
        }

        public void Fit() => card.localScale = Vector3.one * Mathf.Min(root.rect.width / 1180, root.rect.height / 1010);

        public void Open(GameObject from)
        {
            menu = from;
            previous = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            menu.SetActive(false);
            panel.transform.SetAsLastSibling();
            panel.SetActive(true);
            Fit();
            master.Select();
        }

        public void Close()
        {
            if (!IsOpen) return;
            Options.Save();
            panel.SetActive(false);
            menu.SetActive(true);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(previous);
        }
    }
}
