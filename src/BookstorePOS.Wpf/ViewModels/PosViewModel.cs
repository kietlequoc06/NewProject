using System.Collections.ObjectModel;
using System.Globalization;
using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Wpf.Commands;

namespace BookstorePOS.Wpf.ViewModels;

public sealed class PosCartItemViewModel : ViewModelBase
{
    private int _quantity;
    private int _availableStock;

    public PosCartItemViewModel(BookDto book, int quantity)
    {
        ArgumentNullException.ThrowIfNull(book);

        BookId = book.Id;
        Isbn = book.Isbn;
        Title = book.Title;
        UnitPrice = book.UnitPrice;
        _availableStock = book.StockQuantity;
        _quantity = quantity;
    }

    public int BookId { get; }
    public string Isbn { get; }
    public string Title { get; }
    public decimal UnitPrice { get; }

    public int AvailableStock
    {
        get => _availableStock;
        set => SetProperty(ref _availableStock, value);
    }

    public int Quantity
    {
        get => _quantity;
        set
        {
            if (SetProperty(ref _quantity, value))
            {
                OnPropertyChanged(nameof(LineTotal));
            }
        }
    }

    public decimal LineTotal => PosPricingCalculator.CalculateLineTotal(UnitPrice, Quantity);
}

public sealed class PosViewModel : ViewModelBase
{
    private readonly AuthSession _currentSession;
    private readonly IBookService _bookService;
    private readonly IPosOrderService _posOrderService;
    private readonly IAiAssistantService _aiAssistantService;

    private string _searchKeyword = string.Empty;
    private string _customerName = string.Empty;
    private string _discountPercentText = "0";
    private PaymentMethod _selectedPaymentMethod = PaymentMethod.Cash;
    private string _amountPaidText = string.Empty;

    private string _customerInterest = string.Empty;
    private RecommendationSource? _aiRecommendationSource;
    private bool _hasAiRecommendationResult;
    private string? _aiSummaryText = "Nhập nhu cầu khách hàng hoặc chọn sách vào giỏ rồi nhấn 'Gợi ý sách AI'.";
    private string? _aiFallbackNotice;
    private string? _aiErrorMessage;
    private bool _isAiBusy;

