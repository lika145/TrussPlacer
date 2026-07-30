namespace TrussPlacer.Models
{
    public enum TrussWebKind
    {
        DiagonalsOnly = 0,
        DiagonalsAndVerticals = 1
    }

    public static class TrussWebKindExtensions
    {
        public static string ToDisplayName(this TrussWebKind kind)
        {
            switch (kind)
            {
                case TrussWebKind.DiagonalsOnly:
                    return "Раскосы";
                case TrussWebKind.DiagonalsAndVerticals:
                    return "Раскосы и стойки";
                default:
                    return kind.ToString();
            }
        }

        public static bool IncludesVerticals(this TrussWebKind kind)
        {
            return kind == TrussWebKind.DiagonalsAndVerticals;
        }
    }
}
