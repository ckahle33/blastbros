using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using static BlastBros.Hud;

namespace BlastBros
{
    // A draft owns its cells until Save. The title game keeps using the saved layout.
    internal sealed class MapEditor
    {
        readonly Hud hud;
        readonly RectTransform root, card;
        readonly MapViewport viewport;
        readonly GameObject panel, title, confirm;
        readonly GameLoop loop;
        readonly System.Action<bool> refresh;
        readonly Vector2 mid = Vector2.one * .5f;
        const int Raise = 7, Lower = 8;
        readonly Image[] brushes = new Image[9], swatches = new Image[9];
        readonly string[] marks = { "", "", "+1", "W", "X", "^", "S", "+", "-" };
        readonly string[] names = { "Erase", "Floor", "Step", "Wall", "Crate", "Jump pad", "Spawn", "Raise", "Lower" };
        readonly TMP_InputField input;
        readonly TextMeshProUGUI status, heading, question, confirmText;
        readonly Button undo, redo, mirror, theme, delete, keepEditing;
        readonly List<UserMap> history = new List<UserMap>();
        readonly System.Random random = new System.Random();
        readonly bool[] visited = new bool[UserMap.MaxSide * UserMap.MaxSide];
        readonly List<Button> sizes = new List<Button>();
        System.Action acceptAction;
        readonly TextMeshProUGUI readout;
        bool orbiting, panning;
        int hover = -1;
        int cursor, slot, last;
        bool mirrored, erasing, painting;
        int brush;
        UserMap draft;

        public bool IsOpen => panel.activeSelf;

