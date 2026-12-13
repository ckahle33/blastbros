using System;
using UnityEngine;

namespace BlastBros
{
    // Values form part of the saved map format. Append new tiles at the end.
    internal enum Tile { Void, Floor, Step, Wall, Crate, Pad, Spawn }

    [Serializable]
    internal sealed class UserMap
    {
        public const int DefaultSide = 11, MaxSide = 23, SizeStep = 4;
        public const int Slots = 4, MinSpawns = 6;
        public const int MaxName = 18;
        const string Key = "BlastBros.Map.v1.";
        public string name;
        public int theme;
        public Tile[] cells = new Tile[DefaultSide * DefaultSide];

        // Older v1 maps have no elevation field. Their original surfaces are level zero.
        public const int MaxLevel = 6;
        public const float Rise = 1.1f, CellSize = 4f;
        public int[] levels = new int[DefaultSide * DefaultSide];

        // A missing size in the original JSON format always means 11 x 11.
        [SerializeField] int size;
        public int Side => size == 0 ? DefaultSide : size;
        public int Count => Side * Side;
        static bool Supported(int value) =>
            value >= DefaultSide && value <= MaxSide && (value - DefaultSide) % SizeStep == 0;

        public Vector3 Center(int i) => new Vector3(i % Side - Side / 2, 0, Side / 2 - i / Side) * CellSize;

        public float Top(int i) => levels[i] * Rise +
            (cells[i] == Tile.Step ? Rise : cells[i] == Tile.Wall ? 3.6f : 0f);

        public int Spawns
        {
            get
            {
                int n = 0;
                foreach (var tile in cells) if (tile == Tile.Spawn) n++;
                return n;
            }
        }
        public Color Floor => theme == 1 ? Palette.SkyHorizon : theme == 2 ? Palette.SkyBottom : Palette.FloorLight;
        public Color Edge => theme == 1 ? Palette.Shadow : theme == 2 ? Palette.Accent : Palette.FloorSide;
        public string Theme => theme == 1 ? "Lagoon" : theme == 2 ? "Bubblegum" : "Biscuit";

        public static UserMap Starter(int slot)
        {
            var map = new UserMap { name = "My arena " + (slot + 1), theme = slot % 3 };
            for (int i = 0; i < map.Count; i++)
            {
                int x = Math.Abs(i % map.Side - map.Side / 2), z = Math.Abs(i / map.Side - map.Side / 2);
                map.cells[i] = x + z > 7 ? Tile.Void :
                    (x == 4 && z == 0 || z == 4 && x == 0 || x == 3 && z == 3) ? Tile.Spawn :
                    x == 2 && z == 2 ? Tile.Crate :
                    x == 0 && z == 3 ? Tile.Pad :
                    x == 2 && z == 0 ? Tile.Wall :
                    x + z <= 1 ? Tile.Step : Tile.Floor;
            }
            return map;
        }

        public UserMap Copy()
        {
            var copy = (UserMap)MemberwiseClone();
            copy.cells = (Tile[])cells.Clone();
            copy.levels = (int[])levels.Clone();
            return copy;
        }

        // Preserve world coordinates. All supported sizes share one center tile.
        public static int Remap(int index, int from, int to)
        {
            int offset = (to - from) / 2;
            int x = index % from + offset, row = index / from + offset;
            return x < 0 || row < 0 || x >= to || row >= to ? -1 : row * to + x;
        }

        public UserMap Resized(int side, out int removed)
        {
            if (!Supported(side)) throw new ArgumentOutOfRangeException(nameof(side));
            var result = (UserMap)MemberwiseClone();
            result.size = side;
            result.cells = new Tile[result.Count];
            result.levels = new int[result.Count];
            removed = 0;
            for (int i = 0; i < Count; i++)
            {
                int dest = Remap(i, Side, side);
                if (dest < 0)
                {
                    if (cells[i] != Tile.Void) removed++;
                    continue;
                }
                result.cells[dest] = cells[i];
                result.levels[dest] = levels[i];
            }
            return result;
        }

        public string Problem()
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > MaxName || name.Contains("<") || name.Contains(">"))
                return "Enter a short map name.";
            if (!Supported(Side) || cells == null || cells.Length != Count || theme < 0 || theme > 2 ||
                Array.Exists(cells, t => t < Tile.Void || t > Tile.Spawn)) return "Invalid map data.";
            if (levels == null || levels.Length != Count || Array.Exists(levels, h => h < 0 || h > MaxLevel))
                return "Invalid map heights.";
            if (Spawns < MinSpawns) return "Place at least " + MinSpawns + " spawns.";
            for (int i = 0; i < Count; i++)
            {
                if (cells[i] != Tile.Spawn) continue;
                bool Exit(int k) => cells[k] != Tile.Void && cells[k] != Tile.Wall && Top(k) - Top(i) <= 1.35f;
                if (i % Side > 0 && Exit(i - 1) || i % Side < Side - 1 && Exit(i + 1) ||
                    i >= Side && Exit(i - Side) || i < Count - Side && Exit(i + Side)) continue;
                return "Give each spawn a walkable neighbor.";
            }
            return null;
        }

        public static UserMap Load(int slot)
        {
            var json = PlayerPrefs.GetString(Key + slot, "");
            if (json.Length == 0) return null;
            try
            {
                var map = JsonUtility.FromJson<UserMap>(json);
                if (map != null && Supported(map.Side) && map.levels == null) map.levels = new int[map.Count];
                return map != null && map.Problem() == null ? map : null;
            }
            catch (ArgumentException) { return null; }
        }

        public static void Store(int slot, UserMap map)
        {
            if (map == null) PlayerPrefs.DeleteKey(Key + slot);
            else PlayerPrefs.SetString(Key + slot, JsonUtility.ToJson(map));
        }
    }
}
