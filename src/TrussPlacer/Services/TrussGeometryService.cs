using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

using TrussPlacer.Models;

namespace TrussPlacer.Services
{
    public class TrussGeometryService
    {
        private const double NodeToleranceMm = 0.05;

        public TrussGeometry Build(
            TrussChordForm form,
            TrussWebKind web,
            double spanMm,
            double heightMm,
            double panelStepMm,
            double inclinationDegrees = 0,
            SlopeSide slopeSide = SlopeSide.Right,
            TriangularPitchKind triangularPitch = TriangularPitchKind.Gable,
            SlopeSide monoHighSide = SlopeSide.Right,
            double pitchDegrees = 15,
            double sidePostHeightMm = 1500)
        {
            if (spanMm <= 0) throw new ArgumentOutOfRangeException(nameof(spanMm));
            if (panelStepMm <= 0) throw new ArgumentOutOfRangeException(nameof(panelStepMm));
            if (inclinationDegrees < 0 || inclinationDegrees >= 80)
                throw new ArgumentOutOfRangeException(nameof(inclinationDegrees), "Угол наклона к горизонту: 0…80°.");

            if (form == TrussChordForm.Parallel)
            {
                if (heightMm <= 0)
                    throw new ArgumentOutOfRangeException(nameof(heightMm));
            }
            else
            {
                if (pitchDegrees <= 0 || pitchDegrees >= 80)
                    throw new ArgumentOutOfRangeException(nameof(pitchDegrees), "Угол ската: 0…80° (не включая границы).");
            }

            if (form == TrussChordForm.Trapezoidal && sidePostHeightMm <= 0)
                throw new ArgumentOutOfRangeException(nameof(sidePostHeightMm));

            var panelCount = Math.Max(2, (int)Math.Round(spanMm / panelStepMm));
            if (panelCount % 2 != 0) panelCount++;

            var step = spanMm / panelCount;

            var nodes = new NodeSet(NodeToleranceMm);
            var memberRefs = BuildMembers(
                nodes, form, web, spanMm, heightMm, panelCount, step,
                triangularPitch, monoHighSide, pitchDegrees, sidePostHeightMm);

            memberRefs = TrimChordsToWebNodes(memberRefs, nodes);

            NodeSet compactedNodes;
            memberRefs = CompactToUsedNodes(memberRefs, nodes, out compactedNodes);
            nodes = compactedNodes;

            if (Math.Abs(inclinationDegrees) > 1e-9)
            {
                var pivotSpan = nodes.Count == 0 ? spanMm : nodes.Max(p => p.X);
                ApplyInclination(nodes, pivotSpan, inclinationDegrees, slopeSide);
            }

            NormalizeNodes(nodes);

            var members = memberRefs
                .Select(m => new TrussMember(m.Kind, nodes[m.Start], nodes[m.End]))
                .Where(m => m.Length > NodeToleranceMm)
                .ToList();

            double boundsWidth;
            double boundsHeight;
            Bounds(nodes, out boundsWidth, out boundsHeight);
            return new TrussGeometry(members, boundsWidth, boundsHeight, nodes.ToList());
        }

