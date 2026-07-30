namespace TrussPlacer.Models
{
    public enum SlopeSide
    {
        Left = 0,
        Right = 1
    }

    public static class SlopeSideExtensions
    {
        public static string ToDisplayName(this SlopeSide side)
        {
            switch (side)
            {
                case SlopeSide.Left:
                    return "Наклон: ниже слева";
                case SlopeSide.Right:
                    return "Наклон: ниже справа";
                default:
                    return side.ToString();
            }
        }

        public static string ToHighSideDisplayName(this SlopeSide side)
        {
            switch (side)
            {
                case SlopeSide.Left:
                    return "Выше слева";
                case SlopeSide.Right:
                    return "Выше справа";
                default:
                    return side.ToString();
            }
        }
    }
}
