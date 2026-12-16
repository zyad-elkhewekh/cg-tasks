using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection.Metadata;
using CGUtilities;

namespace CGAlgorithms.Algorithms.PolygonTriangulation
{
    //tringulate any Y-Monotone Triangle in O(n) time
    class MonotoneTriangulation : Algorithm
    {
        
        //for more accuracy in the equal
        private const double Epsilon = 1e-9;

        public override void Run(
            List<Point> points,
            List<Line> lines,
            List<Polygon> polygons,
            ref List<Point> outPoints,
            ref List<Line> outLines,
            ref List<Polygon> outPolygons)
        {
            //Some edge cases handeling
            if (outPoints == null) outPoints = new List<Point>();
            else outPoints.Clear();
            if (outLines == null) outLines = new List<Line>();
            else outLines.Clear();
            if (outPolygons == null) outPolygons = new List<Polygon>();
            else outPolygons.Clear();

            //handeling deffrint input cases
            if (polygons != null && polygons.Count > 0)
            {
                foreach (Polygon polygon in polygons)
                    Triangulate(polygon, outLines, outPolygons);
            }
            else if (lines != null && lines.Count >= 3)
            {
                Triangulate(new Polygon(lines), outLines, outPolygons);
            }
            else if (points != null && points.Count >= 3)
            {
                List<Line> boundary = new List<Line>(points.Count);
                for (int i = 0; i < points.Count; i++)
                    boundary.Add(new Line(points[i], points[(i + 1) % points.Count]));
                Triangulate(new Polygon(boundary), outLines, outPolygons);
            }
        }

        private static void Triangulate(Polygon polygon, List<Line> diagonals, List<Polygon> triangles)
        {
            //use extraction function initialized down
            List<Point> vertices = ExtractVertices(polygon);
            int n = vertices.Count;
            if (n < 3) return; //handeling one line/one point cases

            //make sure the input is counter clock wise as the code uses the points in CCW
            if (SignedArea(vertices) < 0)
                vertices.Reverse();

            //handeling three points case (triangle)
            if (n == 3)
            {
                AddTriangle(vertices, 0, 1, 2, triangles, new List<Line>(), new HashSet<(int, int)>());
                return;
            }

            //gitting the top and bottom most points
            int top = 0;
            int bottom = 0;
            for (int i = 1; i < n; i++)
            {
                if (IsAbove(vertices[i], vertices[top])) top = i;
                if (IsAbove(vertices[bottom], vertices[i])) bottom = i;
            }

            //if index = 0 then left chain, if index = 1 then right chain
            int[] chain = new int[n];
            int walk = (top - 1 + n) % n;
            while (walk != bottom)
            {
                chain[walk] = 1;
                walk = (walk - 1 + n) % n;
            }

            //creats the list of indici's that we draw the diagonals from it in order
            List<int> leftChain = GetChain(top, bottom, n, forward: true);
            List<int> rightChain = GetChain(top, bottom, n, forward: false);
            List<int> order = new List<int>(n) { top };
            int leftIndex = 1;
            int rightIndex = 1;
            while (leftIndex < leftChain.Count - 1 || rightIndex < rightChain.Count - 1)
            {
                //if left are done then we only add the rest of the rights
                //else if right are done then we only add the rest of the lefts
                //else we check which is above which and add the top one
                if (leftIndex >= leftChain.Count - 1)
                {
                    order.Add(rightChain[rightIndex++]);
                }
                else if (rightIndex >= rightChain.Count - 1)
                {
                    order.Add(leftChain[leftIndex++]);
                }
                else
                {
                    int leftVertex = leftChain[leftIndex];
                    int rightVertex = rightChain[rightIndex];
                    if (IsAbove(vertices[leftVertex], vertices[rightVertex]))
                    {
                        order.Add(leftVertex);
                        leftIndex++;
                    }
                    else
                    {
                        order.Add(rightVertex);
                        rightIndex++;
                    }
                }
            }
            order.Add(bottom);


            //we use hash list to check fast, and ints as class point have no over ride for GetHashCode()
            List<int> stack = new List<int> { order[0], order[1] };
            HashSet<(int, int)> emittedDiagonals = new HashSet<(int, int)>();

            //making the diagonals according to the order we made previously
            for (int j = 2; j < n - 1; j++)
            {
                int current = order[j];
                int topOfStack = stack[stack.Count - 1];
                //points are infront of each other
                if (chain[current] != chain[topOfStack])
                {
                    int last = stack[stack.Count - 1];
                    stack.RemoveAt(stack.Count - 1);

                    while (stack.Count > 0)
                    {
                        int previous = stack[stack.Count - 1];
                        stack.RemoveAt(stack.Count - 1);
                        AddTriangle(vertices, current, last, previous, triangles, diagonals, emittedDiagonals);
                        last = previous;
                    }

                    stack.Clear();
                    stack.Add(order[j - 1]);
                    stack.Add(current);
                }
                //points are on the same side
                else
                {
                    int last = stack[stack.Count - 1];
                    stack.RemoveAt(stack.Count - 1);

                    while (stack.Count > 0)
                    {
                        int candidate = stack[stack.Count - 1];
                        double turn = Cross(vertices[current], vertices[last], vertices[candidate]);
                        bool diagonalInside = chain[current] == 0 ? turn < -Epsilon : turn > Epsilon;
                        if (!diagonalInside) break;

                        stack.RemoveAt(stack.Count - 1);
                        AddTriangle(vertices, current, last, candidate, triangles, diagonals, emittedDiagonals);
                        last = candidate;
                    }

                    stack.Add(last);
                    stack.Add(current);
                }
            }

            //finishes the remaining points of the stack of there is still any
            int finalVertex = order[n - 1];
            int finalLast = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            while (stack.Count > 0)
            {
                int previous = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                AddTriangle(vertices, finalVertex, finalLast, previous, triangles, diagonals, emittedDiagonals);
                finalLast = previous;
            }
        }