        private static List<MemberRef> BuildMembers(
            NodeSet nodes,
            TrussChordForm form,
            TrussWebKind web,
            double span,
            double height,
            int panels,
            double step,
            TriangularPitchKind triangularPitch,
            SlopeSide monoHighSide,
            double pitchDegrees,
            double sidePostHeightMm)
        {
            ChordLayout layout;
            if (form == TrussChordForm.Parallel)
            {
                layout = BuildParallelLayout(nodes, span, height, panels, step);
            }
            else if (form == TrussChordForm.Triangular && triangularPitch == TriangularPitchKind.Mono)
            {
                layout = BuildTriangularMonoLayout(nodes, span, panels, step, monoHighSide, pitchDegrees);
            }
            else if (form == TrussChordForm.Triangular)
            {
                layout = BuildTriangularGableLayout(nodes, span, panels, step, pitchDegrees);
            }
            else if (form == TrussChordForm.Trapezoidal)
            {
                layout = BuildTrapezoidalLayout(nodes, span, panels, step, pitchDegrees, sidePostHeightMm);
            }
            else
            {
                layout = BuildParallelLayout(nodes, span, height, panels, step);
            }

            var members = new List<MemberRef>();
            members.AddRange(layout.ChordMembers);
            members.AddRange(BuildWeb(layout.Bottom, layout.Top, panels, web, nodes, layout.ForcedVerticalStations));

            if (web.IncludesVerticals() && layout.RidgeNode.HasValue)
            {
                var ridge = layout.RidgeNode.Value;
                var bottom = layout.Bottom;
                var bNearRidge = bottom.OrderBy(b => Math.Abs(nodes[b].X - nodes[ridge].X)).First();
                if (!IsDegenerate(nodes, bNearRidge, ridge) &&
                    !members.Any(m => m.Kind == TrussMemberKind.Vertical &&
                                      ((m.Start == bNearRidge && m.End == ridge) ||
                                       (m.Start == ridge && m.End == bNearRidge))))
                {
                    members.Add(new MemberRef(TrussMemberKind.Vertical, bNearRidge, ridge));
                }
            }

            return members;
        }

        private static ChordLayout BuildParallelLayout(
            NodeSet nodes, double span, double height, int panels, double step)
        {
            var bottom = new int[panels + 1];
            var top = new int[panels + 1];
            for (var i = 0; i <= panels; i++)
            {
                var x = i == panels ? span : i * step;
                bottom[i] = nodes.AddOrGet(x, 0);
                top[i] = nodes.AddOrGet(x, height);
            }

            var chords = new List<MemberRef>();
            for (var i = 0; i < panels; i++)
            {
                chords.Add(new MemberRef(TrussMemberKind.BottomChord, bottom[i], bottom[i + 1]));
                chords.Add(new MemberRef(TrussMemberKind.TopChord, top[i], top[i + 1]));
            }

            return new ChordLayout(bottom, top, chords);
        }

        private static ChordLayout BuildTriangularGableLayout(
            NodeSet nodes, double span, int panels, double step, double pitchDegrees)
        {
            var midX = span / 2.0;
            var ridgeY = midX * Math.Tan(DegToRad(pitchDegrees));

            var bottom = new int[panels + 1];
            var top = new int[panels + 1];
            for (var i = 0; i <= panels; i++)
            {
                var x = i == panels ? span : i * step;
                bottom[i] = nodes.AddOrGet(x, 0);
                top[i] = nodes.AddOrGet(x, TriangularGableTopY(x, midX, span, ridgeY));
            }

            top[0] = bottom[0];
            top[panels] = bottom[panels];

            var ridge = nodes.AddOrGet(midX, ridgeY);

            var chords = new List<MemberRef>();
            for (var i = 0; i < panels; i++)
                chords.Add(new MemberRef(TrussMemberKind.BottomChord, bottom[i], bottom[i + 1]));

            var topLine = top
                .Append(ridge)
                .Distinct()
                .Select(id => (id, x: nodes[id].X))
                .OrderBy(t => t.x)
                .Select(t => t.id)
                .ToList();

            for (var i = 0; i < topLine.Count - 1; i++)
                chords.Add(new MemberRef(TrussMemberKind.TopChord, topLine[i], topLine[i + 1]));

            for (var i = 0; i <= panels; i++)
            {
                if (Math.Abs(nodes[top[i]].X - midX) <= NodeToleranceMm)
                    top[i] = ridge;
            }

            return new ChordLayout(bottom, top, chords, ridge);
        }

        private static double TriangularGableTopY(double x, double midX, double span, double ridgeY)
        {
            if (x <= midX)
                return ridgeY * (x / Math.Max(midX, 1e-9));
            return ridgeY * ((span - x) / Math.Max(midX, 1e-9));
        }

