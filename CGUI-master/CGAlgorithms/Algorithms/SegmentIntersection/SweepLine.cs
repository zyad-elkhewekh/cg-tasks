using System;
using System.Collections.Generic;
using System.Globalization;
using CGUtilities;
using CGUtilities.DataStructures;

namespace CGAlgorithms.Algorithms.SegmentIntersection
{

    class SweepLine : Algorithm
    {
        private class Seg
        {
            public int Id;
            public Point L, R;       
            public double Slope;      
            public bool Vertical;
        }

        private class Event
        {
            public double X, Y;
            public List<Seg> U = new List<Seg>();   
        }

        private double px, py;         
        private bool after;            

        private OrderedSet<Event> events;
        private OrderedSet<Seg> status;
        private HashSet<string> reported;

        private static double Eps { get { return Constants.Epsilon; } }

   
        private double YAt(Seg s, double x, double y)
        {
            if (s.Vertical) return Math.Min(Math.Max(y, s.L.Y), s.R.Y);
            return s.L.Y + s.Slope * (x - s.L.X);
        }

        private int CompareSegs(Seg a, Seg b)
        {
            if (a.Id == b.Id) return 0;
            double ya = YAt(a, px, py), yb = YAt(b, px, py);
            if (Math.Abs(ya - yb) > Eps) return ya < yb ? -1 : 1;
            int c = a.Slope.CompareTo(b.Slope);               
            if (c != 0) return after ? c : -c;
            return a.Id.CompareTo(b.Id);
        }

        // event queue order: left to right, then bottom to top
        private int CompareEvents(Event a, Event b)
        {
            if (Math.Abs(a.X - b.X) > Eps) return a.X.CompareTo(b.X);
            if (Math.Abs(a.Y - b.Y) > Eps) return a.Y.CompareTo(b.Y);
            return 0;
        }


        private int CompareToPoint(Seg s, Seg unused)
        {
            double y = YAt(s, px, py);
            if (Math.Abs(y - py) <= Eps) return 0;
            return y < py ? -1 : 1;
        }


        private static Point Intersect(Seg a, Seg b)
        {
            Point d1 = a.L.Vector(a.R);
            Point d2 = b.L.Vector(b.R);
            double denom = HelperMethods.CrossProduct(d1, d2);
            if (Math.Abs(denom) <= 1e-12 * d1.Magnitude() * d2.Magnitude()) return null;  
            Point w = a.L.Vector(b.L);
            double t = HelperMethods.CrossProduct(w, d2) / denom;
            double u = HelperMethods.CrossProduct(w, d1) / denom;
            double e = 1e-9;
            if (t < -e || t > 1 + e || u < -e || u > 1 + e) return null;
            t = Math.Min(1, Math.Max(0, t));
            return new Point(a.L.X + t * d1.X, a.L.Y + t * d1.Y);
        }

        private void AddEvent(double x, double y, Seg starting)
        {
            Event probe = new Event { X = x, Y = y };
            Event found;
            if (events.TryGetItem(probe, out found)) probe = found; else events.Add(probe);
            if (starting != null) probe.U.Add(starting);
        }

    
        private void CheckPair(Seg a, Seg b)
        {
            if (a == null || b == null) return;
            Point p = Intersect(a, b);
            if (p == null) return;
            bool ahead = p.X > px + Eps || (Math.Abs(p.X - px) <= Eps && p.Y > py + Eps);
            if (ahead) AddEvent(p.X, p.Y, null);
        }

        private Seg SegAt(int i) { return (i >= 0 && i < status.Count) ? status[i] : null; }

     
        public override void Run(List<CGUtilities.Point> points, List<CGUtilities.Line> lines, List<CGUtilities.Polygon> polygons, ref List<CGUtilities.Point> outPoints, ref List<CGUtilities.Line> outLines, ref List<CGUtilities.Polygon> outPolygons)
        {
            events = new OrderedSet<Event>(CompareEvents);
            status = new OrderedSet<Seg>(CompareSegs);
            reported = new HashSet<string>();

            // 1) build segments and the initial events
            int id = 0;
            foreach (Line ln in lines)
            {
                Point p = ln.Start, q = ln.End;
                if (Math.Abs(p.X - q.X) <= Eps && Math.Abs(p.Y - q.Y) <= Eps) continue;  
                bool swap = q.X < p.X - Eps || (Math.Abs(q.X - p.X) <= Eps && q.Y < p.Y);
                if (swap) { Point t = p; p = q; q = t; }

                bool vertical = Math.Abs(q.X - p.X) <= Eps;
                Seg s = new Seg
                {
                    Id = id++, L = p, R = q, Vertical = vertical,
                    Slope = vertical ? double.PositiveInfinity : (q.Y - p.Y) / (q.X - p.X)
                };
                AddEvent(p.X, p.Y, s);
                AddEvent(q.X, q.Y, null);
            }

            Func<Seg, Seg, int> toPoint = CompareToPoint;
            Seg probeSeg = new Seg { Id = -1 };

            while (events.Count > 0)
            {
                Event e = events.RemoveFirst();
                px = e.X; py = e.Y;
                after = false;                                    

                // segments already in the status that contain the event point (contiguous block)
                int start = status.IndexOf(probeSeg, toPoint);
                List<Seg> lower = new List<Seg>();                 
                List<Seg> inner = new List<Seg>();                   
                if (start >= 0)
                {
                    for (int i = start; i < status.Count; i++)
                    {
                        Seg s = status[i];
                        if (CompareToPoint(s, null) != 0) break;
                        if (Math.Abs(s.R.X - px) <= Eps && Math.Abs(s.R.Y - py) <= Eps) lower.Add(s); else inner.Add(s);
                    }
                }

               
                if (e.U.Count + lower.Count + inner.Count >= 2) Report(px, py, outPoints);

                // remove L and C, then re-insert C and U ordered just AFTER the point
                foreach (Seg s in lower) status.Remove(s);
                foreach (Seg s in inner) status.Remove(s);

                after = true;
                List<Seg> ins = new List<Seg>(inner);
                ins.AddRange(e.U);
                foreach (Seg s in ins) status.Add(s);

                if (ins.Count == 0)
                {
                    if (start >= 0) CheckPair(SegAt(start - 1), SegAt(start));  
                }
                else
                {
                    int lo = int.MaxValue, hi = -1;
                    foreach (Seg s in ins)
                    {
                        int k = status.IndexOf(s);
                        if (k < lo) lo = k;
                        if (k > hi) hi = k;
                    }
                    CheckPair(SegAt(lo - 1), SegAt(lo));
                    CheckPair(SegAt(hi), SegAt(hi + 1));
                }
            }
        }

        private void Report(double x, double y, List<Point> outPoints)
        {
            string key = Math.Round(x, 5).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(y, 5).ToString(CultureInfo.InvariantCulture);
            if (reported.Add(key)) outPoints.Add(new Point(x, y));
        }

        public override string ToString()
        {
            return "Sweep Line";
        }
    }
}
