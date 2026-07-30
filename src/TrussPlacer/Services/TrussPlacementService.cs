using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

using System;
using System.Collections.Generic;

using TrussPlacer.Models;
using Point = System.Windows.Point;

namespace TrussPlacer.Services
{
    public class TrussPlacementResult
    {
        public int CreatedCount { get; }
        public IReadOnlyList<string> Warnings { get; }

        public TrussPlacementResult(int createdCount, IReadOnlyList<string> warnings)
        {
            CreatedCount = createdCount;
            Warnings = warnings;
        }
    }

    public class FramePlacementOptions
    {
        public PlacementMode Mode { get; set; } = PlacementMode.TrussOnly;

        public double OrientationDegrees { get; set; }

        public double ColumnHeightMm { get; set; } = 6000;

        public double FrameStepMm { get; set; } = 6000;

        public int FrameCount { get; set; } = 1;

        public FamilySymbol ColumnSymbol { get; set; }

        public IReadOnlyDictionary<string, string> FamilyOverrides { get; set; }

        public IReadOnlyDictionary<string, FamilySymbol> FramingSymbolsById { get; set; }

        public IReadOnlyDictionary<string, FamilySymbol> ColumnSymbolsById { get; set; }
    }

    public class TrussPlacementService
    {
        private const double MmToFt = 1.0 / 304.8;
        private const double SnapFt = 1.0 / 304800.0;

        public TrussPlacementResult Place(
            Document doc,
            TrussGeometry geometry,
            Level level,
            XYZ origin,
            FramePlacementOptions options,
            FamilySymbol bottomSymbol,
            FamilySymbol topSymbol,
            FamilySymbol verticalSymbol,
            FamilySymbol diagonalSymbol)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (geometry == null) throw new ArgumentNullException(nameof(geometry));
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (options == null) throw new ArgumentNullException(nameof(options));

            var warnings = new List<string>();
            var created = 0;

            var yaw = options.OrientationDegrees * Math.PI / 180.0;
            var cos = Math.Cos(yaw);
            var sin = Math.Sin(yaw);
            var nCos = -sin;
            var nSin = cos;

            int frameCount;
            if (options.Mode == PlacementMode.TrussOnly)
            {
                frameCount = 1;
            }
            else if (options.Mode == PlacementMode.SingleFrame)
            {
                frameCount = 1;
            }
            else if (options.Mode == PlacementMode.FrameGrid)
            {
                frameCount = Math.Max(1, options.FrameCount);
            }
            else
            {
                frameCount = 1;
            }

            var includeColumns = options.Mode.IncludesColumns();
            var columnHeightFt = Math.Max(0, options.ColumnHeightMm) * MmToFt;
            var trussLiftFt = includeColumns ? columnHeightFt : 0;

            EnsureActive(bottomSymbol);
            EnsureActive(topSymbol);
            EnsureActive(verticalSymbol);
            EnsureActive(diagonalSymbol);
            if (includeColumns)
            {
                if (options.ColumnSymbol == null)
                    throw new InvalidOperationException("Не выбрано семейство колонн.");
                EnsureActive(options.ColumnSymbol);
            }

            using (var tx = new Transaction(doc, "TrussPlacer: place structure"))
            {
                tx.Start();

                for (var frameIndex = 0; frameIndex < frameCount; frameIndex++)
                {
                    var offsetMm = frameIndex * Math.Max(0, options.FrameStepMm);
                    var offsetFt = offsetMm * MmToFt;
                    var frameOrigin = new XYZ(
                        origin.X + nCos * offsetFt,
                        origin.Y + nSin * offsetFt,
                        origin.Z);

                    var pointCache = new Dictionary<(long, long, long), XYZ>();

                    if (includeColumns)
                    {
                        created += PlaceColumns(
                            doc,
                            level,
                            frameOrigin,
                            geometry,
                            cos,
                            sin,
                            columnHeightFt,
                            options.ColumnSymbol,
                            frameIndex,
                            options,
                            pointCache,
                            warnings);
                    }

                    for (var mi = 0; mi < geometry.Members.Count; mi++)
                    {
                        TrussMember member = geometry.Members[mi];
                        var elementId = "f" + frameIndex + "-m" + mi;
                        FamilySymbol symbol = ResolveMemberSymbol(
                            elementId,
                            member.Kind,
                            bottomSymbol,
                            topSymbol,
                            verticalSymbol,
                            diagonalSymbol,
                            options);

                        var p0 = SnapPoint(member.Start, level.Elevation + trussLiftFt, frameOrigin, cos, sin, pointCache);
                        var p1 = SnapPoint(member.End, level.Elevation + trussLiftFt, frameOrigin, cos, sin, pointCache);

                        if (p0.DistanceTo(p1) < 1e-8)
                        {
                            warnings.Add("Пропущен элемент нулевой длины.");
                            continue;
                        }

                        var line = Line.CreateBound(p0, p1);
                        var instance = doc.Create.NewFamilyInstance(
                            line,
                            symbol,
                            level,
                            StructuralType.Beam);

                        if (instance == null)
                        {
                            warnings.Add("Не удалось создать элемент (" + member.Kind + ").");
                            continue;
                        }

                        StructuralFramingUtils.DisallowJoinAtEnd(instance, 0);
                        StructuralFramingUtils.DisallowJoinAtEnd(instance, 1);

                        var loc = instance.Location as LocationCurve;
                        if (loc != null)
                        {
                            loc.Curve = line;
                        }

                        created++;
                    }
                }

                tx.Commit();
            }

            return new TrussPlacementResult(created, warnings);
        }

