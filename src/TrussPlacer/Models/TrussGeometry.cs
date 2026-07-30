using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace TrussPlacer.Models
{
    public class TrussMember
    {
        public TrussMemberKind Kind { get; }

        public Point Start { get; }

        public Point End { get; }

        public double Length
        {
            get { return (End - Start).Length; }
        }

        public TrussMember(TrussMemberKind kind, Point start, Point end)
        {
            Kind = kind;
            Start = start;
            End = end;
        }
    }

    public class TrussGeometry
    {
        public IReadOnlyList<TrussMember> Members { get; }

        public IReadOnlyList<Point> Nodes { get; }

        public double SpanMm { get; }

        public double HeightMm { get; }

        public int BottomCount
        {
            get { return Members.Count(m => m.Kind == TrussMemberKind.BottomChord); }
        }

        public int TopCount
        {
            get { return Members.Count(m => m.Kind == TrussMemberKind.TopChord); }
        }

        public int VerticalCount
        {
            get { return Members.Count(m => m.Kind == TrussMemberKind.Vertical); }
        }

        public int DiagonalCount
        {
            get { return Members.Count(m => m.Kind == TrussMemberKind.Diagonal); }
        }

        public TrussGeometry(
            IReadOnlyList<TrussMember> members,
            double spanMm,
            double heightMm,
            IReadOnlyList<Point> nodes = null)
        {
            Members = members;
            SpanMm = spanMm;
            HeightMm = heightMm;
            if (nodes != null)
                Nodes = nodes;
            else
                Nodes = DeriveNodes(members);
        }

        public IReadOnlyList<Point> GetSupportPoints()
        {
            const double tol = 0.5;

            var all = Members.SelectMany(m => new[] { m.Start, m.End }).ToList();
            if (all.Count == 0)
                return Array.Empty<Point>();

            var minX = all.Min(p => p.X);
            var maxX = all.Max(p => p.X);

            Point? left = ResolveBearing(minX, tol);
            Point? right = ResolveBearing(maxX, tol);

            if (left == null || right == null)
                return Array.Empty<Point>();

            return new[] { left.Value, right.Value };
        }

        private Point? ResolveBearing(double x, double tol)
        {
            Point? bottom = PickBearingPoint(TrussMemberKind.BottomChord, x, tol, true);
            if (bottom != null)
                return bottom;

            return PickBearingPoint(TrussMemberKind.TopChord, x, tol, false);
        }

        private Point? PickBearingPoint(TrussMemberKind kind, double x, double tol, bool lowest)
        {
            var pts = Members
                .Where(m => m.Kind == kind)
                .SelectMany(m => new[] { m.Start, m.End })
                .Where(p => Math.Abs(p.X - x) <= tol)
                .ToList();

            if (pts.Count == 0)
                return null;

            if (lowest)
                return pts.OrderBy(p => p.Y).First();

            return pts.OrderByDescending(p => p.Y).First();
        }

        private static IReadOnlyList<Point> DeriveNodes(IReadOnlyList<TrussMember> members)
        {
            const double tol = 0.05;
            var nodes = new List<Point>();

            foreach (var m in members)
            {
                AddNode(nodes, m.Start, tol);
                AddNode(nodes, m.End, tol);
            }

            return nodes;
        }

        private static void AddNode(List<Point> nodes, Point p, double tol)
        {
            foreach (var n in nodes)
            {
                if (Math.Abs(n.X - p.X) <= tol && Math.Abs(n.Y - p.Y) <= tol)
                    return;
            }

            nodes.Add(p);
        }
    }
}
