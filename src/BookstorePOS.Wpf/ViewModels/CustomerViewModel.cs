using System.Collections.ObjectModel;
using System.Globalization;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Customers;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Wpf.Commands;

namespace BookstorePOS.Wpf.ViewModels;

public sealed class CustomerViewModel : ViewModelBase
{
    private readonly AuthSession _currentSession;
    private readonly ICustomerService _customerService;

    private string _searchKeyword = string.Empty;
    private bool _includeInactive;
    private CustomerDto? _selectedCustomer;
    private SaleOrderDto? _selectedHistoryOrder;

    private string _newFullName = string.Empty;
    private string _newPhoneNumber = string.Empty;
    private string _newEmail = string.Empty;

    private string _editFullName = string.Empty;
    private string _editPhoneNumber = string.Empty;
    private string _editEmail = string.Empty;
    private bool _editIsActive = true;

    private string _customerSummaryText = "Chưa có khách hàng thành viên nào.";
    private string _purchaseHistorySummaryText = "Chọn một khách hàng để xem lịch sử mua hàng.";
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;
    private int _historyLoadVersion;

    public CustomerViewModel(
        AuthSession currentSession,
        IAuthService authService,
        ICustomerService customerService)
    {
        _currentSession = currentSession ?? throw new ArgumentNullException(nameof(currentSession));
        ArgumentNullException.ThrowIfNull(authService);
        _customerService = customerService ?? throw new ArgumentNullException(nameof(customerService));

        IsAdmin = authService.HasPermission(currentSession, UserRole.Admin);

        Customers = new ObservableCollection<CustomerDto>();
        PurchaseHistory = new ObservableCollection<SaleOrderDto>();
        SelectedHistoryOrderItems = new ObservableCollection<SaleOrderItemDto>();

        SearchCustomersCommand = new AsyncRelayCommand(
            _ => LoadCustomersAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi tìm kiếm khách hàng: {ex.Message}");

        CreateCustomerCommand = new AsyncRelayCommand(
            _ => CreateCustomerAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi đăng ký khách hàng mới: {ex.Message}");

        UpdateCustomerCommand = new AsyncRelayCommand(
            _ => UpdateCustomerAsync(),
            _ => IsAdmin && !IsBusy && SelectedCustomer is not null,
            ex => ErrorMessage = $"Lỗi khi cập nhật thông tin khách hàng: {ex.Message}");

        ToggleCustomerActiveCommand = new AsyncRelayCommand(
            param => ToggleCustomerActiveAsync(param as CustomerDto ?? SelectedCustomer),
            param => IsAdmin && !IsBusy && (param is CustomerDto || SelectedCustomer is not null),
            ex => ErrorMessage = $"Lỗi khi cập nhật trạng thái khách hàng: {ex.Message}");
    }

    public bool IsAdmin { get; }

    public string ScopeHintText => IsAdmin
        ? "Quyền Admin: đăng ký mới, tìm kiếm, chỉnh sửa hồ sơ, khóa/mở khóa thành viên và xem toàn bộ lịch sử mua hàng."
        : "Quyền Thu ngân: tra cứu thành viên, đăng ký thành viên mới tại quầy và xem lịch sử mua hàng để tư vấn.";

    public ObservableCollection<CustomerDto> Customers { get; }
    public ObservableCollection<SaleOrderDto> PurchaseHistory { get; }
    public ObservableCollection<SaleOrderItemDto> SelectedHistoryOrderItems { get; }

    public string SearchKeyword
    {
        get => _searchKeyword;
        set => SetProperty(ref _searchKeyword, value);
    }

    public bool IncludeInactive
    {
        get => _includeInactive;
        set
        {
            if (SetProperty(ref _includeInactive, value))
            {
                _ = LoadCustomersAsync();
            }
        }
    }

    public CustomerDto? SelectedCustomer
    {
        get => _selectedCustomer;
        set
        {
            if (SetProperty(ref _selectedCustomer, value))
            {
                OnPropertyChanged(nameof(HasSelectedCustomer));
                PopulateEditForm(value);
                RaiseAllCommandStates();
                _ = LoadPurchaseHistoryForSelectedAsync(value);
            }
        }
    }

    public bool HasSelectedCustomer => SelectedCustomer is not null;

    public SaleOrderDto? SelectedHistoryOrder
    {
        get => _selectedHistoryOrder;
        set
        {
            if (SetProperty(ref _selectedHistoryOrder, value))
            {
                SelectedHistoryOrderItems.Clear();
                if (value is not null)
                {
                    foreach (var item in value.Items)
                    {
                        SelectedHistoryOrderItems.Add(item);
                    }
                }
            }
        }
    }

    public string NewFullName
    {
        get => _newFullName;
        set => SetProperty(ref _newFullName, value);
    }

    public string NewPhoneNumber
    {
        get => _newPhoneNumber;
        set => SetProperty(ref _newPhoneNumber, value);
    }

    public string NewEmail
    {
        get => _newEmail;
        set => SetProperty(ref _newEmail, value);
    }

    public string EditFullName
    {
        get => _editFullName;
        set => SetProperty(ref _editFullName, value);
    }

    public string EditPhoneNumber
    {
        get => _editPhoneNumber;
        set => SetProperty(ref _editPhoneNumber, value);
    }

    public string EditEmail
    {
        get => _editEmail;
        set => SetProperty(ref _editEmail, value);
    }

    public bool EditIsActive
    {
        get => _editIsActive;
        set => SetProperty(ref _editIsActive, value);
    }

    public string CustomerSummaryText
    {
        get => _customerSummaryText;
        private set => SetProperty(ref _customerSummaryText, value);
    }

    public string PurchaseHistorySummaryText
    {
        get => _purchaseHistorySummaryText;
        private set => SetProperty(ref _purchaseHistorySummaryText, value);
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
                RaiseAllCommandStates();
            }
        }
    }

