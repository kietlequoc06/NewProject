using System.IO;
using System.Windows;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Infrastructure;
using BookstorePOS.Wpf.ViewModels;
using BookstorePOS.Wpf.Views;

namespace BookstorePOS.Wpf;

public partial class App : System.Windows.Application
{
    private IBookstoreAiEnvironment? _aiEnvironment;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var dbDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BookstorePOS");
            var dbPath = Path.Combine(dbDirectory, "bookstore_pos.db");

            _aiEnvironment = AiModuleFactory.CreateForSqliteFromEnvironment($"Data Source={dbPath}");
            await _aiEnvironment.InitializeAsync();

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
        if (_aiEnvironment is null)
        {
            Shutdown(-1);
            return;
        }

        var loginViewModel = new LoginViewModel(_aiEnvironment.AuthService);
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
        if (_aiEnvironment is null)
        {
            Shutdown(-1);
            return;
        }

        var mainViewModel = new MainViewModel(
            session,
            _aiEnvironment.AuthService,
            _aiEnvironment.StaffService,
            _aiEnvironment.CategoryService,
            _aiEnvironment.BookService,
            _aiEnvironment.PosOrderService,
            _aiEnvironment.InventoryService,
            _aiEnvironment.LowStockMonitor,
            _aiEnvironment.AiAssistantService,
            Dispatcher);

        var mainWindow = new MainWindow(mainViewModel);
        var logoutRequested = false;

        mainViewModel.LogoutRequested += async () =>
        {
            logoutRequested = true;
            await mainViewModel.ShutdownMonitorAsync();
            mainWindow.Close();
        };

        mainWindow.Closed += async (_, _) =>
        {
            await mainViewModel.ShutdownMonitorAsync();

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
        if (_aiEnvironment is not null)
        {
            _aiEnvironment.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _aiEnvironment = null;
        }

        base.OnExit(e);
    }
}