        public MapEditor(Hud hud, RectTransform root, GameObject title, GameLoop loop, System.Action<bool> refresh)
        {
            this.hud = hud;
            this.root = root;
            this.title = title;
            this.loop = loop;
            this.refresh = refresh;
            panel = Rect("Map builder", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            panel.AddComponent<Image>().color = new Color(.07f, .04f, .16f, .86f);
            panel.SetActive(false);
            card = Card(panel.transform, "Workshop", Palette.Paper, mid, Vector2.zero, new Vector2(1780, 990), 6, 10).rectTransform;
            heading = hud.Text(card, "MAP BUILDER", 61, mid, new Vector2(-839, 418), Palette.Sun, TextAlignmentOptions.Left);
            hud.Text(card, "MAP NAME", 24, mid, new Vector2(324, 418), Palette.Ink);
            input = NameField();
            var frame = Card(card, "3D board", Palette.Ink, mid, new Vector2(-324, -8),
                new Vector2(1040, 752), 0, 0);
            var area = Rect("Viewport", frame.transform, Vector2.zero, Vector2.one, Vector2.one * 8, -Vector2.one * 8);
            viewport = new MapViewport(area.gameObject.AddComponent<RawImage>());
            Act(card, "3D", -194, 418, 100, () => viewport.Reset(false)).image.color = Palette.PlatformSide;
            Act(card, "TOP", -74, 418, 100, () => viewport.Reset(true));
            Act(card, "-", 43, 418, 82, () => viewport.Zoom(.82f));
            Act(card, "+", 149, 418, 82, () => viewport.Zoom(1.22f));
            readout = hud.Text(area, "", 22, new Vector2(.5f, 1), new Vector2(0, -24), Palette.Paper);

            var events = area.gameObject.AddComponent<EventTrigger>();
            void Listen(EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(action);
                events.triggers.Add(entry);
            }
            Listen(EventTriggerType.PointerDown, data => {
                var pointer = (PointerEventData)data;
                pointer.useDragThreshold = false;
                panning = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
                orbiting = pointer.button == PointerEventData.InputButton.Middle ||
                    Keyboard.current != null && Keyboard.current.altKey.isPressed;
                if (orbiting || panning) return;
                erasing = pointer.button == PointerEventData.InputButton.Right;
                painting = true;
                System.Array.Clear(visited, 0, visited.Length);
                last = -1;
                Paint(pointer);
            });
            Listen(EventTriggerType.Drag, data => {
                var pointer = (PointerEventData)data;
                if (orbiting || panning) viewport.Drag(pointer.delta / area.lossyScale.x, panning);
                else if (painting) Paint(pointer);
            });
            Listen(EventTriggerType.PointerUp, data => FinishStroke());
            Listen(EventTriggerType.Scroll, data => {
                float delta = ((PointerEventData)data).scrollDelta.y;
                if (delta != 0) viewport.Zoom(delta > 0 ? 1.14f : 1 / 1.14f);
            });

            int[] order = { 1, 2, 3, 4, 5, 6, Raise, Lower, 0 };
            for (int j = 0; j < order.Length; j++)
            {
                int id = order[j];
                var image = Card(card, names[id], Color.white, mid, new Vector2(386 + j % 2 * 310, 313 - j / 2 * 83),
                    new Vector2(281, 65), 3, 4);
                brushes[id] = image;
                image.raycastTarget = true;
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => { brush = id; RefreshTools(); Sfx.PlayUI(Cue.Click); });
                swatches[id] = Card(image.transform, "Sample", Color.white, mid, new Vector2(-99, 0), Vector2.one * 42, 2, 0);
                swatches[id].pixelsPerUnitMultiplier = 3;
                hud.Text(swatches[id].transform, marks[id], 23, mid, Vector2.zero, id == 3 ? Palette.Paper : Palette.Ink);
                hud.Text(image.transform, names[id], 29, mid, new Vector2(-59, 0), Palette.Ink, TextAlignmentOptions.Left);
            }
            mirror = Act(card, "MIRROR OFF", 696, -19, 280, () => { mirrored = !mirrored; RefreshTools(); });
            theme = Act(card, "", 386, -103, 280, () => { draft.theme = (draft.theme + 1) % 3; Redraw(); });
            Act(card, "CLEAR GRID", 696, -103, 280, () => { draft.cells = new Tile[draft.Count]; draft.levels = new int[draft.Count]; Record(); Redraw(); });
            undo = Act(card, "UNDO", 386, -185, 280, () => Move(-1));
            redo = Act(card, "REDO", 696, -185, 280, () => Move(1));
            status = hud.Text(card, "", 28, mid, new Vector2(541, -258), Palette.Ink);
            status.rectTransform.sizeDelta = new Vector2(588, 64);
            status.enableAutoSizing = true;
            status.fontSizeMin = 18;
            status.fontSizeMax = 28;
            delete = Act(card, "DELETE", 322, -339, 158, () =>
                Ask("DELETE THIS SAVED MAP?", "DELETE", () => { loop.SaveMap(slot, null); Exit(); }));
            Act(card, "BACK", 508, -339, 155, Cancel);
            Act(card, "SAVE MAP", 725, -339, 222, Save).image.color = Palette.Accent;
            var roll = Act(card, "RANDOMIZE", -707, -431, 270, Randomize);
            roll.name = "Randomize";
            roll.image.color = Palette.PlatformSide;
            hud.Text(card, "Drag to paint   /   Right click to erase   /   Wheel to zoom\nAlt or middle drag to orbit   /   Shift drag to pan", 21, mid,
                new Vector2(-180, -431), Palette.Ink);
            hud.Text(card, "GRID", 26, mid, new Vector2(282, -431), Palette.Ink);
            for (int size = UserMap.DefaultSide; size <= UserMap.MaxSide; size += UserMap.SizeStep)
            {
                int side = size;
                var button = hud.Button(card, $"{side}x{side}", mid, new Vector2(396 + sizes.Count * 128, -431),
                    new Vector2(110, 51), () => Resize(side));
                button.name = "Grid " + side;
                sizes.Add(button);
            }

            confirm = Rect("Confirm", card, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            confirm.AddComponent<Image>().color = new Color(.07f, .04f, .16f, .77f);
            var box = Card(confirm.transform, "Question", Palette.Paper, mid, Vector2.zero, new Vector2(840, 306), 5, 8);
            question = hud.Text(box.transform, "", 46, mid, new Vector2(0, 61), Palette.Ink);
            keepEditing = Act(box.transform, "KEEP EDITING", -180, -55, 324, Dismiss);
            var accept = Act(box.transform, "", 180, -55, 324, () => {
                var action = acceptAction;
                Dismiss();
                action?.Invoke();
            });
            accept.image.color = Palette.Accent;
            confirmText = accept.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        Button Act(Transform parent, string label, float x, float y, float w, UnityEngine.Events.UnityAction action)
        {
            var b = hud.Button(parent, label, mid, new Vector2(x, y), new Vector2(w, 62), action);
            b.image.color = Palette.Shadow;
            var colors = b.colors;
            colors.disabledColor = new Color(.66f, .66f, .75f, 1f);
            b.colors = colors;
            return b;
        }

        TMP_InputField NameField()
        {
            var face = Card(card, "Map name", Color.white, mid, new Vector2(628, 418), new Vector2(418, 65), 3, 3);
            face.raycastTarget = true;
            var viewport = Rect("Viewport", face.transform, Vector2.zero, Vector2.one, new Vector2(16, 3), new Vector2(-16, -3));
            viewport.gameObject.AddComponent<RectMask2D>();
            var label = hud.Text(viewport, "", 31, mid, Vector2.zero, Palette.Ink, TextAlignmentOptions.Left);
            label.richText = false;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            var field = face.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = face;
            field.textViewport = viewport;
            field.textComponent = label;
            field.richText = false;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = UserMap.MaxName;
            field.onValueChanged.AddListener(text => { draft.name = text; UpdateStatus(); });
            return field;
        }

        public void Fit() => card.localScale = Vector3.one * Mathf.Min(root.rect.width / 1860, root.rect.height / 1050);

        public void Open(int index)
        {
            slot = index;
            var existing = loop.SavedMap(slot);
            draft = existing?.Copy() ?? UserMap.Starter(slot);
            input.SetTextWithoutNotify(draft.name);
            heading.text = "MAP BUILDER  /  0" + (slot + 1);
            mirrored = painting = false;
            brush = (int)Tile.Floor;
            orbiting = panning = false;
            viewport.Open();
            history.Clear();
            cursor = -1;
            Record();
            title.SetActive(false);
            panel.transform.SetAsLastSibling();
            confirm.SetActive(false);
            panel.SetActive(true);
            delete.interactable = existing != null;
            Fit();
            Redraw();
        }

        void Paint(PointerEventData pointer)
        {
            int next = viewport.Pick(pointer.position);
            if (next < 0) { last = -1; return; }
            int x = next % draft.Side, y = next / draft.Side;
            if (next == last) return;
            // Fill missed cells during a fast stroke.
            int a = last < 0 ? x : last % draft.Side, b = last < 0 ? y : last / draft.Side;
            int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x - a), Mathf.Abs(y - b)));
            for (int i = 1; i <= steps; i++)
            {
                int col = Mathf.RoundToInt(Mathf.Lerp(a, x, i / (float)steps));
                int row = Mathf.RoundToInt(Mathf.Lerp(b, y, i / (float)steps));
                Put(row * draft.Side + col);
                if (mirrored) Put(viewport.Mirror(row * draft.Side + col));
            }
            last = next;
            UpdateStatus();
        }