    private decimal _subtotal;
    private decimal _discountAmount;
    private decimal _totalAmount;
    private decimal _changeAmount;
    private string _paymentValidationHint = string.Empty;

    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public PosViewModel(
        AuthSession currentSession,
        IBookService bookService,
        IPosOrderService posOrderService,
        IAiAssistantService aiAssistantService)
    {
        _currentSession = currentSession ?? throw new ArgumentNullException(nameof(currentSession));
        _bookService = bookService ?? throw new ArgumentNullException(nameof(bookService));
        _posOrderService = posOrderService ?? throw new ArgumentNullException(nameof(posOrderService));
        _aiAssistantService = aiAssistantService ?? throw new ArgumentNullException(nameof(aiAssistantService));

        AvailableBooks = new ObservableCollection<BookDto>();
        CartItems = new ObservableCollection<PosCartItemViewModel>();
        RecommendedBooks = new ObservableCollection<RecommendedBookDto>();
        AvailablePaymentMethods = [PaymentMethod.Cash, PaymentMethod.BankTransfer, PaymentMethod.Card];

        SearchBooksCommand = new AsyncRelayCommand(
            _ => SearchBooksAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi tìm kiếm sách tại quầy: {ex.Message}");

        AddToCartCommand = new RelayCommand(
            param => AddToCart(param as BookDto),
            param => !IsBusy && param is BookDto);

        IncreaseQuantityCommand = new RelayCommand(
            param => IncreaseQuantity(param as PosCartItemViewModel),
            param => !IsBusy && param is PosCartItemViewModel);

        DecreaseQuantityCommand = new RelayCommand(
            param => DecreaseQuantity(param as PosCartItemViewModel),
            param => !IsBusy && param is PosCartItemViewModel);

        RemoveCartItemCommand = new RelayCommand(
            param => RemoveCartItem(param as PosCartItemViewModel),
            param => !IsBusy && param is PosCartItemViewModel);

        ClearCartCommand = new RelayCommand(
            _ => ClearCart(),
            _ => !IsBusy && CartItems.Count > 0);

        FillExactAmountCommand = new RelayCommand(
            _ => FillExactAmount(),
            _ => !IsBusy && CartItems.Count > 0);

        CheckoutCommand = new AsyncRelayCommand(
            _ => CheckoutAsync(),
            _ => !IsBusy && CartItems.Count > 0,
            ex => ErrorMessage = $"Lỗi khi thanh toán hóa đơn: {ex.Message}");

        GetAiRecommendationsCommand = new AsyncRelayCommand(
            _ => GetAiRecommendationsAsync(),
            _ => !IsAiBusy,
            ex => AiErrorMessage = $"Lỗi khi lấy gợi ý sách AI: {ex.Message}");

        AddRecommendedToCartCommand = new AsyncRelayCommand(
            param => AddRecommendedToCartAsync(param as RecommendedBookDto),
            param => !IsBusy && param is RecommendedBookDto,
            ex => ErrorMessage = $"Lỗi khi thêm sách gợi ý vào giỏ: {ex.Message}");
    }

    public event Func<SaleOrderDto, string, Task>? OrderCompletedAsync;

    public ObservableCollection<BookDto> AvailableBooks { get; }
    public ObservableCollection<PosCartItemViewModel> CartItems { get; }
    public ObservableCollection<RecommendedBookDto> RecommendedBooks { get; }
    public IReadOnlyList<PaymentMethod> AvailablePaymentMethods { get; }

    public string CustomerInterest
    {
        get => _customerInterest;
        set => SetProperty(ref _customerInterest, value);
    }

    public RecommendationSource? AiRecommendationSource
    {
        get => _aiRecommendationSource;
        private set => SetProperty(ref _aiRecommendationSource, value);
    }

    public bool HasAiRecommendationResult
    {
        get => _hasAiRecommendationResult;
        private set => SetProperty(ref _hasAiRecommendationResult, value);
    }

    public string? AiSummaryText
    {
        get => _aiSummaryText;
        private set => SetProperty(ref _aiSummaryText, value);
    }

    public string? AiFallbackNotice
    {
        get => _aiFallbackNotice;
        private set => SetProperty(ref _aiFallbackNotice, value);
    }

    public string? AiErrorMessage
    {
        get => _aiErrorMessage;
        private set => SetProperty(ref _aiErrorMessage, value);
    }

    public bool IsAiBusy
    {
        get => _isAiBusy;
        private set
        {
            if (SetProperty(ref _isAiBusy, value))
            {
                OnPropertyChanged(nameof(AiButtonText));
                GetAiRecommendationsCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string AiButtonText => IsAiBusy ? "Đang gợi ý..." : "Gợi ý sách AI";

    public string SearchKeyword
    {
        get => _searchKeyword;
        set => SetProperty(ref _searchKeyword, value);
    }

    public string CustomerName
    {
        get => _customerName;
        set => SetProperty(ref _customerName, value);
    }

    public string DiscountPercentText
    {
        get => _discountPercentText;
        set
        {
            if (SetProperty(ref _discountPercentText, value))
            {
                RecalculateTotals();
            }
        }
    }

    public PaymentMethod SelectedPaymentMethod
    {
        get => _selectedPaymentMethod;
        set => SetProperty(ref _selectedPaymentMethod, value);
    }

    public string AmountPaidText
    {
        get => _amountPaidText;
        set
        {
            if (SetProperty(ref _amountPaidText, value))
            {
                RecalculateTotals();
            }
        }
    }

    public decimal Subtotal
    {
        get => _subtotal;
        private set => SetProperty(ref _subtotal, value);
    }

    public decimal DiscountAmount
    {
        get => _discountAmount;
        private set => SetProperty(ref _discountAmount, value);
    }

    public decimal TotalAmount
    {
        get => _totalAmount;
        private set => SetProperty(ref _totalAmount, value);
    }

    public decimal ChangeAmount
    {
        get => _changeAmount;
        private set => SetProperty(ref _changeAmount, value);
    }

    public string PaymentValidationHint
    {
        get => _paymentValidationHint;
        private set => SetProperty(ref _paymentValidationHint, value);
    }

    public int TotalCartQuantity => CartItems.Sum(i => i.Quantity);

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

    public AsyncRelayCommand SearchBooksCommand { get; }
    public RelayCommand AddToCartCommand { get; }
    public RelayCommand IncreaseQuantityCommand { get; }
    public RelayCommand DecreaseQuantityCommand { get; }
    public RelayCommand RemoveCartItemCommand { get; }
    public RelayCommand ClearCartCommand { get; }
    public RelayCommand FillExactAmountCommand { get; }
    public AsyncRelayCommand CheckoutCommand { get; }
    public AsyncRelayCommand GetAiRecommendationsCommand { get; }
    public AsyncRelayCommand AddRecommendedToCartCommand { get; }

    public async Task InitializeAsync()
    {
        await SearchBooksAsync();
    }

    public async Task RefreshBooksAsync()
    {
        await SearchBooksAsync();
    }

    private async Task SearchBooksAsync()
    {
        ErrorMessage = null;
        IsBusy = true;

        try
        {
            var filter = new BookSearchFilter(
                Keyword: SearchKeyword,
                CategoryId: null,
                IncludeInactive: false,
                LowStockOnly: false);

            var result = await _bookService.SearchBooksAsync(_currentSession, filter);
            if (!result.Succeeded || result.Data is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể tải danh sách sách bán tại quầy.";
                return;
            }

            AvailableBooks.Clear();
            var stockByBookId = new Dictionary<int, int>();
            foreach (var book in result.Data)
            {
                AvailableBooks.Add(book);
                stockByBookId[book.Id] = book.StockQuantity;
            }

            foreach (var cartItem in CartItems)
            {
                if (stockByBookId.TryGetValue(cartItem.BookId, out var latestStock))
                {
                    cartItem.AvailableStock = latestStock;
                }
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void AddToCart(BookDto? book)
    {
        if (book is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;

        if (!book.IsActive)
        {
            ErrorMessage = $"Sách '{book.Title}' hiện đã ngừng kinh doanh.";
            return;
        }

        if (book.StockQuantity <= 0)
        {
            ErrorMessage = $"Sách '{book.Title}' hiện đã hết hàng trong kho.";
            return;
        }

        var existing = CartItems.FirstOrDefault(i => i.BookId == book.Id);
        if (existing is not null)
        {
            existing.AvailableStock = book.StockQuantity;
            if (existing.Quantity + 1 > book.StockQuantity)
            {
                ErrorMessage = $"Sách '{book.Title}' chỉ còn {book.StockQuantity} cuốn trong kho.";
                return;
            }

            existing.Quantity += 1;
        }
        else
        {
            CartItems.Add(new PosCartItemViewModel(book, 1));
        }

        RecalculateTotals();
        RaiseAllCommandStates();
    }

    private void IncreaseQuantity(PosCartItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        ErrorMessage = null;
        if (item.Quantity + 1 > item.AvailableStock)
        {
            ErrorMessage = $"Sách '{item.Title}' chỉ còn {item.AvailableStock} cuốn trong kho.";
            return;
        }

        item.Quantity += 1;
        RecalculateTotals();
    }

    private void DecreaseQuantity(PosCartItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        ErrorMessage = null;
        if (item.Quantity <= 1)
        {
            CartItems.Remove(item);
        }
        else
        {
            item.Quantity -= 1;
        }

        RecalculateTotals();
        RaiseAllCommandStates();
    }

    private void RemoveCartItem(PosCartItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        ErrorMessage = null;
        CartItems.Remove(item);
        RecalculateTotals();
        RaiseAllCommandStates();
    }

    private void ClearCart()
    {
        CartItems.Clear();
        CustomerName = string.Empty;
        DiscountPercentText = "0";
        AmountPaidText = string.Empty;
        SelectedPaymentMethod = PaymentMethod.Cash;
        ErrorMessage = null;
        StatusMessage = null;
        RecalculateTotals();
        RaiseAllCommandStates();
    }

    private void FillExactAmount()
    {
        RecalculateTotals();
        AmountPaidText = TotalAmount.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private async Task CheckoutAsync()
    {
        ErrorMessage = null;
        StatusMessage = null;

        if (CartItems.Count == 0)
        {
            ErrorMessage = "Giỏ hàng đang trống. Vui lòng chọn ít nhất một cuốn sách.";
            return;
        }

        if (!TryParseOptionalDecimal(DiscountPercentText, defaultValue: 0m, out var discountPercent) ||
            discountPercent < 0m || discountPercent > 100m)
        {
            ErrorMessage = "Phần trăm chiết khấu phải là số trong khoảng từ 0 đến 100.";
            return;
        }

        if (!TryParseOptionalDecimal(AmountPaidText, defaultValue: -1m, out var amountPaid) || amountPaid < 0m)
        {
            ErrorMessage = "Vui lòng nhập số tiền khách đưa hợp lệ.";
            return;
        }

        IsBusy = true;
        SaleOrderDto? createdOrder = null;
        var receiptText = string.Empty;

        try
        {
            var items = CartItems
                .Select(i => new SaleOrderItemRequest(i.BookId, i.Quantity))
                .ToList();

            var request = new CreateSaleOrderRequest(
                Items: items,
                PaymentMethod: SelectedPaymentMethod,
                AmountPaid: amountPaid,
                DiscountPercent: discountPercent,
                CustomerName: CustomerName);

            var createResult = await _posOrderService.CreateOrderAsync(_currentSession, request);
            if (!createResult.Succeeded || createResult.Data is null)
            {
                ErrorMessage = createResult.ErrorMessage ?? "Thanh toán thất bại.";
                return;
            }

            createdOrder = createResult.Data;

            var receiptResult = await _posOrderService.FormatReceiptTextAsync(_currentSession, createdOrder.Id);
            receiptText = receiptResult.Succeeded && !string.IsNullOrWhiteSpace(receiptResult.Data)
                ? receiptResult.Data
                : $"Hóa đơn {createdOrder.OrderCode} — Tổng thanh toán: {createdOrder.TotalAmount:N0}";
        }
        finally
        {
            IsBusy = false;
        }

        if (createdOrder is not null)
        {
            ClearCart();
            StatusMessage = $"Thanh toán thành công hóa đơn {createdOrder.OrderCode} — Tổng: {createdOrder.TotalAmount:N0} ₫ (Tiền thối: {createdOrder.ChangeAmount:N0} ₫).";

            await SearchBooksAsync();

            if (OrderCompletedAsync is not null)
            {
                await OrderCompletedAsync.Invoke(createdOrder, receiptText);
            }
        }
    }

    private void RecalculateTotals()
    {
        var subtotal = CartItems.Sum(i => i.LineTotal);
        Subtotal = subtotal;
        OnPropertyChanged(nameof(TotalCartQuantity));

        if (!TryParseOptionalDecimal(DiscountPercentText, defaultValue: 0m, out var discountPercent) ||
            discountPercent < 0m || discountPercent > 100m)
        {
            DiscountAmount = 0m;
            TotalAmount = subtotal;
            ChangeAmount = 0m;
            PaymentValidationHint = "Chiết khấu phải nằm trong khoảng 0% – 100%.";
            return;
        }

        var hasAmountPaid = TryParseOptionalDecimal(AmountPaidText, defaultValue: 0m, out var amountPaid);
        var totals = PosPricingCalculator.CalculateTotals(subtotal, discountPercent, hasAmountPaid ? amountPaid : 0m);

        DiscountAmount = totals.DiscountAmount;
        TotalAmount = totals.TotalAmount;

        if (!hasAmountPaid || amountPaid < 0m)
        {
            ChangeAmount = 0m;
            PaymentValidationHint = "Số tiền khách đưa không đúng định dạng.";
            return;
        }

        if (CartItems.Count > 0 && amountPaid < totals.TotalAmount)
        {
            ChangeAmount = 0m;
            var shortfall = totals.TotalAmount - amountPaid;
            PaymentValidationHint = $"Còn thiếu {shortfall.ToString("#,##0.##", CultureInfo.GetCultureInfo("vi-VN"))} ₫.";
            return;
        }

        ChangeAmount = totals.ChangeAmount > 0m ? totals.ChangeAmount : 0m;
        PaymentValidationHint = string.Empty;
    }

    private void RaiseAllCommandStates()
    {
        SearchBooksCommand.RaiseCanExecuteChanged();
        AddToCartCommand.RaiseCanExecuteChanged();
        IncreaseQuantityCommand.RaiseCanExecuteChanged();
        DecreaseQuantityCommand.RaiseCanExecuteChanged();
        RemoveCartItemCommand.RaiseCanExecuteChanged();
        ClearCartCommand.RaiseCanExecuteChanged();
        FillExactAmountCommand.RaiseCanExecuteChanged();
        CheckoutCommand.RaiseCanExecuteChanged();
        AddRecommendedToCartCommand.RaiseCanExecuteChanged();
    }

    private async Task GetAiRecommendationsAsync()
    {
        AiErrorMessage = null;
        AiFallbackNotice = null;
        IsAiBusy = true;

        try
        {
            var cartBookIds = CartItems.Select(i => i.BookId).Distinct().ToList();
            var request = new BookRecommendationRequest(
                CartBookIds: cartBookIds,
                CustomerInterest: CustomerInterest,
                MaxResults: 5,
                OnlyInStock: true);

            var result = await _aiAssistantService.RecommendBooksAsync(_currentSession, request);
            if (!result.Succeeded || result.Data is null)
            {
                AiErrorMessage = result.ErrorMessage ?? "Không thể tải gợi ý sách AI.";
                return;
            }

            var response = result.Data;
            AiRecommendationSource = response.Source;
            HasAiRecommendationResult = true;
            AiSummaryText = response.Summary;
            AiFallbackNotice = response.UsedFallback && !string.IsNullOrWhiteSpace(response.FallbackReason)
                ? $"Chế độ dự phòng: {response.FallbackReason}"
                : null;

            RecommendedBooks.Clear();
            foreach (var rec in response.Recommendations)
            {
                RecommendedBooks.Add(rec);
            }
        }
        finally
        {
            IsAiBusy = false;
        }
    }

    private async Task AddRecommendedToCartAsync(RecommendedBookDto? recommended)
    {
        if (recommended is null)
        {
            return;
        }

        var book = AvailableBooks.FirstOrDefault(b => b.Id == recommended.BookId);
        if (book is null)
        {
            var lookup = await _bookService.GetBookByIdAsync(_currentSession, recommended.BookId);
            if (!lookup.Succeeded || lookup.Data is null)
            {
                ErrorMessage = lookup.ErrorMessage ?? $"Không thể tải thông tin sách '{recommended.Title}'.";
                return;
            }

            book = lookup.Data;
        }

        var countBefore = TotalCartQuantity;
        AddToCart(book);
        if (TotalCartQuantity > countBefore)
        {
            RecommendedBooks.Remove(recommended);
            StatusMessage = $"Đã thêm '{book.Title}' từ Trợ lý AI vào giỏ hàng.";
        }
    }

    private static bool TryParseOptionalDecimal(string? raw, decimal defaultValue, out decimal value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = defaultValue;
            return true;
        }

        var trimmed = raw.Trim();
        return decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out value) ||
               decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.CurrentCulture, out value);
    }
}
