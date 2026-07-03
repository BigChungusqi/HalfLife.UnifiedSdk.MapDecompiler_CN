using Avalonia.Data;
using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace HalfLife.UnifiedSdk.MapDecompiler.GUI.Converters
{
    public sealed class JobTextConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return value?.Equals(string.Empty) == false ? value : "等待任务开始";
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return BindingNotification.UnsetValue;
        }
    }
}
