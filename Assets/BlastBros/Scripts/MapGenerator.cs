using System;
using static System.Math;

namespace BlastBros
{
    // Build one half, reflecting every operation about the same axis as Mirror.
    // Coordinates are in cells relative to the center of the board.
    internal sealed class MapGenerator
    {
        readonly Random rng;
        readonly UserMap map;
        readonly int r, n;
        readonly int[] queue;
        readonly bool[] seen;

        internal MapGenerator(UserMap draft, Random random)
        {
            map = draft.Copy();
            rng = random;
            n = map.Side;
            r = n / 2;
            queue = new int[map.Count];
            seen = new bool[map.Count];
        }

        int Index(int x, int z) => (z + r) * n + r + x;
        void Pair(int x, int z, Tile tile)
        {
            map.cells[Index(x, z)] = map.cells[Index(-x, z)] = tile;
        }

        public UserMap Generate()
        {
            // Three crossings join the side lanes. Vary the width and position
            // of the cutouts to form islands, bridges, courtyards or a broad ring.
            int north = r - rng.Next(1, 3), south = r - rng.Next(1, 3);
            int lane = r - rng.Next(1, 3);
            int mid = rng.Next(-1, 2);
            int style = rng.Next(4);
            int width = rng.Next(1, 3);
            int tiers = rng.Next(3);
            int ridge = rng.Next(2, r - 1);
            int bevel = rng.Next(2, r);

            for (int z = -r; z <= r; z++)
                for (int x = 0; x <= r; x++)
                {
                    int y = Abs(z), depth = z < 0 ? south : north;
                    bool hub = Max(x, y) <= 2;
                    bool route = Abs(x - lane) <= 1 || y == depth || Abs(z - mid) < width;
                    bool fill = style switch
                    {
                        0 => x >= lane / 2 + 1 || y >= depth - 1,           // twin islands
                        1 => x <= 1 || y >= depth - 1 || x >= lane,    // outer ring
                        2 => x + y <= r || x + y >= r + 3,                 // diamond
                        _ => x >= 2 && y >= 2 || y <= 1              // four courts
                    };
                    bool inside = x + y <= 2 * r - bevel;
                    bool occupied = hub || (route && x <= lane && y <= depth) || (inside && fill);
                    Pair(x, z, occupied ? Tile.Floor : Tile.Void);
                    // Each terrace boundary is a single normal jump. Keep the
                    // central landing area flat for the inward-facing pads.
                    int distance = tiers == 0 ? Max(x, y) : tiers == 1 ? x : y;
                    int level = Min(2, Max(0, distance - ridge));
                    map.levels[Index(x, z)] = map.levels[Index(-x, z)] = level;
                }

            void Start(int x, int z)
            {
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                        Pair(x + dx, z + dz, Tile.Floor);
                Pair(x, z, Tile.Spawn);
            }
            Start(lane, -south);
            Start(lane, north);
            Start(r - 1, 0);
            if (r >= 7) { Start(2, -south); Start(2, north); }

            // Drop any detached pieces of the silhouette before adding cover.
            Flood();
            for (int i = 0; i < map.Count; i++)
                if (!seen[i]) map.cells[i] = Tile.Void;

            for (int sign = -1; sign <= 1; sign += 2)
            {
                // Launch distance is capped at about 22 m. Even on the largest
                // boards these pads send players onto the central landing area.
                int z = sign * rng.Next(1, 3);
                for (int x = rng.Next(2, Min(4, lane - 1) + 1); x >= 2; x--)
                    if (TryPlace(x, z, Tile.Pad)) break;
            }

            // Scatter short runs of paired cover outside the spawn clearances.
            int budget = map.Count / 21;
            for (int attempt = 0; attempt < map.Count && budget > 0; attempt++)
            {
                int x = rng.Next(1, r), z = rng.Next(-r + 1, r);
                if (Max(x, Abs(z)) <= 2 || z == mid) continue;
                Tile tile = rng.Next(3) == 0 ? Tile.Wall : Tile.Crate;
                if (!TryPlace(x, z, tile)) continue;
                budget--;
                if (budget > 0 && tile == Tile.Wall && Abs(z) > 2 &&
                    TryPlace(x, z - Sign(z), tile)) budget--;
            }
            for (int i = 0; i < map.Count; i++)
            {
                if (map.cells[i] == Tile.Void) map.levels[i] = 0;
                // Use the builder's contrasting step surface for raised floors.
                if (map.cells[i] == Tile.Floor && map.levels[i] > 0)
                {
                    map.cells[i] = Tile.Step;
                    map.levels[i]--;
                }
            }
            return map;
        }

        bool Open(int i) => map.cells[i] == Tile.Floor || map.cells[i] == Tile.Spawn;

        bool TryPlace(int x, int z, Tile tile)
        {
            int i = Index(x, z);
            if (map.cells[i] != Tile.Floor) return false;
            // Keep the exits verified for a pad clear of later cover passes.
            bool Reserved(int k) => map.cells[k] == Tile.Spawn || map.cells[k] == Tile.Pad;
            if (Reserved(i - 1) || Reserved(i + 1) || Reserved(i - n) || Reserved(i + n)) return false;
            Pair(x, z, tile);
            Flood();
            int exits = (seen[i - 1] ? 1 : 0) + (seen[i + 1] ? 1 : 0)
                + (seen[i - n] ? 1 : 0) + (seen[i + n] ? 1 : 0);
            if (exits >= (tile == Tile.Pad ? 2 : 1))
            {
                bool connected = true;
                for (int k = 0; k < map.Count; k++)
                    if (Open(k) && !seen[k]) { connected = false; break; }
                if (connected) return true;
            }
            Pair(x, z, Tile.Floor);
            return false;
        }

        // Conservative reachability, treating crates and launch pads as blocked.
        void Flood()
        {
            Array.Clear(seen, 0, seen.Length);
            int head = 0, tail = 0;
            void Visit(int i)
            {
                if (seen[i] || !Open(i)) return;
                seen[i] = true;
                queue[tail++] = i;
            }
            Visit(Index(0, 0));
            while (head < tail)
            {
                int i = queue[head++];
                if (i % n != 0) Visit(i - 1);
                if (i % n != n - 1) Visit(i + 1);
                if (i >= n) Visit(i - n);
                if (i + n < map.Count) Visit(i + n);
            }
        }
    }
}
