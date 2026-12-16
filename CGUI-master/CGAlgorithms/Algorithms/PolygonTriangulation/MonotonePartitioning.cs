using System;
using System.Collections.Generic;
using CGUtilities;
using CGUtilities.DataStructures;

namespace CGAlgorithms.Algorithms.PolygonTriangulation
{
    /// <summary>
    /// Partitions a simple polygon into y-monotone subpolygons in O(n log n) time
    /// using a top-to-bottom horizontal plane sweep (Lee & Preparata / de Berg MakeMonotone).
    /// Outputs the inserted internal diagonals in outLines and the resulting y-monotone
    /// subpolygons in outPolygons.
    /// </summary>
    public class MonotonePartitioning : Algorithm
    {
        private enum VertexType
        {
            Start,
            Split,
            End,
            Merge,
            RegularLeftChain,   // Interior lies to the right (downward boundary edge)
            RegularRightChain   // Interior lies to the left (upward boundary edge)
        }

        private class StatusEdge
        {
            public int Index;
            public Point Top;
            public Point Bottom;
        }

        private double sweepY;

        private static double XAt(StatusEdge e, double y)
        {
            if (e.Top.Y == e.Bottom.Y)
                return e.Bottom.X;
            return e.Top.X + (y - e.Top.Y) * (e.Bottom.X - e.Top.X) / (e.Bottom.Y - e.Top.Y);
        }

        private int CompareStatusEdges(StatusEdge a, StatusEdge b)
        {
            if (a.Index == b.Index) return 0;
            double xa = XAt(a, sweepY);
            double xb = XAt(b, sweepY);
            int cmp = xa.CompareTo(xb);
            if (cmp != 0) return cmp;
            return a.Index.CompareTo(b.Index);
        }

        /// <summary>
        /// Strict total order for vertices: higher Y comes first; ties broken by smaller X.
        /// </summary>
        private static bool IsAbove(Point a, Point b)
        {
            if (a.Y != b.Y) return a.Y > b.Y;
            return a.X < b.X;
        }

        private static double CrossProduct(Point a, Point b, Point c)
        {
            double val = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(val) < 1e-9) return 0.0;
            return val;
        }

        public override void Run(
            List<Point> points, List<Line> lines, List<Polygon> polygons,
            ref List<Point> outPoints, ref List<Line> outLines, ref List<Polygon> outPolygons)
        {
            if (outPoints == null) outPoints = new List<Point>();
            else outPoints.Clear();
            if (outLines == null) outLines = new List<Line>();
            else outLines.Clear();
            if (outPolygons == null) outPolygons = new List<Polygon>();
            else outPolygons.Clear();

            List<Polygon> inputPolygons = new List<Polygon>();
            if (polygons != null && polygons.Count > 0)
            {
                inputPolygons.AddRange(polygons);
            }
            else if (lines != null && lines.Count >= 3)
            {
                inputPolygons.Add(new Polygon(lines));
            }

            foreach (Polygon poly in inputPolygons)
            {
                PartitionPolygon(poly, outLines, outPolygons);
            }
        }