        private static ChordLayout BuildTriangularMonoLayout(
            NodeSet nodes, double span, int panels, double step, SlopeSide highSide, double pitchDegrees)
        {
            var rise = span * Math.Tan(DegToRad(pitchDegrees));

            var bottom = new int[panels + 1];
            var top = new int[panels + 1];
            for (var i = 0; i <= panels; i++)
            {
                var x = i == panels ? span : i * step;
                bottom[i] = nodes.AddOrGet(x, 0);
                top[i] = nodes.AddOrGet(x, TriangularMonoTopY(x, span, rise, highSide));
            }

            if (highSide == SlopeSide.Right)
                top[0] = bottom[0];
            else
                top[panels] = bottom[panels];

            var chords = new List<MemberRef>();
            for (var i = 0; i < panels; i++)
            {
                chords.Add(new MemberRef(TrussMemberKind.BottomChord, bottom[i], bottom[i + 1]));
                if (top[i] != top[i + 1] && !IsDegenerate(nodes, top[i], top[i + 1]))
                    chords.Add(new MemberRef(TrussMemberKind.TopChord, top[i], top[i + 1]));
            }

            int[] forced;
            if (highSide == SlopeSide.Right)
                forced = new int[] { panels };
            else
                forced = new int[] { 0 };

            return new ChordLayout(bottom, top, chords, forcedVerticalStations: forced);
        }

        private static double TriangularMonoTopY(double x, double span, double rise, SlopeSide highSide)
        {
            if (highSide == SlopeSide.Left)
                return rise * ((span - x) / Math.Max(span, 1e-9));
            return rise * (x / Math.Max(span, 1e-9));
        }

        private static ChordLayout BuildTrapezoidalLayout(
            NodeSet nodes, double span, int panels, double step, double pitchDegrees, double sidePostHeightMm)
        {
            var midX = span / 2.0;
            var ridgeRise = midX * Math.Tan(DegToRad(pitchDegrees));
            var ridgeY = sidePostHeightMm + ridgeRise;

            var bottom = new int[panels + 1];
            var top = new int[panels + 1];
            for (var i = 0; i <= panels; i++)
            {
                var x = i == panels ? span : i * step;
                bottom[i] = nodes.AddOrGet(x, 0);
                top[i] = nodes.AddOrGet(x, TrapezoidalTopY(x, midX, span, sidePostHeightMm, ridgeRise));
            }

            top[0] = nodes.AddOrGet(0, sidePostHeightMm);
            top[panels] = nodes.AddOrGet(span, sidePostHeightMm);

            var ridge = nodes.AddOrGet(midX, ridgeY);

            var chords = new List<MemberRef>();
            for (var i = 0; i < panels; i++)
                chords.Add(new MemberRef(TrussMemberKind.BottomChord, bottom[i], bottom[i + 1]));

            var topLine = top
                .Append(ridge)
                .Distinct()
                .Select(id => (id, x: nodes[id].X))
                .OrderBy(t => t.x)
                .Select(t => t.id)
                .ToList();

            for (var i = 0; i < topLine.Count - 1; i++)
            {
                if (!IsDegenerate(nodes, topLine[i], topLine[i + 1]))
                    chords.Add(new MemberRef(TrussMemberKind.TopChord, topLine[i], topLine[i + 1]));
            }

            for (var i = 0; i <= panels; i++)
            {
                if (Math.Abs(nodes[top[i]].X - midX) <= NodeToleranceMm)
                    top[i] = ridge;
            }

            return new ChordLayout(
                bottom, top, chords, ridge,
                forcedVerticalStations: new int[] { 0, panels });
        }

        private static double TrapezoidalTopY(
            double x, double midX, double span, double sidePostHeightMm, double ridgeRise)
        {
            if (x <= midX)
                return sidePostHeightMm + ridgeRise * (x / Math.Max(midX, 1e-9));
            return sidePostHeightMm + ridgeRise * ((span - x) / Math.Max(midX, 1e-9));
        }