    public AsyncRelayCommand SearchCustomersCommand { get; }
    public AsyncRelayCommand CreateCustomerCommand { get; }
    public AsyncRelayCommand UpdateCustomerCommand { get; }
    public AsyncRelayCommand ToggleCustomerActiveCommand { get; }

    public async Task InitializeAsync()
    {
        await LoadCustomersAsync();
    }

    public async Task RefreshAsync()
    {
        await LoadCustomersAsync();
    }

    public async Task LoadCustomersAsync()
    {
        ErrorMessage = null;
        IsBusy = true;

        try
        {
            var filter = new CustomerSearchFilter(
                Keyword: SearchKeyword,
                IncludeInactive: IncludeInactive);

            var result = await _customerService.SearchCustomersAsync(_currentSession, filter);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể tải danh sách khách hàng thành viên.";
                return;
            }

            var previousSelectedId = SelectedCustomer?.Id;
            Customers.Clear();
            long totalPoints = 0;
            decimal totalSpent = 0m;

            foreach (var customer in result.Data)
            {
                Customers.Add(customer);
                totalPoints += customer.LoyaltyPoints;
                totalSpent += customer.TotalSpent;
            }

            var viCulture = CultureInfo.GetCultureInfo("vi-VN");
            CustomerSummaryText = Customers.Count == 0
                ? "Không có khách hàng thành viên nào phù hợp."
                : $"Hiển thị {Customers.Count} thành viên • Tổng điểm: {totalPoints.ToString("#,##0", viCulture)} • Tổng chi tiêu: {totalSpent.ToString("#,##0", viCulture)} ₫.";

            var nextSelected = Customers.FirstOrDefault(c => c.Id == previousSelectedId)
                ?? Customers.FirstOrDefault();

            if (ReferenceEquals(nextSelected, SelectedCustomer))
            {
                await LoadPurchaseHistoryForSelectedAsync(nextSelected);
            }
            else
            {
                SelectedCustomer = nextSelected;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CreateCustomerAsync()
    {
        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;

        int? createdId = null;

        try
        {
            var request = new CreateCustomerRequest(
                FullName: NewFullName,
                PhoneNumber: NewPhoneNumber,
                Email: NewEmail);

            var result = await _customerService.CreateCustomerAsync(_currentSession, request);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể đăng ký khách hàng thành viên.";
                return;
            }

            createdId = result.Data.Id;
            NewFullName = string.Empty;
            NewPhoneNumber = string.Empty;
            NewEmail = string.Empty;
            StatusMessage = $"Đã đăng ký thành viên '{result.Data.FullName}' ({result.Data.PhoneNumber}) thành công.";
        }
        finally
        {
            IsBusy = false;
        }

        await LoadCustomersAsync();
        if (createdId.HasValue)
        {
            SelectedCustomer = Customers.FirstOrDefault(c => c.Id == createdId.Value) ?? SelectedCustomer;
        }
    }

    private async Task UpdateCustomerAsync()
    {
        if (!IsAdmin || SelectedCustomer is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;

        var targetId = SelectedCustomer.Id;

        try
        {
            var request = new UpdateCustomerRequest(
                Id: targetId,
                FullName: EditFullName,
                PhoneNumber: EditPhoneNumber,
                Email: EditEmail,
                IsActive: EditIsActive);

            var result = await _customerService.UpdateCustomerAsync(_currentSession, request);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể cập nhật thông tin khách hàng.";
                return;
            }

            StatusMessage = $"Đã cập nhật hồ sơ thành viên '{result.Data.FullName}' (bảo toàn {result.Data.LoyaltyPoints:N0} điểm).";
        }
        finally
        {
            IsBusy = false;
        }

        await LoadCustomersAsync();
        SelectedCustomer = Customers.FirstOrDefault(c => c.Id == targetId) ?? SelectedCustomer;
    }

    private async Task ToggleCustomerActiveAsync(CustomerDto? customer)
    {
        if (!IsAdmin || customer is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;

        try
        {
            var nextActive = !customer.IsActive;
            var result = await _customerService.SetCustomerActiveAsync(_currentSession, customer.Id, nextActive);
            if (!result.Succeeded)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể cập nhật trạng thái khách hàng.";
                return;
            }

            StatusMessage = nextActive
                ? $"Đã mở khóa tài khoản thành viên '{customer.FullName}'."
                : $"Đã khóa tài khoản thành viên '{customer.FullName}'.";
        }
        finally
        {
            IsBusy = false;
        }

        await LoadCustomersAsync();
    }

    private async Task LoadPurchaseHistoryForSelectedAsync(CustomerDto? customer)
    {
        var version = Interlocked.Increment(ref _historyLoadVersion);

        PurchaseHistory.Clear();
        SelectedHistoryOrder = null;
        SelectedHistoryOrderItems.Clear();

        if (customer is null)
        {
            PurchaseHistorySummaryText = "Chọn một khách hàng để xem lịch sử mua hàng.";
            return;
        }

        var result = await _customerService.GetCustomerPurchaseHistoryAsync(_currentSession, customer.Id);
        if (version != Volatile.Read(ref _historyLoadVersion))
        {
            return;
        }

        if (!result.Succeeded || result.Data is null)
        {
            PurchaseHistorySummaryText = result.ErrorMessage ?? "Không thể tải lịch sử mua hàng.";
            return;
        }

        decimal totalValue = 0m;
        foreach (var order in result.Data)
        {
            PurchaseHistory.Add(order);
            totalValue += order.TotalAmount;
        }

        SelectedHistoryOrder = PurchaseHistory.FirstOrDefault();

        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        PurchaseHistorySummaryText = PurchaseHistory.Count == 0
            ? $"Khách hàng '{customer.FullName}' chưa có đơn hàng nào."
            : $"{customer.FullName}: {PurchaseHistory.Count} đơn hàng • Tổng giá trị: {totalValue.ToString("#,##0", viCulture)} ₫ • Điểm hiện có: {customer.LoyaltyPoints.ToString("#,##0", viCulture)}.";
    }

    private void PopulateEditForm(CustomerDto? customer)
    {
        if (customer is null)
        {
            EditFullName = string.Empty;
            EditPhoneNumber = string.Empty;
            EditEmail = string.Empty;
            EditIsActive = true;
            return;
        }

        EditFullName = customer.FullName;
        EditPhoneNumber = customer.PhoneNumber;
        EditEmail = customer.Email ?? string.Empty;
        EditIsActive = customer.IsActive;
    }

    private void RaiseAllCommandStates()
    {
        SearchCustomersCommand.RaiseCanExecuteChanged();
        CreateCustomerCommand.RaiseCanExecuteChanged();
        UpdateCustomerCommand.RaiseCanExecuteChanged();
        ToggleCustomerActiveCommand.RaiseCanExecuteChanged();
    }
}