        private void PartitionPolygon(Polygon poly, List<Line> outLines, List<Polygon> outPolygons)
        {
            List<Point> verts = ExtractVertices(poly);
            int n = verts.Count;
            if (n < 3) return;

            if (n == 3)
            {
                outPolygons.Add(BuildPolygonFromIndices(verts, new List<int> { 0, 1, 2 }));
                return;
            }

            // Step 1: Ensure Counter-Clockwise (CCW) orientation so interior is always to the left of directed edges
            if (SignedAreaDoubled(verts) < 0)
            {
                verts.Reverse();
            }

            // Step 2: Classify every vertex into one of the 5 types
            VertexType[] types = new VertexType[n];
            for (int i = 0; i < n; i++)
            {
                Point prev = verts[(i - 1 + n) % n];
                Point curr = verts[i];
                Point next = verts[(i + 1) % n];

                bool prevBelow = IsAbove(curr, prev);
                bool nextBelow = IsAbove(curr, next);
                double cross = CrossProduct(prev, curr, next);

                if (prevBelow && nextBelow)
                {
                    types[i] = cross >= 0 ? VertexType.Start : VertexType.Split;
                }
                else if (!prevBelow && !nextBelow)
                {
                    types[i] = cross >= 0 ? VertexType.End : VertexType.Merge;
                }
                else
                {
                    types[i] = IsAbove(prev, curr) ? VertexType.RegularLeftChain : VertexType.RegularRightChain;
                }
            }

            // Step 3: Event Queue — sort vertex indices top-to-bottom (higher Y first, smaller X on tie)
            List<int> order = new List<int>(n);
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((i, j) =>
            {
                if (i == j) return 0;
                return IsAbove(verts[i], verts[j]) ? -1 : 1;
            });

            // Step 4: Initialize Sweep-Line Status T and Helper map
            StatusEdge[] edgeItems = new StatusEdge[n];
            for (int i = 0; i < n; i++)
            {
                Point a = verts[i];
                Point b = verts[(i + 1) % n];
                if (IsAbove(a, b))
                {
                    edgeItems[i] = new StatusEdge { Index = i, Top = a, Bottom = b };
                }
            }

            OrderedSet<StatusEdge> status = new OrderedSet<StatusEdge>(CompareStatusEdges);
            int[] helper = new int[n];
            for (int i = 0; i < n; i++) helper[i] = -1;

            List<(int u, int v)> diagonals = new List<(int u, int v)>();
            HashSet<(int, int)> seenDiagonals = new HashSet<(int, int)>();

            void AddDiagonal(int u, int v)
            {
                if (u == v) return;
                int a = Math.Min(u, v);
                int b = Math.Max(u, v);
                if (seenDiagonals.Add((a, b)))
                {
                    diagonals.Add((u, v));
                    outLines.Add(new Line(verts[u], verts[v]));
                }
            }

            StatusEdge FindLeftEdge(Point v)
            {
                StatusEdge probe = new StatusEdge { Index = -1, Top = v, Bottom = v };
                status.Add(probe);
                int idx = status.IndexOf(probe);
                StatusEdge left = idx > 0 ? status[idx - 1] : null;
                status.Remove(probe);
                return left;
            }

            // Step 5: Process all events from top to bottom
            foreach (int i in order)
            {
                Point v = verts[i];
                sweepY = v.Y;
                int prevEdge = (i - 1 + n) % n;

                switch (types[i])
                {
                    case VertexType.Start:
                        status.Add(edgeItems[i]);
                        helper[i] = i;
                        break;

                    case VertexType.End:
                        if (helper[prevEdge] != -1 && types[helper[prevEdge]] == VertexType.Merge)
                        {
                            AddDiagonal(i, helper[prevEdge]);
                        }
                        if (edgeItems[prevEdge] != null) status.Remove(edgeItems[prevEdge]);
                        break;

                    case VertexType.Split:
                        {
                            StatusEdge ej = FindLeftEdge(v);
                            if (ej != null)
                            {
                                AddDiagonal(i, helper[ej.Index]);
                                helper[ej.Index] = i;
                            }
                            status.Add(edgeItems[i]);
                            helper[i] = i;
                            break;
                        }

                    case VertexType.Merge:
                        if (helper[prevEdge] != -1 && types[helper[prevEdge]] == VertexType.Merge)
                        {
                            AddDiagonal(i, helper[prevEdge]);
                        }
                        if (edgeItems[prevEdge] != null) status.Remove(edgeItems[prevEdge]);

                        StatusEdge leftOfMerge = FindLeftEdge(v);
                        if (leftOfMerge != null)
                        {
                            if (helper[leftOfMerge.Index] != -1 && types[helper[leftOfMerge.Index]] == VertexType.Merge)
                            {
                                AddDiagonal(i, helper[leftOfMerge.Index]);
                            }
                            helper[leftOfMerge.Index] = i;
                        }
                        break;

                    case VertexType.RegularLeftChain:
                        if (helper[prevEdge] != -1 && types[helper[prevEdge]] == VertexType.Merge)
                        {
                            AddDiagonal(i, helper[prevEdge]);
                        }
                        if (edgeItems[prevEdge] != null) status.Remove(edgeItems[prevEdge]);
                        status.Add(edgeItems[i]);
                        helper[i] = i;
                        break;

                    case VertexType.RegularRightChain:
                        {
                            StatusEdge ej = FindLeftEdge(v);
                            if (ej != null)
                            {
                                if (helper[ej.Index] != -1 && types[helper[ej.Index]] == VertexType.Merge)
                                {
                                    AddDiagonal(i, helper[ej.Index]);
                                }
                                helper[ej.Index] = i;
                            }
                            break;
                        }
                }
            }

            // Step 6: Extract resulting y-monotone subpolygons into outPolygons
            if (diagonals.Count == 0)
            {
                List<int> allIndices = new List<int>(n);
                for (int i = 0; i < n; i++) allIndices.Add(i);
                outPolygons.Add(BuildPolygonFromIndices(verts, allIndices));
            }
            else
            {
                ExtractSubpolygons(verts, diagonals, outPolygons);
            }
        }