        private static List<MemberRef> BuildWeb(
            int[] bottom,
            int[] top,
            int panels,
            TrussWebKind web,
            NodeSet nodes,
            IReadOnlyList<int> forcedVerticalStations)
        {
            var members = new List<MemberRef>();
            var verticalStations = new HashSet<int>(forcedVerticalStations);

            if (web.IncludesVerticals())
            {
                for (var i = 1; i < panels; i++)
                    verticalStations.Add(i);
            }

            foreach (var i in verticalStations.OrderBy(x => x))
            {
                if (i < 0 || i > panels) continue;
                if (IsDegenerate(nodes, bottom[i], top[i])) continue;
                members.Add(new MemberRef(TrussMemberKind.Vertical, bottom[i], top[i]));
            }

            if (web.IncludesVerticals())
            {
                var mid = panels / 2;
                for (var i = 0; i < mid; i++)
                {
                    if (IsDegenerate(nodes, top[i], bottom[i + 1]))
                        continue;
                    members.Add(new MemberRef(TrussMemberKind.Diagonal, top[i], bottom[i + 1]));
                }

                for (var i = mid; i < panels; i++)
                {
                    if (IsDegenerate(nodes, bottom[i], top[i + 1]))
                        continue;
                    members.Add(new MemberRef(TrussMemberKind.Diagonal, bottom[i], top[i + 1]));
                }
            }
            else
            {
                for (var i = 0; i < panels; i++)
                {
                    if (i % 2 == 0)
                    {
                        if (IsDegenerate(nodes, bottom[i], top[i + 1]))
                            continue;
                        members.Add(new MemberRef(TrussMemberKind.Diagonal, bottom[i], top[i + 1]));
                    }
                    else
                    {
                        if (IsDegenerate(nodes, top[i], bottom[i + 1]))
                            continue;
                        members.Add(new MemberRef(TrussMemberKind.Diagonal, top[i], bottom[i + 1]));
                    }
                }
            }

            return members;
        }

        private static bool IsDegenerate(NodeSet nodes, int a, int b)
        {
            if (a == b) return true;
            return Math.Abs(nodes[a].X - nodes[b].X) <= NodeToleranceMm &&
                   Math.Abs(nodes[a].Y - nodes[b].Y) <= NodeToleranceMm;
        }

        private static double DegToRad(double degrees)
        {
            return degrees * Math.PI / 180.0;
        }

        private static List<MemberRef> TrimChordsToWebNodes(List<MemberRef> members, NodeSet nodes)
        {
            var webNodes = new HashSet<int>();
            foreach (var m in members)
            {
                if (m.Kind == TrussMemberKind.Vertical || m.Kind == TrussMemberKind.Diagonal)
                {
                    webNodes.Add(m.Start);
                    webNodes.Add(m.End);
                }
            }

            if (webNodes.Count == 0)
                return members;

            var result = members
                .Where(m => m.Kind != TrussMemberKind.BottomChord && m.Kind != TrussMemberKind.TopChord)
                .ToList();

            RebuildChord(TrussMemberKind.BottomChord, members, webNodes, nodes, result);
            RebuildChord(TrussMemberKind.TopChord, members, webNodes, nodes, result);
            return result;
        }

        private static void RebuildChord(
            TrussMemberKind kind,
            List<MemberRef> members,
            HashSet<int> webNodes,
            NodeSet nodes,
            List<MemberRef> result)
        {
            var chordNodeIds = members
                .Where(m => m.Kind == kind)
                .SelectMany(m => new int[] { m.Start, m.End })
                .Distinct()
                .Where(id => webNodes.Contains(id))
                .OrderBy(id => nodes[id].X)
                .ThenBy(id => nodes[id].Y)
                .ToList();

            if (chordNodeIds.Count < 2)
                return;

            for (var i = 0; i < chordNodeIds.Count - 1; i++)
            {
                var a = chordNodeIds[i];
                var b = chordNodeIds[i + 1];
                if (a == b)
                    continue;

                if (Math.Abs(nodes[a].X - nodes[b].X) <= NodeToleranceMm &&
                    Math.Abs(nodes[a].Y - nodes[b].Y) <= NodeToleranceMm)
                    continue;

                result.Add(new MemberRef(kind, a, b));
            }
        }

