using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.NPC
{
    /// <summary>
    /// Shortest walk between two points around rectangular building footprints. The walk bends only
    /// at the corners of the footprints, a little away from them. A point inside a footprint, such as
    /// an entrance on its edge, is reached through the nearest side.
    /// </summary>
    public static class Footpath
    {
        // How far guests keep from a footprint, and how much further out the corners are.
        private const float Clearance = 0.1f;
        private const float Margin = 0.05f;

        private static readonly List<Vector2> Nodes = new();
        private static readonly List<float> Distances = new();
        private static readonly List<int> Previous = new();
        private static readonly List<bool> Done = new();

        /// <summary>Adds the waypoints after <paramref name="from"/> to <paramref name="path"/>, the last one is <paramref name="to"/>.</summary>
        public static void Find(Vector2 from, Vector2 to, IReadOnlyList<Rect> footprints, List<Vector2> path)
        {
            Vector2 start = StepOut(from, footprints);
            Vector2 goal = StepOut(to, footprints);
            if (start != from) path.Add(start);

            Nodes.Clear();
            Nodes.Add(start);
            Nodes.Add(goal);
            foreach (var footprint in footprints)
            {
                Rect corners = Grow(footprint, Clearance + Margin);
                AddCorner(new Vector2(corners.xMin, corners.yMin), footprints);
                AddCorner(new Vector2(corners.xMin, corners.yMax), footprints);
                AddCorner(new Vector2(corners.xMax, corners.yMin), footprints);
                AddCorner(new Vector2(corners.xMax, corners.yMax), footprints);
            }

            int insertAt = path.Count;
            if (ShortestRoute(footprints))
            {
                // Previous[] leads from the goal back to the start, which is already walked.
                for (int node = 1; node != 0; node = Previous[node]) path.Insert(insertAt, Nodes[node]);
            }
            else
            {
                path.Add(goal);
            }

            if (goal != to) path.Add(to);
        }

        // Dijkstra over the corners that see each other, from node 0 (start) to node 1 (goal).
        private static bool ShortestRoute(IReadOnlyList<Rect> footprints)
        {
            Distances.Clear();
            Previous.Clear();
            Done.Clear();
            for (int i = 0; i < Nodes.Count; i++)
            {
                Distances.Add(i == 0 ? 0f : float.PositiveInfinity);
                Previous.Add(-1);
                Done.Add(false);
            }

            while (true)
            {
                int current = -1;
                for (int i = 0; i < Nodes.Count; i++)
                {
                    if (!Done[i] && !float.IsPositiveInfinity(Distances[i]) && (current < 0 || Distances[i] < Distances[current])) current = i;
                }

                if (current < 0) return false;
                if (current == 1) return true;
                Done[current] = true;

                for (int next = 0; next < Nodes.Count; next++)
                {
                    if (Done[next] || !IsClear(Nodes[current], Nodes[next], footprints)) continue;
                    float distance = Distances[current] + Vector2.Distance(Nodes[current], Nodes[next]);
                    if (distance >= Distances[next]) continue;
                    Distances[next] = distance;
                    Previous[next] = current;
                }
            }
        }

        private static void AddCorner(Vector2 corner, IReadOnlyList<Rect> footprints)
        {
            foreach (var footprint in footprints)
            {
                if (Grow(footprint, Clearance).Contains(corner)) return;
            }

            Nodes.Add(corner);
        }

        // Moves a point inside a footprint to just outside its nearest side.
        private static Vector2 StepOut(Vector2 point, IReadOnlyList<Rect> footprints)
        {
            foreach (var footprint in footprints)
            {
                Rect blocked = Grow(footprint, Clearance);
                if (!blocked.Contains(point)) continue;

                float left = point.x - blocked.xMin, right = blocked.xMax - point.x;
                float bottom = point.y - blocked.yMin, top = blocked.yMax - point.y;
                float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));
                if (nearest == left) return new Vector2(blocked.xMin - Margin, point.y);
                if (nearest == right) return new Vector2(blocked.xMax + Margin, point.y);
                if (nearest == bottom) return new Vector2(point.x, blocked.yMin - Margin);
                return new Vector2(point.x, blocked.yMax + Margin);
            }

            return point;
        }

        private static bool IsClear(Vector2 from, Vector2 to, IReadOnlyList<Rect> footprints)
        {
            foreach (var footprint in footprints)
            {
                if (Crosses(from, to, Grow(footprint, Clearance))) return false;
            }

            return true;
        }

        // Liang-Barsky clipping. True when part of the segment lies strictly inside the rectangle.
        private static bool Crosses(Vector2 from, Vector2 to, Rect rect)
        {
            Vector2 delta = to - from;
            float enter = 0f, exit = 1f;
            return Clip(-delta.x, from.x - rect.xMin, ref enter, ref exit)
                && Clip(delta.x, rect.xMax - from.x, ref enter, ref exit)
                && Clip(-delta.y, from.y - rect.yMin, ref enter, ref exit)
                && Clip(delta.y, rect.yMax - from.y, ref enter, ref exit)
                && exit - enter > 0.0001f;
        }

        private static bool Clip(float direction, float distance, ref float enter, ref float exit)
        {
            if (Mathf.Abs(direction) < 0.000001f) return distance > 0f;

            float t = distance / direction;
            if (direction < 0f)
            {
                if (t > exit) return false;
                enter = Mathf.Max(enter, t);
            }
            else
            {
                if (t < enter) return false;
                exit = Mathf.Min(exit, t);
            }

            return true;
        }

        private static Rect Grow(Rect rect, float amount) =>
            new(rect.xMin - amount, rect.yMin - amount, rect.width + 2f * amount, rect.height + 2f * amount);
    }
}
