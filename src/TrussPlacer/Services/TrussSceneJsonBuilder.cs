using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Newtonsoft.Json;

using TrussPlacer.Models;
using TrussPlacer.Models.DTO;

namespace TrussPlacer.Services
{
    public static class TrussSceneJsonBuilder
    {
        public static string Build(
            TrussGeometry geometry,
            PlacementMode mode,
            double columnHeightMm,
            int frameCount,
            double frameStepMm,
            string title,
            IDictionary<string, string> meta,
            string defaultBottomId,
            string defaultTopId,
            string defaultVerticalId,
            string defaultDiagonalId,
            string defaultColumnId,
            IEnumerable<FamilySymbolItem> framingFamilies,
            IEnumerable<FamilySymbolItem> columnFamilies,
            IReadOnlyDictionary<string, string> overrides)
        {
            if (geometry == null)
                throw new ArgumentNullException(nameof(geometry));

            if (overrides == null)
                overrides = new Dictionary<string, string>();

            if (meta == null)
                meta = new Dictionary<string, string>();

            int frames = 1;
            if (mode == PlacementMode.FrameGrid)
                frames = Math.Max(1, frameCount);

            bool includeColumns = mode.IncludesColumns();
            double lift = 0;
            if (includeColumns)
                lift = Math.Max(0, columnHeightMm);

            double step = Math.Max(0, frameStepMm);
            var supports = geometry.GetSupportPoints();

            var scene = new TrussSceneDTO();
            scene.Title = title != null ? title : "Truss";
            scene.GeneratedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            scene.PlacementMode = mode.ToString();
            scene.SpanMm = geometry.SpanMm;
            scene.HeightMm = geometry.HeightMm;
            scene.ColumnHeightMm = columnHeightMm;
            scene.FrameCount = frames;
            scene.FrameStepMm = step;
            scene.Meta = new Dictionary<string, string>(meta);
            scene.Defaults = new SceneDefaultsDTO
            {
                BottomChord = defaultBottomId != null ? defaultBottomId : string.Empty,
                TopChord = defaultTopId != null ? defaultTopId : string.Empty,
                Vertical = defaultVerticalId != null ? defaultVerticalId : string.Empty,
                Diagonal = defaultDiagonalId != null ? defaultDiagonalId : string.Empty,
                Column = defaultColumnId != null ? defaultColumnId : string.Empty
            };
            scene.Families = new SceneFamiliesDTO
            {
                Framing = ToFamilyItems(framingFamilies),
                Columns = ToFamilyItems(columnFamilies)
            };
            scene.Overrides = overrides
                .OrderBy(k => k.Key, StringComparer.Ordinal)
                .ToDictionary(k => k.Key, k => k.Value != null ? k.Value : string.Empty);

            for (int f = 0; f < frames; f++)
            {
                double z = f * step;

                if (includeColumns)
                {
                    for (int ci = 0; ci < supports.Count; ci++)
                    {
                        var s = supports[ci];
                        string id = "f" + f + "-c" + ci;
                        string familyId = ResolveFamily(id, defaultColumnId, overrides);

                        scene.Elements.Add(CreateElement(
                            id,
                            f,
                            "Column",
                            "column",
                            familyId,
                            s.X, 0, z,
                            s.X, lift + s.Y, z));
                    }
                }

                for (int mi = 0; mi < geometry.Members.Count; mi++)
                {
                    var m = geometry.Members[mi];
                    string id = "f" + f + "-m" + mi;
                    string kind = m.Kind.ToString();

                    string defaultId = defaultBottomId;
                    if (kind == nameof(TrussMemberKind.TopChord))
                        defaultId = defaultTopId;
                    else if (kind == nameof(TrussMemberKind.Vertical))
                        defaultId = defaultVerticalId;
                    else if (kind == nameof(TrussMemberKind.Diagonal))
                        defaultId = defaultDiagonalId;

                    string familyId = ResolveFamily(id, defaultId, overrides);

                    scene.Elements.Add(CreateElement(
                        id,
                        f,
                        kind,
                        "truss",
                        familyId,
                        m.Start.X, lift + m.Start.Y, z,
                        m.End.X, lift + m.End.Y, z));
                }
            }

            return JsonConvert.SerializeObject(scene);
        }

        private static List<FamilyItemDTO> ToFamilyItems(IEnumerable<FamilySymbolItem> items)
        {
            var result = new List<FamilyItemDTO>();
            if (items == null)
                return result;

            foreach (var item in items)
            {
                result.Add(new FamilyItemDTO(
                    item.Id,
                    item.DisplayName != null ? item.DisplayName : string.Empty));
            }

            return result;
        }

        private static string ResolveFamily(
            string id,
            string defaultId,
            IReadOnlyDictionary<string, string> overrides)
        {
            string o;
            if (overrides.TryGetValue(id, out o) && !string.IsNullOrWhiteSpace(o))
                return o;

            if (defaultId != null)
                return defaultId;

            return string.Empty;
        }

        private static SceneElementDTO CreateElement(
            string id,
            int frameIndex,
            string kind,
            string role,
            string familyId,
            double x0, double y0, double z0,
            double x1, double y1, double z1)
        {
            double len = Math.Sqrt(
                (x1 - x0) * (x1 - x0) +
                (y1 - y0) * (y1 - y0) +
                (z1 - z0) * (z1 - z0));

            return new SceneElementDTO
            {
                Id = id,
                FrameIndex = frameIndex,
                Kind = kind,
                Role = role,
                FamilyId = familyId != null ? familyId : string.Empty,
                LengthMm = len,
                Start = new XYZDTO(x0, y0, z0),
                End = new XYZDTO(x1, y1, z1)
            };
        }
    }
}
