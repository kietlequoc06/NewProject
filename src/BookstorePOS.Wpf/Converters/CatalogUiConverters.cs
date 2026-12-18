using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace BookstorePOS.Wpf.Converters;

public sealed class LowStockToTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool isLowStock
            ? (isLowStock ? "Sắp hết" : "Đủ hàng")
            : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class LowStockToBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush LowStockBrush = CreateFrozenBrush(0xFD, 0xEC, 0xEA);
    private static readonly SolidColorBrush NormalStockBrush = CreateFrozenBrush(0xE8, 0xF5, 0xE9);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? LowStockBrush : NormalStockBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class LowStockToForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush LowStockBrush = CreateFrozenBrush(0xB7, 0x1C, 0x1C);
    private static readonly SolidColorBrush NormalStockBrush = CreateFrozenBrush(0x1B, 0x5E, 0x20);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? LowStockBrush : NormalStockBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class BookActiveStatusToTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool isActive
            ? (isActive ? "Đang bán" : "Ngừng KD")
            : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BookActiveStatusToActionTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool isActive
            ? (isActive ? "Ngừng KD" : "Mở bán")
            : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class CurrencyVndConverter : IValueConverter
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is decimal amount
            ? $"{amount.ToString("#,##0", ViCulture)} ₫"
            : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
