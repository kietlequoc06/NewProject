using System.Collections.ObjectModel;
using System.Globalization;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Wpf.Commands;

namespace BookstorePOS.Wpf.ViewModels;

public sealed class AiInsightsViewModel : ViewModelBase
{
    private readonly AuthSession _currentSession;
    private readonly IAiAssistantService _aiAssistantService;

    private DateTime? _fromDate;
    private DateTime? _toDate;
    private int _selectedTopCount = 5;

    private int _totalOrders;
    private int _totalBooksSold;
    private decimal _totalRevenue;
    private string _insightText = "Nhấn 'Phân tích xu hướng AI' để tổng hợp dữ liệu doanh thu và top sách bán chạy.";
    private RecommendationSource? _insightSource;
    private bool _hasResult;
    private string? _fallbackNotice;
    private string _lastAnalyzedText = string.Empty;

    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public AiInsightsViewModel(
        AuthSession currentSession,
        IAuthService authService,
        IAiAssistantService aiAssistantService)
    {
        _currentSession = currentSession ?? throw new ArgumentNullException(nameof(currentSession));
        ArgumentNullException.ThrowIfNull(authService);
        _aiAssistantService = aiAssistantService ?? throw new ArgumentNullException(nameof(aiAssistantService));

        IsAdmin = authService.HasPermission(currentSession, UserRole.Admin);
        AvailableTopCounts = [3, 5, 10, 20];
        TopSellingBooks = new ObservableCollection<TopSellingBookDto>();

        AnalyzeTrendCommand = new AsyncRelayCommand(
            _ => AnalyzeTrendAsync(),
            _ => IsAdmin && !IsBusy,
            ex => ErrorMessage = $"Lỗi khi phân tích xu hướng bán hàng: {ex.Message}");

        ResetFilterCommand = new AsyncRelayCommand(
            _ => ResetFiltersAndAnalyzeAsync(),
            _ => IsAdmin && !IsBusy,
            ex => ErrorMessage = $"Lỗi khi đặt lại bộ lọc phân tích: {ex.Message}");
    }

    public bool IsAdmin { get; }
    public IReadOnlyList<int> AvailableTopCounts { get; }
    public ObservableCollection<TopSellingBookDto> TopSellingBooks { get; }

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

    public int SelectedTopCount
    {
        get => _selectedTopCount;
        set => SetProperty(ref _selectedTopCount, value);
    }

    public int TotalOrders
    {
        get => _totalOrders;
        private set => SetProperty(ref _totalOrders, value);
    }

    public int TotalBooksSold
    {
        get => _totalBooksSold;
        private set => SetProperty(ref _totalBooksSold, value);
    }

    public decimal TotalRevenue
    {
        get => _totalRevenue;
        private set => SetProperty(ref _totalRevenue, value);
    }

    public string InsightText
    {
        get => _insightText;
        private set => SetProperty(ref _insightText, value);
    }

    public RecommendationSource? InsightSource
    {
        get => _insightSource;
        private set => SetProperty(ref _insightSource, value);
    }

    public bool HasResult
    {
        get => _hasResult;
        private set => SetProperty(ref _hasResult, value);
    }

    public string? FallbackNotice
    {
        get => _fallbackNotice;
        private set => SetProperty(ref _fallbackNotice, value);
    }

    public string LastAnalyzedText
    {
        get => _lastAnalyzedText;
        private set => SetProperty(ref _lastAnalyzedText, value);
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
                AnalyzeTrendCommand.RaiseCanExecuteChanged();
                ResetFilterCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand AnalyzeTrendCommand { get; }
    public AsyncRelayCommand ResetFilterCommand { get; }

    public async Task InitializeAsync()
    {
        if (!IsAdmin)
        {
            return;
        }

        await AnalyzeTrendAsync();
    }

    public async Task RefreshIfLoadedAsync()
    {
        if (!IsAdmin || !HasResult || IsBusy)
        {
            return;
        }

        await AnalyzeTrendAsync();
    }

    public async Task AnalyzeTrendAsync()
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
            DateTime? fromUtc = FromDate.HasValue
                ? DateTime.SpecifyKind(FromDate.Value.Date, DateTimeKind.Local).ToUniversalTime()
                : null;

            DateTime? toUtc = ToDate.HasValue
                ? DateTime.SpecifyKind(ToDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Local).ToUniversalTime()
                : null;

            if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
            {
                ErrorMessage = "Ngày bắt đầu không được lớn hơn ngày kết thúc.";
                return;
            }

            var request = new SalesTrendRequest(
                FromUtc: fromUtc,
                ToUtc: toUtc,
                TopCount: SelectedTopCount);

            var result = await _aiAssistantService.GetSalesTrendSummaryAsync(_currentSession, request);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể phân tích xu hướng bán hàng.";
                return;
            }

            var summary = result.Data;
            TotalOrders = summary.TotalOrders;
            TotalBooksSold = summary.TotalBooksSold;
            TotalRevenue = summary.TotalRevenue;
            InsightText = summary.InsightText;
            InsightSource = summary.Source;
            HasResult = true;
            FallbackNotice = summary.UsedFallback && !string.IsNullOrWhiteSpace(summary.FallbackReason)
                ? $"Đang dùng phân tích nội bộ (Fallback): {summary.FallbackReason}"
                : null;

            TopSellingBooks.Clear();
            foreach (var book in summary.TopSellingBooks)
            {
                TopSellingBooks.Add(book);
            }

            LastAnalyzedText = $"Cập nhật lúc {DateTime.Now.ToString("HH:mm:ss dd/MM/yyyy", CultureInfo.InvariantCulture)}";
            StatusMessage = summary.Source == RecommendationSource.GeminiAi
                ? "Đã hoàn tất phân tích xu hướng bán hàng bằng Gemini AI (số liệu đối chiếu 100% từ SQLite)."
                : "Đã tổng hợp xu hướng bán hàng bằng thuật toán Fallback nội bộ (dữ liệu thật 100% từ SQLite).";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ResetFiltersAndAnalyzeAsync()
    {
        FromDate = null;
        ToDate = null;
        SelectedTopCount = 5;
        await AnalyzeTrendAsync();
    }
}
