using System.Collections.ObjectModel;
using System.Globalization;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Wpf.Commands;

namespace BookstorePOS.Wpf.ViewModels;

public sealed record ImportBookOption(
    int Id,
    string Isbn,
    string Title,
    int StockQuantity,
    decimal UnitPrice)
{
    public string DisplayLabel => $"[{Isbn}] {Title} (Tồn: {StockQuantity})";
}

public sealed record StockReceiptDraftItem(
    int BookId,
    string Isbn,
    string Title,
    int Quantity,
    decimal UnitCost)
{
    public decimal LineTotal => Quantity * UnitCost;
}

public sealed class InventoryViewModel : ViewModelBase
{
    private readonly AuthSession _currentSession;
    private readonly IBookService _bookService;
    private readonly IInventoryService _inventoryService;
    private readonly ILowStockMonitor _lowStockMonitor;

    private ImportBookOption? _selectedImportBook;
    private string _supplierName = string.Empty;
    private string _notes = string.Empty;
    private string _itemQuantityText = "10";
    private string _itemUnitCostText = string.Empty;
    private decimal _draftTotalCost;
    private int _draftTotalQuantity;

    private string _filterSupplierKeyword = string.Empty;
    private string _filterReceiptCodeKeyword = string.Empty;
    private DateTime? _filterFromDate;
    private DateTime? _filterToDate;
    private StockReceiptDto? _selectedReceipt;
    private string _receiptHistorySummaryText = "Chưa có phiếu nhập kho nào.";