        //adds a diagonal to the diagonals list
        private static void AddDiagonal(
            List<Point> vertices,
            int a,
            int b,
            List<Line> diagonals,
            HashSet<(int, int)> emitted)
        {
            int n = vertices.Count;
            if (a == b || (a + 1) % n == b || (b + 1) % n == a)
                return; //handels if they are the some point or on they are already connected

            var key = a < b ? (a, b) : (b, a);
            if (emitted.Add(key))
                diagonals.Add(new Line(vertices[a], vertices[b]));
        }

        //adds a triangle to the triangles list
        private static void AddTriangle(
            List<Point> vertices,
            int a,
            int b,
            int c,
            List<Polygon> triangles,
            List<Line> diagonals,
            HashSet<(int, int)> emittedDiagonals)
        {
            if (Cross(vertices[a], vertices[b], vertices[c]) < 0)
            {
                int temp = b;
                b = c;
                c = temp;
            }

            Point pa = vertices[a];
            Point pb = vertices[b];
            Point pc = vertices[c];
            AddDiagonal(vertices, a, b, diagonals, emittedDiagonals);
            AddDiagonal(vertices, b, c, diagonals, emittedDiagonals);
            AddDiagonal(vertices, c, a, diagonals, emittedDiagonals);
            triangles.Add(new Polygon(new List<Line>
            {
                new Line(pa, pb),
                new Line(pb, pc),
                new Line(pc, pa)
            }));
        }

        //extract the verticeis from the polygon
        private static List<Point> ExtractVertices(Polygon polygon)
        {
            List<Point> vertices = new List<Point>();
            if (polygon == null || polygon.lines == null) return vertices; //handles null and empty cases

            foreach (Line edge in polygon.lines)
            {
                if (edge == null || edge.Start == null) continue;
                if (vertices.Count == 0 || !vertices[vertices.Count - 1].Equals(edge.Start))
                    vertices.Add(edge.Start);
            }

            if (vertices.Count > 1 && vertices[vertices.Count - 1].Equals(vertices[0]))
                vertices.RemoveAt(vertices.Count - 1);
            return vertices;
        }

        //extract the top and bottom chains
        private static List<int> GetChain(int top, int bottom, int count, bool forward)
        {
            List<int> chain = new List<int> { top };
            int current = top;
            while (current != bottom)
            {
                //moves forword or backword acording to the value of foroward
                current = forward ? (current + 1) % count : (current - 1 + count) % count;
                chain.Add(current);
            }
            return chain;
        }

        //checks if point 'a' above point 'b' (if same hight then check of 'a' of left of 'b')
        private static bool IsAbove(Point a, Point b)
        {
            if (a.Y != b.Y) return a.Y > b.Y;
            return a.X < b.X;
        }

        //make 'a' cross product 'b' cross product 'c'
        private static double Cross(Point a, Point b, Point c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        //gits the signed area of the polygon created by the verticies to know it's circle direction (CW or CCW)
        private static double SignedArea(List<Point> vertices)
        {
            double area = 0;
            for (int i = 0; i < vertices.Count; i++)
            {
                Point a = vertices[i];
                Point b = vertices[(i + 1) % vertices.Count];
                area += a.X * b.Y - b.X * a.Y;
            }
            return area / 2;
        }

        public override string ToString()
        {
            return "Monotone Triangulation";
        }
    }
}
