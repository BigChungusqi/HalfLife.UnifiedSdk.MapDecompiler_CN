using Avalonia.Data.Converters;
using HalfLife.UnifiedSdk.MapDecompiler.Jobs;
using System;
using System.Globalization;

namespace HalfLife.UnifiedSdk.MapDecompiler.GUI.Converters
{
    public sealed class JobStatusToStringConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is MapDecompilerJobStatus status)
            {
                return status switch
                {
                    MapDecompilerJobStatus.Waiting => "等待中",
                    MapDecompilerJobStatus.Converting => "转换中",
                    MapDecompilerJobStatus.Done => "已完成",
                    MapDecompilerJobStatus.Failed => "失败",
                    MapDecompilerJobStatus.Canceled => "已取消",
                    _ => status.ToString()
                };
            }

            return value;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