    private string _lastCheckedDisplay = "Chưa quét cảnh báo nền.";
    private string _alertSummaryText = "Không có sách nào đang dưới ngưỡng cảnh báo.";
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public InventoryViewModel(
        AuthSession currentSession,
        IAuthService authService,
        IBookService bookService,
        IInventoryService inventoryService,
        ILowStockMonitor lowStockMonitor)
    {
        _currentSession = currentSession ?? throw new ArgumentNullException(nameof(currentSession));
        ArgumentNullException.ThrowIfNull(authService);
        _bookService = bookService ?? throw new ArgumentNullException(nameof(bookService));
        _inventoryService = inventoryService ?? throw new ArgumentNullException(nameof(inventoryService));
        _lowStockMonitor = lowStockMonitor ?? throw new ArgumentNullException(nameof(lowStockMonitor));

        IsAdmin = authService.HasPermission(currentSession, UserRole.Admin);

        LowStockAlerts = new ObservableCollection<LowStockAlertDto>();
        AvailableBooks = new ObservableCollection<ImportBookOption>();
        DraftItems = new ObservableCollection<StockReceiptDraftItem>();
        StockReceipts = new ObservableCollection<StockReceiptDto>();
        SelectedReceiptItems = new ObservableCollection<StockReceiptItemDto>();

        RefreshAlertsCommand = new AsyncRelayCommand(
            _ => RefreshAlertsNowAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi quét cảnh báo tồn kho: {ex.Message}");

        QuickSelectAlertBookCommand = new RelayCommand(
            param => QuickSelectAlertBook(param as LowStockAlertDto),
            param => IsAdmin && !IsBusy && param is LowStockAlertDto);

        AddDraftItemCommand = new RelayCommand(
            _ => AddDraftItem(),
            _ => IsAdmin && !IsBusy && SelectedImportBook is not null);

        RemoveDraftItemCommand = new RelayCommand(
            param => RemoveDraftItem(param as StockReceiptDraftItem),
            param => IsAdmin && !IsBusy && param is StockReceiptDraftItem);

        ClearDraftCommand = new RelayCommand(
            _ => ClearDraft(),
            _ => IsAdmin && !IsBusy && DraftItems.Count > 0);

        SubmitStockReceiptCommand = new AsyncRelayCommand(
            _ => SubmitStockReceiptAsync(),
            _ => IsAdmin && !IsBusy && DraftItems.Count > 0,
            ex => ErrorMessage = $"Lỗi khi lập phiếu nhập kho: {ex.Message}");

        SearchReceiptsCommand = new AsyncRelayCommand(
            _ => LoadStockReceiptsAsync(),
            _ => IsAdmin && !IsBusy,
            ex => ErrorMessage = $"Lỗi khi tra cứu lịch sử phiếu nhập: {ex.Message}");

        ResetReceiptFilterCommand = new AsyncRelayCommand(
            _ => ResetReceiptFiltersAndLoadAsync(),
            _ => IsAdmin && !IsBusy,
            ex => ErrorMessage = $"Lỗi khi đặt lại bộ lọc phiếu nhập: {ex.Message}");
    }

    public event Func<Task>? StockReceiptCompletedAsync;

    public bool IsAdmin { get; }

    public ObservableCollection<LowStockAlertDto> LowStockAlerts { get; }
    public ObservableCollection<ImportBookOption> AvailableBooks { get; }
    public ObservableCollection<StockReceiptDraftItem> DraftItems { get; }
    public ObservableCollection<StockReceiptDto> StockReceipts { get; }
    public ObservableCollection<StockReceiptItemDto> SelectedReceiptItems { get; }

    public int LowStockCount => LowStockAlerts.Count;
    public bool HasLowStockAlerts => LowStockAlerts.Count > 0;

    public string LastCheckedDisplay
    {
        get => _lastCheckedDisplay;
        private set => SetProperty(ref _lastCheckedDisplay, value);
    }

    public string AlertSummaryText
    {
        get => _alertSummaryText;
        private set => SetProperty(ref _alertSummaryText, value);
    }

    public ImportBookOption? SelectedImportBook
    {
        get => _selectedImportBook;
        set
        {
            if (SetProperty(ref _selectedImportBook, value))
            {
                AddDraftItemCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SupplierName
    {
        get => _supplierName;
        set => SetProperty(ref _supplierName, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }

    public string ItemQuantityText
    {
        get => _itemQuantityText;
        set => SetProperty(ref _itemQuantityText, value);
    }

    public string ItemUnitCostText
    {
        get => _itemUnitCostText;
        set => SetProperty(ref _itemUnitCostText, value);
    }

    public decimal DraftTotalCost
    {
        get => _draftTotalCost;
        private set => SetProperty(ref _draftTotalCost, value);
    }

    public int DraftTotalQuantity
    {
        get => _draftTotalQuantity;
        private set => SetProperty(ref _draftTotalQuantity, value);
    }

    public string FilterSupplierKeyword
    {
        get => _filterSupplierKeyword;
        set => SetProperty(ref _filterSupplierKeyword, value);
    }

    public string FilterReceiptCodeKeyword
    {
        get => _filterReceiptCodeKeyword;
        set => SetProperty(ref _filterReceiptCodeKeyword, value);
    }

    public DateTime? FilterFromDate
    {
        get => _filterFromDate;
        set => SetProperty(ref _filterFromDate, value);
    }

    public DateTime? FilterToDate
    {
        get => _filterToDate;
        set => SetProperty(ref _filterToDate, value);
    }

    public StockReceiptDto? SelectedReceipt
    {
        get => _selectedReceipt;
        set
        {
            if (SetProperty(ref _selectedReceipt, value))
            {
                SelectedReceiptItems.Clear();
                if (value is not null)
                {
                    foreach (var item in value.Items)
                    {
                        SelectedReceiptItems.Add(item);
                    }
                }
            }
        }
    }

    public string ReceiptHistorySummaryText
    {
        get => _receiptHistorySummaryText;
        private set => SetProperty(ref _receiptHistorySummaryText, value);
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
                RefreshAlertsCommand.RaiseCanExecuteChanged();
                QuickSelectAlertBookCommand.RaiseCanExecuteChanged();
                AddDraftItemCommand.RaiseCanExecuteChanged();
                RemoveDraftItemCommand.RaiseCanExecuteChanged();
                ClearDraftCommand.RaiseCanExecuteChanged();
                SubmitStockReceiptCommand.RaiseCanExecuteChanged();
                SearchReceiptsCommand.RaiseCanExecuteChanged();
                ResetReceiptFilterCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand RefreshAlertsCommand { get; }
    public RelayCommand QuickSelectAlertBookCommand { get; }
    public RelayCommand AddDraftItemCommand { get; }
    public RelayCommand RemoveDraftItemCommand { get; }
    public RelayCommand ClearDraftCommand { get; }
    public AsyncRelayCommand SubmitStockReceiptCommand { get; }
    public AsyncRelayCommand SearchReceiptsCommand { get; }
    public AsyncRelayCommand ResetReceiptFilterCommand { get; }

    public async Task InitializeAsync()
    {
        await RefreshAlertsNowAsync();

        if (IsAdmin)
        {
            await RefreshBooksAsync();
            await LoadStockReceiptsAsync();
        }
    }

    public void ApplyMonitorSnapshot(IReadOnlyList<LowStockAlertDto> alerts, DateTime? lastCheckedAtUtc)
    {
        LowStockAlerts.Clear();
        foreach (var alert in alerts)
        {
            LowStockAlerts.Add(alert);
        }

        OnPropertyChanged(nameof(LowStockCount));
        OnPropertyChanged(nameof(HasLowStockAlerts));

        if (lastCheckedAtUtc.HasValue)
        {
            var localTime = DateTime.SpecifyKind(lastCheckedAtUtc.Value, DateTimeKind.Utc).ToLocalTime();
            LastCheckedDisplay = $"Quét nền gần nhất: {localTime:HH:mm:ss dd/MM/yyyy}";
        }
        else
        {
            LastCheckedDisplay = "Chưa quét cảnh báo nền.";
        }

        AlertSummaryText = alerts.Count == 0
            ? "Tồn kho ổn định — không có sách đang kinh doanh nào chạm ngưỡng cảnh báo."
            : $"Phát hiện {alerts.Count} đầu sách đang kinh doanh sắp hết hàng (sắp xếp ưu tiên tồn thấp nhất).";
    }

    public async Task RefreshBooksAsync()
    {
        if (!IsAdmin)
        {
            return;
        }

        var result = await _bookService.SearchBooksAsync(
            _currentSession,
            new BookSearchFilter(IncludeInactive: false));

        if (!result.Succeeded || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Không thể tải danh sách sách cho phiếu nhập kho.";
            return;
        }

        var selectedBookId = SelectedImportBook?.Id;
        AvailableBooks.Clear();
        foreach (var book in result.Data)
        {
            AvailableBooks.Add(new ImportBookOption(
                book.Id,
                book.Isbn,
                book.Title,
                book.StockQuantity,
                book.UnitPrice));
        }

        SelectedImportBook = AvailableBooks.FirstOrDefault(b => b.Id == selectedBookId)
            ?? AvailableBooks.FirstOrDefault();
    }

    private async Task RefreshAlertsNowAsync()
    {
        ErrorMessage = null;
        IsBusy = true;

        try
        {
            var alerts = await _lowStockMonitor.RefreshNowAsync();
            ApplyMonitorSnapshot(alerts, _lowStockMonitor.LastCheckedAtUtc);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void QuickSelectAlertBook(LowStockAlertDto? alert)
    {
        if (!IsAdmin || alert is null)
        {
            return;
        }

        var match = AvailableBooks.FirstOrDefault(b => b.Id == alert.BookId);
        if (match is not null)
        {
            SelectedImportBook = match;
            var suggestedQty = Math.Max(5, alert.Deficit + 5);
            ItemQuantityText = suggestedQty.ToString(CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(ItemUnitCostText) && match.UnitPrice > 0)
            {
                var estimatedCost = Math.Max(1_000m, Math.Round(match.UnitPrice * 0.6m, 0));
                ItemUnitCostText = estimatedCost.ToString("0", CultureInfo.InvariantCulture);
            }

            StatusMessage = $"Đã chọn nhanh sách '{alert.Title}' vào biểu mẫu nhập kho.";
            ErrorMessage = null;
        }
    }

    private void AddDraftItem()
    {
        if (!IsAdmin || SelectedImportBook is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;

        if (!int.TryParse(ItemQuantityText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity) ||
            quantity <= 0)
        {
            ErrorMessage = "Số lượng nhập phải là số nguyên dương lớn hơn 0.";
            return;
        }

        if (!TryParseDecimal(ItemUnitCostText, out var unitCost) || unitCost <= 0m)
        {
            ErrorMessage = "Giá vốn nhập phải là số dương lớn hơn 0.";
            return;
        }

        if (DraftItems.Any(i => i.BookId == SelectedImportBook.Id))
        {
            ErrorMessage = $"Sách '{SelectedImportBook.Title}' đã có trong phiếu nhập. Vui lòng xóa dòng cũ trước khi thêm lại.";
            return;
        }

        DraftItems.Add(new StockReceiptDraftItem(
            SelectedImportBook.Id,
            SelectedImportBook.Isbn,
            SelectedImportBook.Title,
            quantity,
            unitCost));

        RecalculateDraftTotals();
    }

    private void RemoveDraftItem(StockReceiptDraftItem? item)
    {
        if (!IsAdmin || item is null)
        {
            return;
        }

        DraftItems.Remove(item);
        RecalculateDraftTotals();
    }

    private void ClearDraft()
    {
        DraftItems.Clear();
        RecalculateDraftTotals();
    }

    private void RecalculateDraftTotals()
    {
        DraftTotalQuantity = DraftItems.Sum(i => i.Quantity);
        DraftTotalCost = DraftItems.Sum(i => i.LineTotal);
        ClearDraftCommand.RaiseCanExecuteChanged();
        SubmitStockReceiptCommand.RaiseCanExecuteChanged();
    }

    private async Task SubmitStockReceiptAsync()
    {
        if (!IsAdmin || DraftItems.Count == 0)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;
        var succeeded = false;

        try
        {
            var request = new CreateStockReceiptRequest(
                SupplierName: SupplierName,
                Items: DraftItems
                    .Select(i => new StockReceiptItemRequest(i.BookId, i.Quantity, i.UnitCost))
                    .ToList(),
                Notes: Notes);

            var result = await _inventoryService.CreateStockReceiptAsync(_currentSession, request);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể lập phiếu nhập kho.";
                return;
            }

            var viCulture = CultureInfo.GetCultureInfo("vi-VN");
            StatusMessage = $"Đã nhập kho thành công phiếu {result.Data.ReceiptCode} ({result.Data.Items.Count} đầu sách • Tổng vốn: {result.Data.TotalCost.ToString("#,##0", viCulture)} ₫).";
            SupplierName = string.Empty;
            Notes = string.Empty;
            ItemQuantityText = "10";
            ItemUnitCostText = string.Empty;
            DraftItems.Clear();
            RecalculateDraftTotals();
            succeeded = true;
        }
        finally
        {
            IsBusy = false;
        }

        if (succeeded)
        {
            await RefreshBooksAsync();
            await LoadStockReceiptsAsync();
            var alerts = await _lowStockMonitor.RefreshNowAsync();
            ApplyMonitorSnapshot(alerts, _lowStockMonitor.LastCheckedAtUtc);

            if (StockReceiptCompletedAsync is not null)
            {
                await StockReceiptCompletedAsync.Invoke();
            }
        }
    }

    public async Task LoadStockReceiptsAsync()
    {
        if (!IsAdmin)
        {
            return;
        }

        ErrorMessage = null;
        IsBusy = true;

        try
        {
            DateTime? fromUtc = FilterFromDate.HasValue
                ? DateTime.SpecifyKind(FilterFromDate.Value.Date, DateTimeKind.Local).ToUniversalTime()
                : null;

            DateTime? toUtc = FilterToDate.HasValue
                ? DateTime.SpecifyKind(FilterToDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Local).ToUniversalTime()
                : null;

            var filter = new StockReceiptQueryFilter(
                FromUtc: fromUtc,
                ToUtc: toUtc,
                SupplierKeyword: FilterSupplierKeyword,
                ReceiptCodeKeyword: FilterReceiptCodeKeyword);

            var result = await _inventoryService.GetStockReceiptsAsync(_currentSession, filter);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể tải lịch sử phiếu nhập kho.";
                return;
            }

            var previousId = SelectedReceipt?.Id;
            StockReceipts.Clear();
            decimal totalCost = 0m;
            foreach (var receipt in result.Data)
            {
                StockReceipts.Add(receipt);
                totalCost += receipt.TotalCost;
            }

            SelectedReceipt = StockReceipts.FirstOrDefault(r => r.Id == previousId) ?? StockReceipts.FirstOrDefault();

            var viCulture = CultureInfo.GetCultureInfo("vi-VN");
            ReceiptHistorySummaryText = StockReceipts.Count == 0
                ? "Không có phiếu nhập kho nào phù hợp bộ lọc."
                : $"Hiển thị {StockReceipts.Count} phiếu nhập • Tổng chi phí: {totalCost.ToString("#,##0", viCulture)} ₫.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ResetReceiptFiltersAndLoadAsync()
    {
        FilterSupplierKeyword = string.Empty;
        FilterReceiptCodeKeyword = string.Empty;
        FilterFromDate = null;
        FilterToDate = null;
        await LoadStockReceiptsAsync();
    }

    private static bool TryParseDecimal(string? raw, out decimal value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = 0m;
            return false;
        }

        var trimmed = raw.Trim();
        return decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out value) ||
               decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.CurrentCulture, out value);
    }
}