        private static List<MemberRef> CompactToUsedNodes(
            List<MemberRef> members,
            NodeSet source,
            out NodeSet compacted)
        {
            var used = new HashSet<int>();
            foreach (var m in members)
            {
                used.Add(m.Start);
                used.Add(m.End);
            }

            compacted = new NodeSet(NodeToleranceMm);
            var map = new Dictionary<int, int>();
            foreach (var id in used.OrderBy(i => i))
            {
                var p = source[id];
                map[id] = compacted.AddOrGet(p.X, p.Y);
            }

            var remapped = members
                .Select(m => new MemberRef(m.Kind, map[m.Start], map[m.End]))
                .ToList();

            return remapped;
        }

        private static void ApplyInclination(NodeSet nodes, double span, double degrees, SlopeSide side)
        {
            var rad = degrees * Math.PI / 180.0;
            var theta = side == SlopeSide.Left ? rad : -rad;
            var cos = Math.Cos(theta);
            var sin = Math.Sin(theta);

            for (var i = 0; i < nodes.Count; i++)
            {
                var p = nodes[i];
                Point mapped;
                if (side == SlopeSide.Left)
                {
                    mapped = new Point(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);
                }
                else
                {
                    var dx = p.X - span;
                    mapped = new Point(dx * cos - p.Y * sin + span, dx * sin + p.Y * cos);
                }

                nodes.Set(i, RoundMm(mapped.X), RoundMm(mapped.Y));
            }
        }

        private static void NormalizeNodes(NodeSet nodes)
        {
            if (nodes.Count == 0) return;
            var minX = nodes.Min(p => p.X);
            var minY = nodes.Min(p => p.Y);
            for (var i = 0; i < nodes.Count; i++)
            {
                var p = nodes[i];
                nodes.Set(i, RoundMm(p.X - minX), RoundMm(p.Y - minY));
            }
        }

        private static void Bounds(NodeSet nodes, out double width, out double height)
        {
            if (nodes.Count == 0)
            {
                width = 0;
                height = 0;
                return;
            }

            width = nodes.Max(p => p.X) - nodes.Min(p => p.X);
            height = nodes.Max(p => p.Y) - nodes.Min(p => p.Y);
        }

        private static double RoundMm(double value)
        {
            return Math.Round(value, 3, MidpointRounding.AwayFromZero);
        }

        private class ChordLayout
        {
            public ChordLayout(
                int[] bottom,
                int[] top,
                List<MemberRef> chordMembers,
                int? ridgeNode = null,
                IReadOnlyList<int> forcedVerticalStations = null)
            {
                Bottom = bottom;
                Top = top;
                ChordMembers = chordMembers;
                RidgeNode = ridgeNode;
                ForcedVerticalStations = forcedVerticalStations ?? Array.Empty<int>();
            }

            public int[] Bottom { get; }
            public int[] Top { get; }
            public List<MemberRef> ChordMembers { get; }
            public int? RidgeNode { get; }
            public IReadOnlyList<int> ForcedVerticalStations { get; }
        }

        private readonly struct MemberRef
        {
            public MemberRef(TrussMemberKind kind, int start, int end)
            {
                Kind = kind;
                Start = start;
                End = end;
            }

            public TrussMemberKind Kind { get; }
            public int Start { get; }
            public int End { get; }
        }

        private class NodeSet
        {
            private readonly double _tol;
            private readonly List<Point> _points = new List<Point>();

            public NodeSet(double toleranceMm)
            {
                _tol = toleranceMm;
            }

            public int Count
            {
                get { return _points.Count; }
            }

            public Point this[int index]
            {
                get { return _points[index]; }
            }

            public double Min(Func<Point, double> s)
            {
                return _points.Min(s);
            }

            public double Max(Func<Point, double> s)
            {
                return _points.Max(s);
            }

            public List<Point> ToList()
            {
                return _points.ToList();
            }


            public int AddOrGet(double x, double y)
            {
                x = RoundMm(x);
                y = RoundMm(y);
                for (var i = 0; i < _points.Count; i++)
                {
                    if (Math.Abs(_points[i].X - x) <= _tol && Math.Abs(_points[i].Y - y) <= _tol)
                        return i;
                }

                _points.Add(new Point(x, y));
                return _points.Count - 1;
            }

            public void Set(int index, double x, double y)
            {
                _points[index] = new Point(x, y);
            }
        }
    }
}