        private static void ExtractSubpolygons(List<Point> verts, List<(int u, int v)> diagonals, List<Polygon> outPolygons)
        {
            int n = verts.Count;
            List<(int u, int v)> halfEdges = new List<(int u, int v)>(n + 2 * diagonals.Count);
            for (int i = 0; i < n; i++)
            {
                halfEdges.Add((i, (i + 1) % n));
            }
            foreach (var d in diagonals)
            {
                halfEdges.Add((d.u, d.v));
                halfEdges.Add((d.v, d.u));
            }

            List<(double ang, int edgeIdx)>[] adj = new List<(double ang, int edgeIdx)>[n];
            for (int i = 0; i < n; i++) adj[i] = new List<(double, int)>();

            for (int idx = 0; idx < halfEdges.Count; idx++)
            {
                var (u, v) = halfEdges[idx];
                double ang = Math.Atan2(verts[v].Y - verts[u].Y, verts[v].X - verts[u].X);
                adj[u].Add((ang, idx));
            }

            for (int i = 0; i < n; i++)
            {
                adj[i].Sort((a, b) => a.ang.CompareTo(b.ang));
            }

            bool[] visited = new bool[halfEdges.Count];
            for (int startIdx = 0; startIdx < halfEdges.Count; startIdx++)
            {
                if (visited[startIdx]) continue;

                List<int> face = new List<int>();
                int curr = startIdx;
                while (!visited[curr])
                {
                    visited[curr] = true;
                    var (u, v) = halfEdges[curr];
                    face.Add(u);

                    double revAng = Math.Atan2(verts[u].Y - verts[v].Y, verts[u].X - verts[v].X);
                    var outList = adj[v];
                    int chosen = -1;
                    for (int k = outList.Count - 1; k >= 0; k--)
                    {
                        if (outList[k].ang < revAng - 1e-12)
                        {
                            chosen = outList[k].edgeIdx;
                            break;
                        }
                    }
                    if (chosen == -1) chosen = outList[outList.Count - 1].edgeIdx;
                    curr = chosen;
                }

                if (face.Count >= 3)
                {
                    outPolygons.Add(BuildPolygonFromIndices(verts, face));
                }
            }
        }

        private static Polygon BuildPolygonFromIndices(List<Point> verts, List<int> indices)
        {
            List<Line> polyLines = new List<Line>(indices.Count);
            for (int i = 0; i < indices.Count; i++)
            {
                Point a = verts[indices[i]];
                Point b = verts[indices[(i + 1) % indices.Count]];
                polyLines.Add(new Line(a, b));
            }
            return new Polygon(polyLines);
        }

        private static List<Point> ExtractVertices(Polygon poly)
        {
            List<Point> verts = new List<Point>();
            if (poly == null || poly.lines == null) return verts;
            foreach (Line l in poly.lines)
            {
                if (verts.Count == 0 || !verts[verts.Count - 1].Equals(l.Start))
                {
                    verts.Add(l.Start);
                }
            }
            if (verts.Count > 1 && verts[verts.Count - 1].Equals(verts[0]))
            {
                verts.RemoveAt(verts.Count - 1);
            }
            return verts;
        }

        private static double SignedAreaDoubled(List<Point> verts)
        {
            double sum = 0;
            int n = verts.Count;
            for (int i = 0; i < n; i++)
            {
                Point a = verts[i];
                Point b = verts[(i + 1) % n];
                sum += a.X * b.Y - b.X * a.Y;
            }
            return sum;
        }

        public override string ToString()
        {
            return "Monotone Partitioning";
        }
    }
}
