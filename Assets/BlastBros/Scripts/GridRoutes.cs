using UnityEngine;

namespace BlastBros
{
    // One graph per edited/generated arena. Search uses a shared queue on the
    // main thread, with no per-bot allocations or physics bakes.
    internal sealed class GridRoutes
    {
        readonly int side;
        readonly Vector3[] centers;
        readonly bool[] floor;
        readonly int[,] exits;
        readonly int[] degree, queue, first, seen;
        int search;

        public GridRoutes(UserMap map)
        {
            side = map.Side;
            int n = map.Count;
            centers = new Vector3[n];
            floor = new bool[n];
            degree = new int[n];
            queue = new int[n];
            first = new int[n];
            seen = new int[n];
            exits = new int[n, 4];
            for (int i = 0; i < n; i++)
            {
                var tile = map.cells[i];
                floor[i] = tile == Tile.Floor || tile == Tile.Step || tile == Tile.Spawn;
                centers[i] = map.Center(i) + Vector3.up * map.Top(i);
                if (i % side != 0) Link(i, i - 1);
                if (i >= side) Link(i, i - side);
            }
        }

        void Link(int a, int b)
        {
            if (!floor[a] || !floor[b] || Mathf.Abs(centers[a].y - centers[b].y) > UserMap.Rise + .01f) return;
            exits[a, degree[a]++] = b;
            exits[b, degree[b]++] = a;
        }

        int Cell(Vector3 pos)
        {
            int x = Mathf.FloorToInt(pos.x / UserMap.CellSize + side * .5f);
            int z = Mathf.FloorToInt(-pos.z / UserMap.CellSize + side * .5f);
            if (x < 0 || x >= side || z < 0 || z >= side) return -1;
            int i = z * side + x;
            return floor[i] ? i : -1;
        }

        // Probe both sides of the body rather than trusting one ray across a
        // diagonal gap. Strafing is limited to continuous, level ground.
        bool Clear(Vector3 from, Vector3 delta)
        {
            var edge = Vector3.Cross(Vector3.up, delta.normalized) * .55f;
            for (int k = 1; k <= 4; k++)
            {
                var p = from + delta * (k * .25f);
                int a = Cell(p + edge), b = Cell(p - edge);
                if (a < 0 || b < 0 || Mathf.Abs(centers[a].y - from.y) > .4f ||
                    Mathf.Abs(centers[b].y - from.y) > .4f) return false;
            }
            return true;
        }

        public Vector3 Waypoint(Vector3 pos, Vector3 goal, Vector3 strafe)
        {
            int start = Cell(pos);
            if (start < 0)
            {
                // Recover after a blast puts a bot on a crate or pad.
                float nearest = float.MaxValue;
                for (int i = 0; i < floor.Length; i++)
                {
                    if (!floor[i] || centers[i].y > pos.y + 1.25f) continue;
                    float d = (centers[i] - pos).sqrMagnitude;
                    if (d < nearest) { start = i; nearest = d; }
                }
                return start < 0 ? pos : centers[start];
            }

            if (strafe.sqrMagnitude > .01f)
            {
                Vector3 sidestep = strafe.normalized * 3.1f;
                if (Clear(pos, sidestep)) return pos + sidestep;
                if (Clear(pos, -sidestep)) return pos - sidestep;
            }

            // Find a shortest route, falling back to the nearest reachable
            // viewpoint if the target is airborne or on a disconnected island.
            int dest = Cell(goal), best = start, head = 0, tail = 0;
            float score = float.MaxValue;
            seen[start] = ++search;
            first[start] = start;
            queue[tail++] = start;
            while (head < tail)
            {
                int i = queue[head++];
                if (i == dest) { best = i; break; }
                float d = (goal - centers[i]).sqrMagnitude;
                if (d < score) { score = d; best = i; }
                for (int k = 0; k < degree[i]; k++)
                {
                    int next = exits[i, k];
                    if (seen[next] == search) continue;
                    seen[next] = search;
                    first[next] = i == start ? next : first[i];
                    queue[tail++] = next;
                }
            }
            var here = centers[start];
            var aim = centers[first[best]];
            var along = (aim - here); along.y = 0;
            var offset = pos - here; offset.y = 0;
            // Square up before turning a tight corner or jumping a step.
            if (along.sqrMagnitude > 0 && Vector3.Cross(offset, along.normalized).magnitude > 1.05f)
                return here;
            return aim;
        }

        public Vector3 Steer(Bro bro, Vector3 aim, out bool jump)
        {
            Vector3 pos = bro.transform.position;
            Vector3 delta = aim - pos;
            bool uphill = delta.y > .48f;
            delta.y = 0;
            float distance = delta.magnitude;
            var velocity = bro.velocity; velocity.y = 0;
            jump = false;
            if (!bro.Grounded) return delta.normalized;
            // Walk towards the landing, then jump with enough forward momentum
            // to clear the riser without carrying past a one-tile platform.
            float speed = uphill ? 5.8f : 7.4f;
            float forward = Vector3.Dot(velocity, delta.normalized);
            if (uphill && !bro.InLowGravity)
            {
                if (distance < 2.7f && forward < 2f) return -delta.normalized * .45f;
                jump = distance <= 3.85f && forward > 3f && forward < 6.9f &&
                    (velocity - delta.normalized * forward).sqrMagnitude < 2;
            }
            float max = bro.maxSpeed * (Time.time < bro.SpeedUntil ? 1.4f : 1);
            Vector3 wanted = delta.normalized * Mathf.Min(speed, distance * 4);
            // Counter sideways momentum before it carries the bot off a bend.
            var correction = Vector3.ClampMagnitude(wanted - velocity, 2.6f);
            return Vector3.ClampMagnitude((wanted + correction * .45f) / max, 1);
        }
    }
}
