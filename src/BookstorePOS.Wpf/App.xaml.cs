using System.IO;
using System.Windows;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Infrastructure;
using BookstorePOS.Wpf.ViewModels;
using BookstorePOS.Wpf.Views;

namespace BookstorePOS.Wpf;

public partial class App : System.Windows.Application
{
    private IBookstoreAuthEnvironment? _authEnvironment;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var dbDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BookstorePOS");
            var dbPath = Path.Combine(dbDirectory, "bookstore_pos.db");

            _authEnvironment = AuthModuleFactory.CreateForSqlite($"Data Source={dbPath}");
            await _authEnvironment.InitializeAsync();

            ShowLoginFlow();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Không thể khởi tạo hệ thống cơ sở dữ liệu BookstorePOS:\n{ex.Message}",
                "Lỗi khởi động",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private void ShowLoginFlow()
    {
        if (_authEnvironment is null)
        {
            Shutdown(-1);
            return;
        }

        var loginViewModel = new LoginViewModel(_authEnvironment.AuthService);
        var loginWindow = new LoginWindow(loginViewModel);
        MainWindow = loginWindow;

        var dialogResult = loginWindow.ShowDialog();
        if (dialogResult == true && loginWindow.AuthenticatedSession is not null)
        {
            ShowMainWindow(loginWindow.AuthenticatedSession);
        }
        else
        {
            Shutdown();
        }
    }

    private void ShowMainWindow(AuthSession session)
    {
        if (_authEnvironment is null)
        {
            Shutdown(-1);
            return;
        }

        var mainViewModel = new MainViewModel(
            session,
            _authEnvironment.AuthService,
            _authEnvironment.StaffService);

        var mainWindow = new MainWindow(mainViewModel);
        var logoutRequested = false;

        mainViewModel.LogoutRequested += () =>
        {
            logoutRequested = true;
            mainWindow.Close();
        };

        mainWindow.Closed += (_, _) =>
        {
            if (logoutRequested)
            {
                ShowLoginFlow();
            }
            else
            {
                Shutdown();
            }
        };

        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_authEnvironment is not null)
        {
            _authEnvironment.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _authEnvironment = null;
        }

        base.OnExit(e);
    }
}
