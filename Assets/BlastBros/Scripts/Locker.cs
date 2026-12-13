using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BlastBros.Hud;
using Object = UnityEngine.Object;

namespace BlastBros
{
    // Preview edits are private until Equip. A paused game keeps its current selection
    // when the player only changes clothes.
    internal sealed class Locker
    {
        readonly Hud hud;
        readonly GameLoop loop;
        readonly Bro player;
        readonly Transform held;
        readonly GameObject panel, studio, gearPage, weaponsPage;
        readonly BroModel model;
        readonly Transform weapon, rackPivot, card;
        Transform rocket;
        int displayed = -1;
        readonly RenderTexture target;
        readonly Camera camera;
        readonly Button gearTab, weaponsTab;
        readonly TextMeshProUGUI hat, face, extra, finish, weaponName;
        readonly Image[] bodies, accents, weapons;
        readonly Vector2 center = new Vector2(0.5f, 0.5f);
        readonly string[] finishes = { "Classic", "Watermelon", "Grape soda", "Mint chip", "Bumblebee" };
        readonly (int tube, int band)[] paints = { (0, 2), (9, 3), (4, 7), (6, 8), (2, 8) };
        const string Key = "BlastBros.Locker.";
        GameObject menu;
        Outfit draft;
        int preferred, savedFinish, selected, paint;
        bool onWeapons, pickedWeapon;
        Coroutine snapshot;

        public bool IsOpen => panel.activeSelf;

