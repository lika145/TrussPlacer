using Autodesk.Revit.DB;

using System.Collections.Generic;
using System.Linq;

using TrussPlacer.Models;

namespace TrussPlacer.Services
{
    public class FamilyCatalogService
    {
        public IReadOnlyList<FamilySymbolItem> GetStructuralFramingSymbols(Document doc)
        {
            return GetSymbols(doc, BuiltInCategory.OST_StructuralFraming);
        }

        public IReadOnlyList<FamilySymbolItem> GetStructuralColumnSymbols(Document doc)
        {
            return GetSymbols(doc, BuiltInCategory.OST_StructuralColumns);
        }

        private static IReadOnlyList<FamilySymbolItem> GetSymbols(Document doc, BuiltInCategory category)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(FamilySymbol))
                .Cast<FamilySymbol>()
                .Where(s => s.Category != null &&
                            s.Category.Id.IntegerValue == (int)category)
                .OrderBy(s => s.FamilyName)
                .ThenBy(s => s.Name)
                .Select(s => new FamilySymbolItem(
                    s.Id.IntegerValue.ToString(),
                    s.FamilyName + " : " + s.Name,
                    s))
                .ToList();
        }

        public IReadOnlyList<Level> GetLevels(Document doc)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .OrderBy(l => l.Elevation)
                .ToList();
        }
    }
}
