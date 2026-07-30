using Autodesk.Revit.DB;

namespace TrussPlacer.Models
{
    public class LevelItem
    {
        public Level Level { get; }

        public string Name { get; }

        public LevelItem(Level level)
        {
            Level = level;
            Name = level.Name;
        }

        public override string ToString()
        {
            return Name;
        }
    }
}
