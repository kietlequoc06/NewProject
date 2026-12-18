using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Wpf.Converters;

public sealed class RecommendationSourceToTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is RecommendationSource source
            ? source switch
            {
                RecommendationSource.GeminiAi => "Gemini AI",
                RecommendationSource.LocalFallback => "Fallback nội bộ",
                _ => source.ToString()
            }
            : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class RecommendationSourceToBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush GeminiBrush = CreateFrozenBrush("#E3F2FD");
    private static readonly SolidColorBrush FallbackBrush = CreateFrozenBrush("#FFF8E1");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is RecommendationSource.GeminiAi ? GeminiBrush : FallbackBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static SolidColorBrush CreateFrozenBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

public sealed class RecommendationSourceToForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush GeminiBrush = CreateFrozenBrush("#0D47A1");
    private static readonly SolidColorBrush FallbackBrush = CreateFrozenBrush("#E65100");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is RecommendationSource.GeminiAi ? GeminiBrush : FallbackBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static SolidColorBrush CreateFrozenBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
