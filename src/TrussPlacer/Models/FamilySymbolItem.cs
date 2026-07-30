namespace TrussPlacer.Models
{
    public class FamilySymbolItem
    {
        public string Id { get; }

        public string DisplayName { get; }

        public object Tag { get; }

        public FamilySymbolItem(string id, string displayName, object tag = null)
        {
            Id = id;
            DisplayName = displayName;
            Tag = tag;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }
}