        void Put(int index)
        {
            // Orbiting, crossing the centerline or backtracking must never stack
            // multiple layers from one stroke.
            if (visited[index]) return;
            visited[index] = true;
            if (erasing || brush == (int)Tile.Void)
            {
                draft.cells[index] = Tile.Void;
                draft.levels[index] = 0;
            }
            else if (brush == Raise || brush == Lower)
            {
                if (draft.cells[index] == Tile.Void)
                {
                    if (brush == Lower) return;
                    draft.cells[index] = Tile.Floor;
                }
                else draft.levels[index] = Mathf.Clamp(draft.levels[index] + (brush == Raise ? 1 : -1), 0, UserMap.MaxLevel);
            }
            else draft.cells[index] = (Tile)brush;
            viewport.Draw(draft, index);
        }

        void FinishStroke()
        {
            panning = orbiting = false;
            if (!painting) return;
            painting = false;
            Record();
            RefreshTools();
        }

        void Record()
        {
            if (cursor >= 0 && Same(history[cursor], draft)) return;
            history.RemoveRange(cursor + 1, history.Count - cursor - 1);
            history.Add(draft.Copy());
            if (history.Count > 64) history.RemoveAt(0);
            cursor = history.Count - 1;
        }

        static bool Same(UserMap a, UserMap b)
        {
            if (a.Side != b.Side) return false;
            for (int i = 0; i < a.Count; i++)
                if (a.cells[i] != b.cells[i] || a.levels[i] != b.levels[i]) return false;
            return true;
        }

        void Randomize()
        {
            if (confirm.activeSelf) return;
            FinishStroke();
            draft = new MapGenerator(draft, random).Generate();
            Record();
            Redraw();
            viewport.Reset(false);
        }

