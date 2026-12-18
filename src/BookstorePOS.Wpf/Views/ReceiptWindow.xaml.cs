using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace BookstorePOS.Wpf.Views;

public partial class ReceiptWindow : Window
{
    private readonly string _orderCode;
    private readonly string _receiptText;

    public ReceiptWindow(string orderCode, string receiptText)
    {
        InitializeComponent();

        _orderCode = string.IsNullOrWhiteSpace(orderCode) ? "HOA-DON" : orderCode.Trim();
        _receiptText = receiptText ?? string.Empty;

        Title = $"Biên lai Hóa đơn {_orderCode} — BookstorePOS";
        HeaderTitleTextBlock.Text = $"Biên lai Hóa đơn: {_orderCode}";
        ReceiptTextBox.Text = _receiptText;
    }

    private void SaveButton_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Lưu biên lai hóa đơn",
            Filter = "Tệp văn bản (*.txt)|*.txt|Tất cả tệp (*.*)|*.*",
            DefaultExt = ".txt",
            FileName = $"Receipt_{_orderCode}.txt"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, _receiptText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            StatusTextBlock.Text = $"Đã lưu biên lai tại: {dialog.FileName}";
            StatusTextBlock.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Không thể lưu tệp biên lai:\n{ex.Message}",
                "Lỗi lưu biên lai",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void CopyButton_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_receiptText);
            StatusTextBlock.Text = "Đã sao chép nội dung biên lai vào bộ nhớ tạm (Clipboard).";
            StatusTextBlock.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Không thể sao chép nội dung biên lai:\n{ex.Message}",
                "Lỗi sao chép",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