        public Locker(Hud hud, GameLoop loop, RectTransform root, RawImage portrait)
        {
            this.hud = hud;
            this.loop = loop;
            player = loop.player;
            held = player.GetComponent<PlayerBrain>().viewModel;
            var original = player.model.outfit;
            draft = new Outfit {
                body = Read("Body", original.body, Palette.Outfit.Length),
                accent = Read("Accent", original.accent, Palette.Outfit.Length),
                hat = Read("Hat", original.hat, BroModel.Hats.Length),
                face = Read("Face", original.face, BroModel.Faces.Length),
                extra = Read("Extra", original.extra, BroModel.Extras.Length)
            };
            preferred = Read("Rocket", 0, Rockets.All.Length);
            if (preferred == Rockets.Clingy) preferred = 0;
            savedFinish = Read("Finish", 0, finishes.Length);
            player.model.outfit = draft;
            if (player.model.transform.childCount > 0) player.model.Build();
            player.RocketIndex = preferred;
            Paint(held, savedFinish);

            // A short camera frustum high above the arena isolates the display from play.
            studio = new GameObject("Locker studio");
            studio.SetActive(false);
            studio.transform.position = Vector3.up * 1500f;
            model = new GameObject("Fitting model").AddComponent<BroModel>();
            model.transform.SetParent(studio.transform, false);
            rackPivot = new GameObject("Weapon stand").transform;
            rackPivot.SetParent(studio.transform, false);
            weapon = Object.Instantiate(held, rackPivot, false);
            weapon.localPosition = new Vector3(0, 0.61f, -0.18f);
            weapon.localRotation = Quaternion.Euler(-12, 0, 0);
            weapon.localScale = Vector3.one * 2.05f;
            camera = new GameObject("Locker camera").AddComponent<Camera>();
            camera.transform.SetParent(studio.transform, false);
            camera.transform.localPosition = new Vector3(0, 1.34f, 4f);
            camera.transform.localRotation = Quaternion.Euler(7, 180, 0);
            camera.orthographic = true;
            camera.orthographicSize = 1.08f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 8;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Palette.SkyHorizon;
            target = new RenderTexture(640, 640, 24) { name = "Locker preview", antiAliasing = 2 };
            camera.targetTexture = target;
            portrait.texture = target;

            panel = Rect("Locker", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            panel.AddComponent<Image>().color = new Color(0.07f, 0.04f, 0.16f, 0.76f);
            panel.SetActive(false);
            card = Card(panel.transform, "Closet", Palette.Paper, center, Vector2.zero, new Vector2(1490, 880), 6, 12).transform;
            Label(card, "YOUR LOCKER", -410, 363, 72);
            gearTab = Action(card, "GEAR", 142, 360, 362, 78, () => Page(false));
            weaponsTab = Action(card, "WEAPONS", 526, 360, 362, 78, () => Page(true));

            var frame = Card(card, "Display", Palette.Ink, center, new Vector2(-410, 5), new Vector2(564, 564), 0, 0).transform;
            var view = Rect("Preview", frame, Vector2.zero, Vector2.one, Vector2.one * 7, -Vector2.one * 7).gameObject.AddComponent<RawImage>();
            view.texture = target;
            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener(data => {
                var pointer = (PointerEventData)data;
                var item = onWeapons ? rackPivot : model.transform;
                item.Rotate(Vector3.up, -pointer.delta.x * 0.6f, Space.World);
            });
            view.gameObject.AddComponent<EventTrigger>().triggers.Add(drag);
            Label(card, "DRAG TO TURN", -410, -304, 22);
            Action(card, "SURPRISE ME", -410, -375, 460, 72, Shuffle).image.color = Palette.Sun;
            Action(card, "BACK", 112, -366, 290, 90, () => Close(false));
            Action(card, "EQUIP", 500, -366, 410, 90, () => Close(true)).image.color = Palette.Pad;

            gearPage = PageRoot(card, "Gear");
            weaponsPage = PageRoot(card, "Weapons");
            var gear = gearPage.transform;
            hat = Row(gear, "HAT", 236, dir => { draft.hat = Wrap(draft.hat + dir, BroModel.Hats.Length); ShowGear(); });
            face = Row(gear, "FACE", 133, dir => { draft.face = Wrap(draft.face + dir, BroModel.Faces.Length); ShowGear(); });
            extra = Row(gear, "EXTRA", 30, dir => { draft.extra = Wrap(draft.extra + dir, BroModel.Extras.Length); ShowGear(); });
            bodies = Swatches(gear, "BODY", -108, true);
            accents = Swatches(gear, "TRIM", -223, false);

            var rack = weaponsPage.transform;
            weaponName = Label(rack, "", 335, 254, 34);
            weapons = new Image[Rockets.All.Length];
            for (int i = 0; i < weapons.Length; i++)
            {
                int slot = i;
                var def = Rockets.All[i];
                var choice = Action(rack, def.name, 142 + (i % 2) * 384, 166 - (i / 2) * 88, 360, 70,
                    () => { selected = slot; pickedWeapon = true; ShowWeapon(); });
                Card(choice.transform, "Color", def.color, center, new Vector2(-142, 0), Vector2.one * 29, 2, 0, true);
                weapons[i] = choice.image;
            }
            finish = Row(rack, "PAINT", -224, dir => { paint = Wrap(paint + dir, finishes.Length); ShowWeapon(); });
        }

        static int Read(string key, int fallback, int length) =>
            Mathf.Clamp(PlayerPrefs.GetInt(Key + key, fallback), 0, length - 1);
        static int Wrap(int value, int length) => (value + length) % length;

        GameObject PageRoot(Transform card, string name) =>
            Rect(name, card, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;

        TextMeshProUGUI Label(Transform parent, string text, float x, float y, float size) =>
            hud.Text(parent, text, size, center, new Vector2(x, y), Palette.Ink);

        Button Action(Transform parent, string text, float x, float y, float width, float height, UnityEngine.Events.UnityAction action)
        {
            var image = Card(parent, text, Color.white, center, new Vector2(x, y), new Vector2(width, height), 3, 4);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(0.90f, 0.88f, 1f);
            colors.pressedColor = new Color(0.74f, 0.70f, 0.94f);
            button.colors = colors;
            button.onClick.AddListener(() => Sfx.PlayUI(Cue.Click));
            button.onClick.AddListener(action);
            var label = Label(image.transform, text, 0, 0, height >= 78 ? 42 : 36);
            label.rectTransform.sizeDelta = new Vector2(width - 8, height);
            return button;
        }

        TextMeshProUGUI Row(Transform parent, string title, float y, System.Action<int> change)
        {
            Label(parent, title, 42, y, 27);
            Action(parent, "<", 170, y, 76, 70, () => change(-1));
            Action(parent, ">", 663, y, 76, 70, () => change(1));
            return Label(parent, "", 416, y, 42);
        }

        Image[] Swatches(Transform parent, string title, float y, bool body)
        {
            Label(parent, title, 23, y, 26);
            var chips = new Image[Palette.Outfit.Length];
            for (int i = 0; i < chips.Length; i++)
            {
                int index = i;
                var chip = Card(parent, title + i, Palette.Outfit[i], center,
                    new Vector2(120 + i * 62, y), Vector2.one * 44, 2, 0, true);
                chip.raycastTarget = true;
                var button = chip.gameObject.AddComponent<Button>();
                button.targetGraphic = chip;
                button.onClick.AddListener(() => {
                    if (body) draft.body = index; else draft.accent = index;
                    Sfx.PlayUI(Cue.Click);
                    ShowGear();
                });
                chips[i] = chip;
            }
            return chips;
        }

        public void Open(GameObject from)
        {
            if (IsOpen) return;
            menu = from;
            menu.SetActive(false);
            panel.transform.SetAsLastSibling();
            panel.SetActive(true);
            FitPanel();
            if (snapshot != null) hud.StopCoroutine(snapshot);
            studio.SetActive(true);
            draft = player.model.outfit;
            selected = loop.Paused ? player.RocketIndex : preferred;
            pickedWeapon = false;
            paint = savedFinish;
            model.transform.localRotation = Quaternion.Euler(0, 12, 0);
            rackPivot.localRotation = Quaternion.Euler(0, 73, 0);
            Page(false);
        }

        public void FitPanel()
        {
            var size = ((RectTransform)panel.transform).rect.size;
            card.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(size.x / 1550f, size.y / 950f));
        }

        void Page(bool guns)
        {
            onWeapons = guns;
            gearPage.SetActive(!guns);
            weaponsPage.SetActive(guns);
            gearTab.image.color = guns ? Color.white : Palette.Sun;
            weaponsTab.image.color = guns ? Palette.Sun : Color.white;
            model.gameObject.SetActive(!guns);
            rackPivot.gameObject.SetActive(guns);
            camera.backgroundColor = guns ? Palette.PlatformDark : Palette.SkyHorizon;
            if (guns) ShowWeapon(); else ShowGear();
        }

        void ShowGear()
        {
            hat.text = BroModel.Hats[draft.hat];
            face.text = BroModel.Faces[draft.face];
            extra.text = BroModel.Extras[draft.extra];
            for (int i = 0; i < bodies.Length; i++)
            {
                bodies[i].transform.localScale = Vector3.one * (i == draft.body ? 1.28f : 0.92f);
                accents[i].transform.localScale = Vector3.one * (i == draft.accent ? 1.28f : 0.92f);
            }
            model.outfit = draft;
            model.Build();
            model.Kick(0.13f);
        }

        void ShowWeapon()
        {
            for (int i = 0; i < weapons.Length; i++)
                weapons[i].color = i == selected ? Palette.Sun : Color.white;
            var def = Rockets.All[selected];
            weaponName.text = selected == Rockets.Clingy ? "CLINGY  /  PICKUP ONLY" : "START WITH  /  " + def.name.ToUpperInvariant();
            if (displayed != selected)
            {
                if (rocket)
                {
                    rocket.gameObject.SetActive(false);
                    Object.Destroy(rocket.gameObject);
                }
                displayed = selected;
                rocket = Rocket.BuildVisual(rackPivot, def);
                rocket.localPosition = new Vector3(0, 1.35f, -0.12f);
                rocket.localRotation = Quaternion.Euler(-12, 0, 0);
                rocket.localScale = Vector3.one * Mathf.Min(1.78f, 1.34f * def.scale);
            }
            finish.text = finishes[paint];
            Paint(weapon, paint);
        }

        void Shuffle()
        {
            if (onWeapons)
            {
                selected = Random.Range(0, weapons.Length - 1);
                if (selected >= Rockets.Clingy) selected++;
                pickedWeapon = true;
                paint = Random.Range(0, finishes.Length);
                ShowWeapon();
            }
            else { draft = Outfit.Random(); ShowGear(); }
        }

        void Paint(Transform item, int index)
        {
            var colors = paints[index];
            var block = new MaterialPropertyBlock();
            foreach (var r in item.GetComponentsInChildren<Renderer>(true))
            {
                string part = r.sharedMaterial.name;
                if (part != "Launcher" && part != "LauncherBand") continue;
                Color color = Palette.Outfit[part == "Launcher" ? colors.tube : colors.band];
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_ShadowTint", Palette.ShadowFor(color));
                r.SetPropertyBlock(block);
            }
        }

        public void Close(bool save)
        {
            if (!IsOpen) return;
            if (save)
            {
                player.model.outfit = draft;
                if (player.gameObject.activeInHierarchy) player.model.Build();
                if (pickedWeapon && selected != Rockets.Clingy) player.RocketIndex = preferred = selected;
                savedFinish = paint;
                Paint(held, paint);
                PlayerPrefs.SetInt(Key + "Body", draft.body);
                PlayerPrefs.SetInt(Key + "Accent", draft.accent);
                PlayerPrefs.SetInt(Key + "Hat", draft.hat);
                PlayerPrefs.SetInt(Key + "Face", draft.face);
                PlayerPrefs.SetInt(Key + "Extra", draft.extra);
                PlayerPrefs.SetInt(Key + "Rocket", preferred);
                PlayerPrefs.SetInt(Key + "Finish", savedFinish);
                PlayerPrefs.Save();
                Sfx.PlayUI(Cue.Ding);
            }
            panel.SetActive(false);
            menu.SetActive(true);
            studio.SetActive(false);
            if (loop.Paused) RefreshPortrait();
        }

        // Capture one frame for the HUD instead of running a second camera during play.
        public void RefreshPortrait()
        {
            if (snapshot != null) hud.StopCoroutine(snapshot);
            studio.SetActive(true);
            rackPivot.gameObject.SetActive(false);
            model.gameObject.SetActive(true);
            model.transform.localRotation = Quaternion.identity;
            model.outfit = player.model.outfit;
            model.Build();
            camera.backgroundColor = Palette.SkyHorizon;
            snapshot = hud.StartCoroutine(Capture());
        }

        IEnumerator Capture()
        {
            yield return new WaitForEndOfFrame();
            studio.SetActive(false);
            snapshot = null;
        }

        public void Dispose()
        {
            if (camera) camera.targetTexture = null;
            if (studio) Object.Destroy(studio);
            if (target) Object.Destroy(target);
        }
    }
}
