namespace TrussPlacer.Models
{
    public enum PlacementMode
    {
        TrussOnly = 0,
        SingleFrame = 1,
        FrameGrid = 2
    }

    public static class PlacementModeExtensions
    {
        public static string ToDisplayName(this PlacementMode mode)
        {
            switch (mode)
            {
                case PlacementMode.TrussOnly:
                    return "Только ферма";
                case PlacementMode.SingleFrame:
                    return "Одна рама";
                case PlacementMode.FrameGrid:
                    return "Каркас рам";
                default:
                    return mode.ToString();
            }
        }

        public static bool IncludesColumns(this PlacementMode mode)
        {
            return mode == PlacementMode.SingleFrame || mode == PlacementMode.FrameGrid;
        }
    }
}
