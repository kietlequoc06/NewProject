using System.Collections.ObjectModel;
using System.Globalization;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Wpf.Commands;

namespace BookstorePOS.Wpf.ViewModels;

public sealed class OrderHistoryViewModel : ViewModelBase
{
    private readonly AuthSession _currentSession;
    private readonly IPosOrderService _posOrderService;

    private string _orderCodeKeyword = string.Empty;
    private DateTime? _fromDate;
    private DateTime? _toDate;
    private SaleOrderDto? _selectedOrder;
    private string _historySummaryText = "Chưa có hóa đơn nào.";
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public OrderHistoryViewModel(
        AuthSession currentSession,
        IAuthService authService,
        IPosOrderService posOrderService)
    {
        _currentSession = currentSession ?? throw new ArgumentNullException(nameof(currentSession));
        ArgumentNullException.ThrowIfNull(authService);
        _posOrderService = posOrderService ?? throw new ArgumentNullException(nameof(posOrderService));

        IsAdmin = authService.HasPermission(currentSession, UserRole.Admin);

        Orders = new ObservableCollection<SaleOrderDto>();
        SelectedOrderItems = new ObservableCollection<SaleOrderItemDto>();

        SearchOrdersCommand = new AsyncRelayCommand(
            _ => LoadOrdersAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi tải lịch sử hóa đơn: {ex.Message}");

        ResetFilterCommand = new AsyncRelayCommand(
            _ => ResetFiltersAndLoadAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi đặt lại bộ lọc hóa đơn: {ex.Message}");

        ViewReceiptCommand = new AsyncRelayCommand(
            param => ViewReceiptAsync(param as SaleOrderDto ?? SelectedOrder),
            param => !IsBusy && (param is SaleOrderDto || SelectedOrder is not null),
            ex => ErrorMessage = $"Lỗi khi xuất biên lai hóa đơn: {ex.Message}");
    }

    public event Action<string, string>? ReceiptReady;

    public bool IsAdmin { get; }
    public string ScopeHintText => IsAdmin
        ? "Quyền Admin: hiển thị toàn bộ hóa đơn của tất cả nhân viên."
        : $"Quyền Thu ngân: chỉ hiển thị các hóa đơn do {_currentSession.FullName} lập.";

    public ObservableCollection<SaleOrderDto> Orders { get; }
    public ObservableCollection<SaleOrderItemDto> SelectedOrderItems { get; }

    public string OrderCodeKeyword
    {
        get => _orderCodeKeyword;
        set => SetProperty(ref _orderCodeKeyword, value);
    }

    public DateTime? FromDate
    {
        get => _fromDate;
        set => SetProperty(ref _fromDate, value);
    }

    public DateTime? ToDate
    {
        get => _toDate;
        set => SetProperty(ref _toDate, value);
    }

    public SaleOrderDto? SelectedOrder
    {
        get => _selectedOrder;
        set
        {
            if (SetProperty(ref _selectedOrder, value))
            {
                SelectedOrderItems.Clear();
                if (value is not null)
                {
                    foreach (var item in value.Items)
                    {
                        SelectedOrderItems.Add(item);
                    }
                }

                ViewReceiptCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string HistorySummaryText
    {
        get => _historySummaryText;
        private set => SetProperty(ref _historySummaryText, value);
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
                SearchOrdersCommand.RaiseCanExecuteChanged();
                ResetFilterCommand.RaiseCanExecuteChanged();
                ViewReceiptCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand SearchOrdersCommand { get; }
    public AsyncRelayCommand ResetFilterCommand { get; }
    public AsyncRelayCommand ViewReceiptCommand { get; }

    public async Task InitializeAsync()
    {
        await LoadOrdersAsync();
    }

    public async Task LoadOrdersAsync()
    {
        ErrorMessage = null;
        IsBusy = true;

        try
        {
            DateTime? fromUtc = FromDate.HasValue
                ? DateTime.SpecifyKind(FromDate.Value.Date, DateTimeKind.Local).ToUniversalTime()
                : null;

            DateTime? toUtc = ToDate.HasValue
                ? DateTime.SpecifyKind(ToDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Local).ToUniversalTime()
                : null;

            var filter = new OrderQueryFilter(
                FromUtc: fromUtc,
                ToUtc: toUtc,
                StaffId: null,
                OrderCodeKeyword: OrderCodeKeyword);

            var result = await _posOrderService.GetOrdersAsync(_currentSession, filter);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể tải lịch sử hóa đơn.";
                return;
            }

            var previousSelectedId = SelectedOrder?.Id;
            Orders.Clear();
            decimal totalRevenue = 0m;
            foreach (var order in result.Data)
            {
                Orders.Add(order);
                totalRevenue += order.TotalAmount;
            }

            SelectedOrder = Orders.FirstOrDefault(o => o.Id == previousSelectedId) ?? Orders.FirstOrDefault();

            var viCulture = CultureInfo.GetCultureInfo("vi-VN");
            HistorySummaryText = Orders.Count == 0
                ? "Không có hóa đơn nào phù hợp với bộ lọc hiện tại."
                : $"Hiển thị {Orders.Count} hóa đơn • Tổng doanh thu: {totalRevenue.ToString("#,##0", viCulture)} ₫.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ResetFiltersAndLoadAsync()
    {
        OrderCodeKeyword = string.Empty;
        FromDate = null;
        ToDate = null;
        StatusMessage = null;
        await LoadOrdersAsync();
    }

    private async Task ViewReceiptAsync(SaleOrderDto? order)
    {
        if (order is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;

        try
        {
            var result = await _posOrderService.FormatReceiptTextAsync(_currentSession, order.Id);
            if (!result.Succeeded || string.IsNullOrWhiteSpace(result.Data))
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể xuất biên lai hóa đơn.";
                return;
            }

            ReceiptReady?.Invoke(order.OrderCode, result.Data);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
