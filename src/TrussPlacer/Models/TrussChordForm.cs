namespace TrussPlacer.Models
{
    public enum TrussChordForm
    {
        Parallel = 0,
        Triangular = 1,
        Trapezoidal = 2
    }

    public static class TrussChordFormExtensions
    {
        public static string ToDisplayName(this TrussChordForm form)
        {
            switch (form)
            {
                case TrussChordForm.Parallel:
                    return "Параллельная";
                case TrussChordForm.Triangular:
                    return "Треугольная";
                case TrussChordForm.Trapezoidal:
                    return "Трапецевидная";
                default:
                    return form.ToString();
            }
        }
    }
}
