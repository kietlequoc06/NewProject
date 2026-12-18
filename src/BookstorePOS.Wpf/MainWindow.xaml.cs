using System.Windows;
using System.Windows.Controls;
using BookstorePOS.Wpf.ViewModels;
using BookstorePOS.Wpf.Views;

namespace BookstorePOS.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;

        _viewModel.NewStaffFormCleared += OnNewStaffFormCleared;
        _viewModel.ReceiptRequested += OnReceiptRequested;
        Loaded += MainWindow_OnLoaded;
    }

    private async void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.InitializeAsync();
    }

    private void NewStaffPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox passwordBox)
        {
            _viewModel.NewPassword = passwordBox.Password;
        }
    }

    private void OnNewStaffFormCleared()
    {
        NewStaffPasswordBox.Clear();
    }

    private void OnReceiptRequested(string orderCode, string receiptText)
    {
        var receiptWindow = new ReceiptWindow(orderCode, receiptText)
        {
            Owner = this
        };
        receiptWindow.ShowDialog();
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.NewStaffFormCleared -= OnNewStaffFormCleared;
        _viewModel.ReceiptRequested -= OnReceiptRequested;
        Loaded -= MainWindow_OnLoaded;
        _ = _viewModel.ShutdownMonitorAsync();
        base.OnClosed(e);
    }
}