        void Resize(int side)
        {
            if (side == draft.Side || confirm.activeSelf) return;
            FinishStroke();
            var resized = draft.Resized(side, out int removed);
            void Apply()
            {
                draft = resized;
                Record();
                Redraw();
            }
            if (removed == 0) Apply();
            else Ask($"CROP {removed} OUTER TILE{(removed == 1 ? "" : "S")}?", "RESIZE", Apply);
        }

        void Move(int delta)
        {
            cursor = Mathf.Clamp(cursor + delta, 0, history.Count - 1);
            var restored = history[cursor].Copy();
            restored.name = draft.name;
            restored.theme = draft.theme;
            draft = restored;
            Redraw();
        }

        Color Tint(Tile tile) => tile switch {
            Tile.Floor => draft.Floor, Tile.Step => Palette.PlatformDark, Tile.Wall => Palette.Shadow,
            Tile.Crate => Palette.Crate, Tile.Pad => Palette.Pad, Tile.Spawn => Palette.Outfit[3],
            _ => new Color32(54, 47, 78, 255)
        };

        public void UpdateView()
        {
            var pointer = Pointer.current;
            int next = pointer == null || confirm.activeSelf || orbiting || panning ? -1 :
                viewport.Pick(pointer.position.ReadValue());
            if (hover == next && !painting) return;
            hover = next;
            viewport.Highlight(hover, mirrored);
            readout.text = hover < 0 ? "" : draft.cells[hover] == Tile.Void ? "Empty" :
                $"{names[(int)draft.cells[hover]]}    /    {draft.Top(hover):0.0} m";
        }

        public void Dispose() => viewport.Dispose();

        void Redraw()
        {
            viewport.Sync(draft);
            RefreshTools();
            UpdateStatus();
        }

        void RefreshTools()
        {
            for (int i = 0; i < brushes.Length; i++)
            {
                brushes[i].color = i == (int)brush ? Palette.Sun : Color.white;
                swatches[i].color = i == Raise ? Palette.SkyHorizon : i == Lower ? Palette.SkyBottom : Tint((Tile)i);
            }
            for (int i = 0; i < sizes.Count; i++)
                sizes[i].image.color = draft.Side == UserMap.DefaultSide + i * UserMap.SizeStep ? Palette.Accent : Palette.Shadow;
            hover = -2;
            undo.interactable = cursor > 0;
            redo.interactable = cursor + 1 < history.Count;
            mirror.image.color = mirrored ? Palette.PlatformSide : Palette.Shadow;
            mirror.GetComponentInChildren<TextMeshProUGUI>().text = mirrored ? "MIRROR ON" : "MIRROR OFF";
            theme.GetComponentInChildren<TextMeshProUGUI>().text = "COLOR  /  " + draft.Theme.ToUpperInvariant();
            theme.GetComponentInChildren<TextMeshProUGUI>().fontSize = 23;
        }

        void UpdateStatus()
        {
            string error = draft.Problem();
            status.color = error == null ? Palette.Ink : new Color32(163, 29, 73, 255);
            status.text = draft.Spawns + " spawns   /   " + (error ?? "Ready to play");
        }

        void Save()
        {
            FinishStroke();
            draft.name = input.text.Trim();
            if (draft.Problem() != null) { UpdateStatus(); return; }
            loop.SaveMap(slot, draft.Copy());
            Sfx.PlayUI(Cue.Ding);
            Exit();
        }

        void Dismiss()
        {
            acceptAction = null;
            confirm.SetActive(false);
        }

        void Ask(string prompt, string label, System.Action action)
        {
            acceptAction = action;
            question.text = prompt;
            confirmText.text = label;
            confirm.SetActive(true);
            keepEditing.Select();
        }

        public void Cancel()
        {
            if (confirm.activeSelf) { Dismiss(); return; }
            if (input.isFocused) { input.DeactivateInputField(); return; }
            var original = loop.SavedMap(slot) ?? UserMap.Starter(slot);
            if (original.name != draft.name || original.theme != draft.theme || !Same(original, draft))
                Ask("DISCARD YOUR CHANGES?", "DISCARD", Exit);
            else Exit();
        }

        void Exit()
        {
            viewport.Close();
            panel.SetActive(false);
            title.SetActive(true);
            refresh(true);
        }
    }
}
