using System.Windows;
using System.Windows.Controls;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Wpf.ViewModels;

namespace BookstorePOS.Wpf.Views;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;

    public LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;

        _viewModel.LoginSucceeded += OnLoginSucceeded;
        Loaded += (_, _) => UsernameTextBox.Focus();
    }

    public AuthSession? AuthenticatedSession { get; private set; }

    private void PasswordInputBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox passwordBox)
        {
            _viewModel.Password = passwordBox.Password;
        }
    }

    private void OnLoginSucceeded(AuthSession session)
    {
        AuthenticatedSession = session;
        DialogResult = true;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.LoginSucceeded -= OnLoginSucceeded;
        base.OnClosed(e);
    }
}
