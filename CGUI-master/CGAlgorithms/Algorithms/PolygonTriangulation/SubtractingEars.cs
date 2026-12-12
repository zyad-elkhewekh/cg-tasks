using System;
using CGUtilities;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using cguh = CGUtilities.HelperMethods;

namespace CGAlgorithms.Algorithms.PolygonTriangulation
{
    class SubtractingEars : Algorithm
    {
        public override void Run(List<CGUtilities.Point> points, List<CGUtilities.Line> lines, List<CGUtilities.Polygon> polygons, ref List<CGUtilities.Point> outPoints, ref List<CGUtilities.Line> outLines, ref List<CGUtilities.Polygon> outPolygons)
        {
            List<Point> verts = new List<Point>();
            if (polygons != null && polygons.Count > 0 && polygons[0].lines.Count > 0)
            {
                foreach (Line l in polygons[0].lines) verts.Add(l.Start);
            }
            else if (lines != null && lines.Count > 0)
            {
                foreach (Line l in lines) verts.Add(l.Start);
            }
            else
            {
                verts.AddRange(points);
            }

            // drop a closing duplicate if the last vertex repeats the first
            if (verts.Count > 1 && verts[verts.Count - 1].Equals(verts[0]))
                verts.RemoveAt(verts.Count - 1);

            int n = verts.Count;
            if (n < 3) return;
            if (n == 3)
            {
                outPolygons.Add(MakeTriangle(verts[0], verts[1], verts[2]));
                return;
            }

            // make it counter-clockwise so "Left" means convex
            List<Point> poly = new List<Point>(verts);
            if (SignedArea(poly) < 0) poly.Reverse();

            int[] prev = new int[n], next = new int[n];
            bool[] isEar = new bool[n];
            bool[] removed = new bool[n];
            for (int i = 0; i < n; i++)
            {
                prev[i] = (i - 1 + n) % n;
                next[i] = (i + 1) % n;
            }

            for (int i = 0; i < n; i++)
                isEar[i] = IsEar(poly, prev, next, removed, i);

            int remaining = n;
            while (remaining > 3)
            {
                int ear = -1;
                for (int i = 0; i < n; i++)
                    if (!removed[i] && isEar[i]) { ear = i; break; }
                if (ear == -1) break;

                int p = prev[ear], q = next[ear];
                outLines.Add(new Line(poly[p], poly[q]));
                outPolygons.Add(MakeTriangle(poly[p], poly[ear], poly[q]));

                removed[ear] = true;
                next[p] = q;
                prev[q] = p;
                remaining--;

                isEar[p] = IsEar(poly, prev, next, removed, p);
                isEar[q] = IsEar(poly, prev, next, removed, q);
            }

            if (remaining == 3)
            {
                int s = 0;
                while (removed[s]) s++;
                outPolygons.Add(MakeTriangle(poly[prev[s]], poly[s], poly[next[s]]));
            }
        }

        private static Polygon MakeTriangle(Point a, Point b, Point c)
        {
            return new Polygon(new List<Line> { new Line(a, b), new Line(b, c), new Line(c, a) });
        }

        private static bool IsEar(List<Point> poly, int[] prev, int[] next, bool[] removed, int cur)
        {
            int pi = prev[cur], ni = next[cur];
            Point a = poly[pi], b = poly[cur], c = poly[ni];

            if (cguh.CheckTurn(new Line(a, b), c) != Enums.TurnType.Left)
                return false;

            for (int k = next[ni]; k != pi; k = next[k])
            {
                if (cguh.PointInTriangle(poly[k], a, b, c) != Enums.PointInPolygon.Outside)
                    return false;
            }
            return true;
        }

        private static double SignedArea(List<Point> poly)
        {
            double sum = 0;
            for (int i = 0; i < poly.Count; i++)
            {
                Point p = poly[i], q = poly[(i + 1) % poly.Count];
                sum += p.X * q.Y - q.X * p.Y;
            }
            return sum / 2; // > 0 means counter-clockwise
        }

        public override string ToString()
        {
            return "Subtracting Ears";
        }
    }
}
