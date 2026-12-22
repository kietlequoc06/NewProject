using System.Collections.ObjectModel;
using System.Windows.Threading;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Customers;
using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Wpf.Commands;

namespace BookstorePOS.Wpf.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private const int InventoryTabIndex = 4;
    private static readonly TimeSpan BackgroundMonitorInterval = TimeSpan.FromSeconds(30);

    private readonly IAuthService _authService;
    private readonly IStaffService _staffService;
    private readonly ILowStockMonitor _lowStockMonitor;
    private readonly Dispatcher _uiDispatcher;

    private StaffDto? _selectedStaff;
    private string _newUsername = string.Empty;
    private string _newPassword = string.Empty;
    private string _newFullName = string.Empty;
    private UserRole _newRole = UserRole.Cashier;
    private int _selectedTabIndex;
    private int _lowStockAlertCount;
    private string _lowStockBadgeText = "Sắp hết hàng (0)";
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;
    private bool _monitorSubscribed;

    public MainViewModel(
        AuthSession currentSession,
        IAuthService authService,
        IStaffService staffService,
        ICategoryService categoryService,
        IBookService bookService,
        IPosOrderService posOrderService,
        IInventoryService inventoryService,
        ILowStockMonitor lowStockMonitor,
        IAiAssistantService aiAssistantService,
        ICustomerService customerService,
        Dispatcher? uiDispatcher = null)
    {
        CurrentSession = currentSession ?? throw new ArgumentNullException(nameof(currentSession));
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _staffService = staffService ?? throw new ArgumentNullException(nameof(staffService));
        ArgumentNullException.ThrowIfNull(categoryService);
        ArgumentNullException.ThrowIfNull(bookService);
        ArgumentNullException.ThrowIfNull(posOrderService);
        ArgumentNullException.ThrowIfNull(inventoryService);
        _lowStockMonitor = lowStockMonitor ?? throw new ArgumentNullException(nameof(lowStockMonitor));
        ArgumentNullException.ThrowIfNull(aiAssistantService);
        ArgumentNullException.ThrowIfNull(customerService);
        _uiDispatcher = uiDispatcher ?? System.Windows.Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        IsAdmin = _authService.HasPermission(currentSession, UserRole.Admin);
        Catalog = new CatalogViewModel(currentSession, authService, categoryService, bookService);
        Pos = new PosViewModel(currentSession, bookService, posOrderService, aiAssistantService, customerService);
        OrderHistory = new OrderHistoryViewModel(currentSession, authService, posOrderService);
        Customers = new CustomerViewModel(currentSession, authService, customerService);
        Inventory = new InventoryViewModel(currentSession, authService, bookService, inventoryService, lowStockMonitor);
        AiInsights = new AiInsightsViewModel(currentSession, authService, aiAssistantService);

        Pos.OrderCompletedAsync += OnPosOrderCompletedAsync;
        OrderHistory.ReceiptReady += (orderCode, receiptText) => ReceiptRequested?.Invoke(orderCode, receiptText);
        Catalog.CatalogChangedAsync += OnCatalogChangedAsync;
        Inventory.StockReceiptCompletedAsync += OnStockReceiptCompletedAsync;

        AvailableRoles = [UserRole.Cashier, UserRole.Admin];
        StaffList = new ObservableCollection<StaffDto>();

        LoadStaffCommand = new AsyncRelayCommand(
            _ => LoadStaffAsync(),
            _ => IsAdmin && !IsBusy,
            ex => ErrorMessage = $"Lỗi khi tải danh sách nhân viên: {ex.Message}");

        CreateStaffCommand = new AsyncRelayCommand(
            _ => CreateStaffAsync(),
            _ => IsAdmin && !IsBusy,
            ex => ErrorMessage = $"Lỗi khi tạo tài khoản nhân viên: {ex.Message}");

        ToggleStaffActiveCommand = new AsyncRelayCommand(
            param => ToggleStaffActiveAsync(param as StaffDto ?? SelectedStaff),
            param => IsAdmin && !IsBusy && (param is StaffDto || SelectedStaff is not null),
            ex => ErrorMessage = $"Lỗi khi cập nhật trạng thái nhân viên: {ex.Message}");

        OpenInventoryAlertsCommand = new RelayCommand(_ => SelectedTabIndex = InventoryTabIndex);
        LogoutCommand = new RelayCommand(_ => LogoutRequested?.Invoke());
    }

    public event Action? LogoutRequested;
    public event Action? NewStaffFormCleared;
    public event Action<string, string>? ReceiptRequested;

    public AuthSession CurrentSession { get; }
    public string CurrentFullName => CurrentSession.FullName;
    public string CurrentUsername => CurrentSession.Username;
    public UserRole CurrentRole => CurrentSession.Role;
    public bool IsAdmin { get; }
    public CatalogViewModel Catalog { get; }
    public PosViewModel Pos { get; }
    public OrderHistoryViewModel OrderHistory { get; }
    public CustomerViewModel Customers { get; }
    public InventoryViewModel Inventory { get; }
    public AiInsightsViewModel AiInsights { get; }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, value);
    }

    public int LowStockAlertCount
    {
        get => _lowStockAlertCount;
        private set
        {
            if (SetProperty(ref _lowStockAlertCount, value))
            {
                OnPropertyChanged(nameof(HasLowStockAlerts));
                LowStockBadgeText = $"Sắp hết hàng ({value})";
            }
        }
    }

    public bool HasLowStockAlerts => LowStockAlertCount > 0;

    public string LowStockBadgeText
    {
        get => _lowStockBadgeText;
        private set => SetProperty(ref _lowStockBadgeText, value);
    }

    public string CurrentRoleDisplay => CurrentSession.Role switch
    {
        UserRole.Admin => "Quản trị viên (Admin)",
        UserRole.Cashier => "Thu ngân (Cashier)",
        _ => CurrentSession.Role.ToString()
    };

    public string RoleSummaryText => IsAdmin
        ? "Bạn đang đăng nhập với quyền Quản trị viên (Admin): toàn quyền quản lý Sách & Thể loại, Khách hàng thành viên, Nhập kho, Phân tích AI & Xu hướng, quản lý Nhân viên và vận hành quầy POS."
        : "Bạn đang đăng nhập với quyền Thu ngân (Cashier): tra cứu Sách, đăng ký & tích/đổi điểm Khách hàng thành viên, theo dõi cảnh báo sắp hết hàng và vận hành quầy POS kèm Trợ lý AI gợi ý sách; các khu vực quản trị bị ẩn.";

    public IReadOnlyList<UserRole> AvailableRoles { get; }
    public ObservableCollection<StaffDto> StaffList { get; }

    public StaffDto? SelectedStaff
    {
        get => _selectedStaff;
        set
        {
            if (SetProperty(ref _selectedStaff, value))
            {
                ToggleStaffActiveCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string NewUsername
    {
        get => _newUsername;
        set => SetProperty(ref _newUsername, value);
    }

    public string NewPassword
    {
        get => _newPassword;
        set => SetProperty(ref _newPassword, value);
    }

    public string NewFullName
    {
        get => _newFullName;
        set => SetProperty(ref _newFullName, value);
    }

    public UserRole NewRole
    {
        get => _newRole;
        set => SetProperty(ref _newRole, value);
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                LoadStaffCommand.RaiseCanExecuteChanged();
                CreateStaffCommand.RaiseCanExecuteChanged();
                ToggleStaffActiveCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand LoadStaffCommand { get; }
    public AsyncRelayCommand CreateStaffCommand { get; }
    public AsyncRelayCommand ToggleStaffActiveCommand { get; }
    public RelayCommand OpenInventoryAlertsCommand { get; }
    public RelayCommand LogoutCommand { get; }

    public async Task InitializeAsync()
    {
        if (!_monitorSubscribed)
        {
            _lowStockMonitor.AlertsUpdated += OnLowStockAlertsUpdated;
            _monitorSubscribed = true;
        }

        await Catalog.InitializeAsync();
        await Pos.InitializeAsync();
        await OrderHistory.InitializeAsync();
        await Customers.InitializeAsync();
        await Inventory.InitializeAsync();

        if (IsAdmin)
        {
            await LoadStaffAsync();
            await AiInsights.InitializeAsync();
        }

        _lowStockMonitor.Start(BackgroundMonitorInterval);
    }

    public async Task ShutdownMonitorAsync()
    {
        if (_monitorSubscribed)
        {
            _lowStockMonitor.AlertsUpdated -= OnLowStockAlertsUpdated;
            _monitorSubscribed = false;
        }

        await _lowStockMonitor.StopAsync();
    }

    private void OnLowStockAlertsUpdated(object? sender, IReadOnlyList<LowStockAlertDto> alerts)
    {
        var lastCheckedAtUtc = _lowStockMonitor.LastCheckedAtUtc;

        if (_uiDispatcher.HasShutdownStarted || _uiDispatcher.HasShutdownFinished)
        {
            return;
        }

        _ = _uiDispatcher.InvokeAsync(() =>
        {
            LowStockAlertCount = alerts.Count;
            Inventory.ApplyMonitorSnapshot(alerts, lastCheckedAtUtc);
        });
    }

    private async Task OnPosOrderCompletedAsync(SaleOrderDto order, string receiptText)
    {
        await Catalog.RefreshBooksAfterSaleAsync();
        await OrderHistory.LoadOrdersAsync();
        await Customers.RefreshAsync();
        if (IsAdmin)
        {
            await Inventory.RefreshBooksAsync();
        }

        await _lowStockMonitor.RefreshNowAsync();
        ReceiptRequested?.Invoke(order.OrderCode, receiptText);
    }

    private async Task OnCatalogChangedAsync()
    {
        await Pos.RefreshBooksAsync();
        if (IsAdmin)
        {
            await Inventory.RefreshBooksAsync();
        }

        await _lowStockMonitor.RefreshNowAsync();
    }

    private async Task OnStockReceiptCompletedAsync()
    {
        await Catalog.RefreshBooksAfterSaleAsync();
        await Pos.RefreshBooksAsync();
    }

    private async Task LoadStaffAsync()
    {
        if (!IsAdmin)
        {
            return;
        }

        ErrorMessage = null;
        IsBusy = true;

        try
        {
            var result = await _staffService.GetAllStaffAsync(CurrentSession);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể tải danh sách nhân viên.";
                return;
            }

            StaffList.Clear();
            foreach (var staff in result.Data)
            {
                StaffList.Add(staff);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CreateStaffAsync()
    {
        if (!IsAdmin)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;

        try
        {
            var request = new CreateStaffRequest(NewUsername, NewPassword, NewFullName, NewRole);
            var result = await _staffService.CreateStaffAsync(CurrentSession, request);

            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể tạo tài khoản nhân viên.";
                return;
            }

            NewUsername = string.Empty;
            NewPassword = string.Empty;
            NewFullName = string.Empty;
            NewRole = UserRole.Cashier;
            NewStaffFormCleared?.Invoke();

            StatusMessage = $"Đã tạo tài khoản '{result.Data.Username}' ({result.Data.FullName}) thành công.";
        }
        finally
        {
            IsBusy = false;
        }

        await LoadStaffAsync();
    }

    private async Task ToggleStaffActiveAsync(StaffDto? staff)
    {
        if (!IsAdmin || staff is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;

        try
        {
            var nextActiveState = !staff.IsActive;
            var result = await _staffService.SetStaffActiveAsync(CurrentSession, staff.Id, nextActiveState);

            if (!result.Succeeded)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể cập nhật trạng thái nhân viên.";
                return;
            }

            StatusMessage = nextActiveState
                ? $"Đã mở khóa tài khoản '{staff.Username}'."
                : $"Đã khóa tài khoản '{staff.Username}'.";
        }
        finally
        {
            IsBusy = false;
        }

        await LoadStaffAsync();
    }
}
