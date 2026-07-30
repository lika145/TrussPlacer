using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace TrussPlacer.Converters
{
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = false;
            if (value is bool)
                flag = (bool)value;

            string invert = parameter as string;
            if (invert != null && invert.Equals("Invert", StringComparison.OrdinalIgnoreCase))
                flag = !flag;

            if (flag)
                return Visibility.Visible;

            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}
