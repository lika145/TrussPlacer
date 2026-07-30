namespace TrussPlacer.Models
{
    public enum TriangularPitchKind
    {
        Gable = 0,
        Mono = 1
    }

    public static class TriangularPitchKindExtensions
    {
        public static string ToDisplayName(this TriangularPitchKind kind)
        {
            switch (kind)
            {
                case TriangularPitchKind.Gable:
                    return "Двускатная";
                case TriangularPitchKind.Mono:
                    return "Односкатная";
                default:
                    return kind.ToString();
            }
        }
    }
}