        private static int PlaceColumns(
            Document doc,
            Level level,
            XYZ frameOrigin,
            TrussGeometry geometry,
            double cosYaw,
            double sinYaw,
            double columnHeightFt,
            FamilySymbol defaultColumnSymbol,
            int frameIndex,
            FramePlacementOptions options,
            Dictionary<(long, long, long), XYZ> pointCache,
            List<string> warnings)
        {
            if (columnHeightFt < 1e-6)
            {
                warnings.Add("Высота колонн слишком мала — колонны не созданы.");
                return 0;
            }

            var supports = geometry.GetSupportPoints();
            if (supports.Count < 2)
            {
                warnings.Add("Не удалось определить опоры фермы для колонн.");
                return 0;
            }

            var created = 0;
            for (var ci = 0; ci < supports.Count; ci++)
            {
                var support = supports[ci];
                var elementId = "f" + frameIndex + "-c" + ci;
                var columnSymbol = ResolveColumnSymbol(elementId, defaultColumnSymbol, options);

                var basePt = GetOrAddSnapped(
                    pointCache,
                    ToRevit(frameOrigin, new Point(support.X, 0), level.Elevation, cosYaw, sinYaw));
                var topLocal = new Point(support.X, support.Y);
                var topPt = GetOrAddSnapped(
                    pointCache,
                    ToRevit(frameOrigin, topLocal, level.Elevation + columnHeightFt, cosYaw, sinYaw));

                topPt = GetOrAddSnapped(pointCache, new XYZ(basePt.X, basePt.Y, topPt.Z));

                if (basePt.DistanceTo(topPt) < 1e-8)
                {
                    warnings.Add("Колонна нулевой высоты пропущена.");
                    continue;
                }

                var line = Line.CreateBound(basePt, topPt);
                FamilyInstance column = null;
                try
                {
                    column = doc.Create.NewFamilyInstance(
                        line,
                        columnSymbol,
                        level,
                        StructuralType.Column);
                }
                catch
                {
                    column = doc.Create.NewFamilyInstance(
                        basePt,
                        columnSymbol,
                        level,
                        StructuralType.Column);
                    TrySetColumnHeight(column, basePt.DistanceTo(topPt));
                }

                if (column == null)
                {
                    warnings.Add("Не удалось создать колонну.");
                    continue;
                }

                created++;
            }

            return created;
        }

        private static FamilySymbol ResolveMemberSymbol(
            string elementId,
            TrussMemberKind kind,
            FamilySymbol bottom,
            FamilySymbol top,
            FamilySymbol vertical,
            FamilySymbol diagonal,
            FramePlacementOptions options)
        {
            FamilySymbol fallback;
            if (kind == TrussMemberKind.BottomChord)
            {
                fallback = bottom;
            }
            else if (kind == TrussMemberKind.TopChord)
            {
                fallback = top;
            }
            else if (kind == TrussMemberKind.Vertical)
            {
                fallback = vertical;
            }
            else if (kind == TrussMemberKind.Diagonal)
            {
                fallback = diagonal;
            }
            else
            {
                fallback = bottom;
            }

            if (options.FamilyOverrides != null &&
                options.FamilyOverrides.TryGetValue(elementId, out var id) &&
                !string.IsNullOrWhiteSpace(id) &&
                options.FramingSymbolsById != null &&
                options.FramingSymbolsById.TryGetValue(id, out var symbol))
            {
                EnsureActive(symbol);
                return symbol;
            }

            return fallback;
        }

        private static FamilySymbol ResolveColumnSymbol(
            string elementId,
            FamilySymbol fallback,
            FramePlacementOptions options)
        {
            if (options.FamilyOverrides != null &&
                options.FamilyOverrides.TryGetValue(elementId, out var id) &&
                !string.IsNullOrWhiteSpace(id) &&
                options.ColumnSymbolsById != null &&
                options.ColumnSymbolsById.TryGetValue(id, out var symbol))
            {
                EnsureActive(symbol);
                return symbol;
            }

            return fallback;
        }

        private static XYZ SnapPoint(
            Point mm,
            double baseZ,
            XYZ frameOrigin,
            double cos,
            double sin,
            Dictionary<(long, long, long), XYZ> pointCache)
        {
            var raw = ToRevit(frameOrigin, mm, baseZ, cos, sin);
            return GetOrAddSnapped(pointCache, raw);
        }

        private static XYZ GetOrAddSnapped(Dictionary<(long, long, long), XYZ> cache, XYZ p)
        {
            var key = (
                (long)Math.Round(p.X / SnapFt),
                (long)Math.Round(p.Y / SnapFt),
                (long)Math.Round(p.Z / SnapFt));

            if (cache.TryGetValue(key, out var existing))
                return existing;

            var snapped = new XYZ(key.Item1 * SnapFt, key.Item2 * SnapFt, key.Item3 * SnapFt);
            cache[key] = snapped;
            return snapped;
        }

        private static void TrySetColumnHeight(FamilyInstance column, double heightFt)
        {
            var p = column.get_Parameter(BuiltInParameter.INSTANCE_LENGTH_PARAM)
                    ?? column.LookupParameter("Length")
                    ?? column.LookupParameter("Высота")
                    ?? column.LookupParameter("Unconnected Height");
            if (p != null && !p.IsReadOnly)
                p.Set(heightFt);
        }

        private static void EnsureActive(FamilySymbol symbol)
        {
            if (symbol == null) throw new ArgumentNullException(nameof(symbol));
            if (!symbol.IsActive)
                symbol.Activate();
        }

        private static XYZ ToRevit(XYZ origin, Point mm, double baseElevationFt, double cosYaw, double sinYaw)
        {
            var localX = mm.X * MmToFt;
            var localZ = mm.Y * MmToFt;
            var dx = localX * cosYaw;
            var dy = localX * sinYaw;
            return new XYZ(origin.X + dx, origin.Y + dy, baseElevationFt + localZ);
        }
    }
}
