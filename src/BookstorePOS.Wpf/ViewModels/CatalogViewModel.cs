using System.Collections.ObjectModel;
using System.Globalization;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Wpf.Commands;

namespace BookstorePOS.Wpf.ViewModels;

public sealed record CategoryFilterOption(int? CategoryId, string DisplayName);

public sealed class CatalogViewModel : ViewModelBase
{
    private static readonly CategoryFilterOption AllCategoriesOption = new(null, "Tất cả thể loại");

    private readonly AuthSession _currentSession;
    private readonly ICategoryService _categoryService;
    private readonly IBookService _bookService;

    private string _searchKeyword = string.Empty;
    private CategoryFilterOption _selectedCategoryFilter = AllCategoriesOption;
    private bool _lowStockOnly;
    private bool _includeInactiveBooks;

    private BookDto? _selectedBook;
    private int? _editingBookId;
    private string _bookIsbn = string.Empty;
    private string _bookTitle = string.Empty;
    private string _bookAuthor = string.Empty;
    private string _bookPublisher = string.Empty;
    private CategoryDto? _selectedBookCategory;
    private string _bookUnitPriceText = string.Empty;
    private string _bookInitialStockText = "0";
    private string _bookLowStockThresholdText = "5";
    private bool _bookIsActive = true;

    private CategoryDto? _selectedCategory;
    private int? _editingCategoryId;
    private string _categoryName = string.Empty;
    private string _categoryDescription = string.Empty;
    private bool _categoryIsActive = true;

    private string _catalogSummaryText = "Chưa có dữ liệu sách.";
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _isBusy;

    public CatalogViewModel(
        AuthSession currentSession,
        IAuthService authService,
        ICategoryService categoryService,
        IBookService bookService)
    {
        _currentSession = currentSession ?? throw new ArgumentNullException(nameof(currentSession));
        ArgumentNullException.ThrowIfNull(authService);
        _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
        _bookService = bookService ?? throw new ArgumentNullException(nameof(bookService));

        IsAdmin = authService.HasPermission(currentSession, UserRole.Admin);

        Books = new ObservableCollection<BookDto>();
        Categories = new ObservableCollection<CategoryDto>();
        BookFormCategories = new ObservableCollection<CategoryDto>();
        CategoryFilterOptions = new ObservableCollection<CategoryFilterOption> { AllCategoriesOption };

        SearchBooksCommand = new AsyncRelayCommand(
            _ => SearchBooksAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi tìm kiếm sách: {ex.Message}");

        ResetFilterCommand = new AsyncRelayCommand(
            _ => ResetFiltersAndSearchAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi đặt lại bộ lọc: {ex.Message}");

        RefreshAllCommand = new AsyncRelayCommand(
            _ => ReloadAllAsync(),
            _ => !IsBusy,
            ex => ErrorMessage = $"Lỗi khi tải lại danh mục: {ex.Message}");

        SaveBookCommand = new AsyncRelayCommand(
            _ => SaveBookAsync(),
            _ => IsAdmin && !IsBusy,
            ex => ErrorMessage = $"Lỗi khi lưu thông tin sách: {ex.Message}");

        NewBookFormCommand = new RelayCommand(
            _ => ResetBookForm(),
            _ => IsAdmin && !IsBusy);

        EditBookCommand = new RelayCommand(
            param => BeginEditBook(param as BookDto ?? SelectedBook),
            param => IsAdmin && !IsBusy && (param is BookDto || SelectedBook is not null));

        ToggleBookActiveCommand = new AsyncRelayCommand(
            param => ToggleBookActiveAsync(param as BookDto ?? SelectedBook),
            param => IsAdmin && !IsBusy && (param is BookDto || SelectedBook is not null),
            ex => ErrorMessage = $"Lỗi khi cập nhật trạng thái sách: {ex.Message}");

        SaveCategoryCommand = new AsyncRelayCommand(
            _ => SaveCategoryAsync(),
            _ => IsAdmin && !IsBusy,
            ex => ErrorMessage = $"Lỗi khi lưu thể loại: {ex.Message}");

        NewCategoryFormCommand = new RelayCommand(
            _ => ResetCategoryForm(),
            _ => IsAdmin && !IsBusy);

        EditCategoryCommand = new RelayCommand(
            param => BeginEditCategory(param as CategoryDto ?? SelectedCategory),
            param => IsAdmin && !IsBusy && (param is CategoryDto || SelectedCategory is not null));
    }

    public event Func<Task>? CatalogChangedAsync;

    public bool IsAdmin { get; }

    public ObservableCollection<BookDto> Books { get; }
    public ObservableCollection<CategoryDto> Categories { get; }
    public ObservableCollection<CategoryDto> BookFormCategories { get; }
    public ObservableCollection<CategoryFilterOption> CategoryFilterOptions { get; }

    public string SearchKeyword
    {
        get => _searchKeyword;
        set => SetProperty(ref _searchKeyword, value);
    }

    public CategoryFilterOption SelectedCategoryFilter
    {
        get => _selectedCategoryFilter;
        set => SetProperty(ref _selectedCategoryFilter, value ?? AllCategoriesOption);
    }

    public bool LowStockOnly
    {
        get => _lowStockOnly;
        set => SetProperty(ref _lowStockOnly, value);
    }

    public bool IncludeInactiveBooks
    {
        get => _includeInactiveBooks;
        set => SetProperty(ref _includeInactiveBooks, value);
    }

    public BookDto? SelectedBook
    {
        get => _selectedBook;
        set
        {
            if (SetProperty(ref _selectedBook, value))
            {
                EditBookCommand.RaiseCanExecuteChanged();
                ToggleBookActiveCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsEditingBook => _editingBookId.HasValue;
    public bool CanEditInitialStock => !IsEditingBook && !IsBusy;
    public string BookFormTitle => IsEditingBook ? $"Cập nhật sách #{_editingBookId}" : "Thêm sách mới";
    public string BookSaveButtonText => IsEditingBook ? "Lưu thay đổi sách" : "Thêm sách mới";

    public string BookIsbn
    {
        get => _bookIsbn;
        set => SetProperty(ref _bookIsbn, value);
    }

    public string BookTitle
    {
        get => _bookTitle;
        set => SetProperty(ref _bookTitle, value);
    }

    public string BookAuthor
    {
        get => _bookAuthor;
        set => SetProperty(ref _bookAuthor, value);
    }

    public string BookPublisher
    {
        get => _bookPublisher;
        set => SetProperty(ref _bookPublisher, value);
    }

    public CategoryDto? SelectedBookCategory
    {
        get => _selectedBookCategory;
        set => SetProperty(ref _selectedBookCategory, value);
    }

    public string BookUnitPriceText
    {
        get => _bookUnitPriceText;
        set => SetProperty(ref _bookUnitPriceText, value);
    }

    public string BookInitialStockText
    {
        get => _bookInitialStockText;
        set => SetProperty(ref _bookInitialStockText, value);
    }

    public string BookLowStockThresholdText
    {
        get => _bookLowStockThresholdText;
        set => SetProperty(ref _bookLowStockThresholdText, value);
    }

    public bool BookIsActive
    {
        get => _bookIsActive;
        set => SetProperty(ref _bookIsActive, value);
    }

    public CategoryDto? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                EditCategoryCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsEditingCategory => _editingCategoryId.HasValue;
    public string CategoryFormTitle => IsEditingCategory ? $"Cập nhật thể loại #{_editingCategoryId}" : "Thêm thể loại mới";
    public string CategorySaveButtonText => IsEditingCategory ? "Lưu thể loại" : "Thêm thể loại";

    public string CategoryName
    {
        get => _categoryName;
        set => SetProperty(ref _categoryName, value);
    }

    public string CategoryDescription
    {
        get => _categoryDescription;
        set => SetProperty(ref _categoryDescription, value);
    }

    public bool CategoryIsActive
    {
        get => _categoryIsActive;
        set => SetProperty(ref _categoryIsActive, value);
    }

    public string CatalogSummaryText
    {
        get => _catalogSummaryText;
        private set => SetProperty(ref _catalogSummaryText, value);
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
                OnPropertyChanged(nameof(CanEditInitialStock));
                SearchBooksCommand.RaiseCanExecuteChanged();
                ResetFilterCommand.RaiseCanExecuteChanged();
                RefreshAllCommand.RaiseCanExecuteChanged();
                SaveBookCommand.RaiseCanExecuteChanged();
                NewBookFormCommand.RaiseCanExecuteChanged();
                EditBookCommand.RaiseCanExecuteChanged();
                ToggleBookActiveCommand.RaiseCanExecuteChanged();
                SaveCategoryCommand.RaiseCanExecuteChanged();
                NewCategoryFormCommand.RaiseCanExecuteChanged();
                EditCategoryCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand SearchBooksCommand { get; }
    public AsyncRelayCommand ResetFilterCommand { get; }
    public AsyncRelayCommand RefreshAllCommand { get; }
    public AsyncRelayCommand SaveBookCommand { get; }
    public RelayCommand NewBookFormCommand { get; }
    public RelayCommand EditBookCommand { get; }
    public AsyncRelayCommand ToggleBookActiveCommand { get; }
    public AsyncRelayCommand SaveCategoryCommand { get; }
    public RelayCommand NewCategoryFormCommand { get; }
    public RelayCommand EditCategoryCommand { get; }

    public async Task InitializeAsync()
    {
        await ReloadAllAsync();
    }

    public async Task RefreshBooksAfterSaleAsync()
    {
        await SearchBooksAsync();
    }

    private async Task ReloadAllAsync()
    {
        ErrorMessage = null;
        IsBusy = true;

        try
        {
            await LoadCategoriesCoreAsync();
            await SearchBooksCoreAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SearchBooksAsync()
    {
        ErrorMessage = null;
        IsBusy = true;

        try
        {
            await SearchBooksCoreAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ResetFiltersAndSearchAsync()
    {
        SearchKeyword = string.Empty;
        SelectedCategoryFilter = AllCategoriesOption;
        LowStockOnly = false;
        IncludeInactiveBooks = false;
        StatusMessage = null;
        await SearchBooksAsync();
    }

    private async Task LoadCategoriesCoreAsync()
    {
        var result = await _categoryService.GetCategoriesAsync(_currentSession, includeInactive: IsAdmin);
        if (!result.Succeeded || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Không thể tải danh sách thể loại.";
            return;
        }

        var selectedFilterId = SelectedCategoryFilter?.CategoryId;
        var selectedBookCategoryId = SelectedBookCategory?.Id;

        Categories.Clear();
        foreach (var category in result.Data)
        {
            Categories.Add(category);
        }

        CategoryFilterOptions.Clear();
        CategoryFilterOptions.Add(AllCategoriesOption);
        foreach (var category in result.Data)
        {
            var label = category.IsActive ? category.Name : $"{category.Name} (Đã khóa)";
            CategoryFilterOptions.Add(new CategoryFilterOption(category.Id, label));
        }

        SelectedCategoryFilter = CategoryFilterOptions.FirstOrDefault(o => o.CategoryId == selectedFilterId)
            ?? AllCategoriesOption;

        RebuildBookFormCategories(selectedBookCategoryId);
    }

    private void RebuildBookFormCategories(int? preferredCategoryId)
    {
        BookFormCategories.Clear();
        foreach (var category in Categories)
        {
            if (category.IsActive || (IsEditingBook && category.Id == preferredCategoryId))
            {
                BookFormCategories.Add(category);
            }
        }

        SelectedBookCategory = BookFormCategories.FirstOrDefault(c => c.Id == preferredCategoryId)
            ?? BookFormCategories.FirstOrDefault();
    }

    private async Task SearchBooksCoreAsync()
    {
        var filter = new BookSearchFilter(
            Keyword: SearchKeyword,
            CategoryId: SelectedCategoryFilter?.CategoryId,
            IncludeInactive: IncludeInactiveBooks,
            LowStockOnly: LowStockOnly);

        var result = await _bookService.SearchBooksAsync(_currentSession, filter);
        if (!result.Succeeded || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Không thể tải danh sách sách.";
            return;
        }

        Books.Clear();
        var lowStockCount = 0;
        foreach (var book in result.Data)
        {
            Books.Add(book);
            if (book.IsLowStock)
            {
                lowStockCount++;
            }
        }

        CatalogSummaryText = Books.Count == 0
            ? "Không tìm thấy sách phù hợp với bộ lọc hiện tại."
            : $"Hiển thị {Books.Count} đầu sách ({lowStockCount} sách sắp hết hàng).";
    }

    private async Task SaveBookAsync()
    {
        if (!IsAdmin)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;

        if (SelectedBookCategory is null)
        {
            ErrorMessage = "Vui lòng tạo hoặc chọn một thể loại sách đang hoạt động.";
            return;
        }

        if (!TryParseDecimal(BookUnitPriceText, out var unitPrice))
        {
            ErrorMessage = "Đơn giá sách không đúng định dạng số.";
            return;
        }

        if (!int.TryParse(BookLowStockThresholdText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var lowStockThreshold))
        {
            ErrorMessage = "Ngưỡng sắp hết hàng phải là số nguyên.";
            return;
        }

        IsBusy = true;
        var savedSuccessfully = false;

        try
        {
            if (IsEditingBook)
            {
                var updateRequest = new UpdateBookRequest(
                    Id: _editingBookId!.Value,
                    Isbn: BookIsbn,
                    Title: BookTitle,
                    Author: BookAuthor,
                    CategoryId: SelectedBookCategory.Id,
                    UnitPrice: unitPrice,
                    LowStockThreshold: lowStockThreshold,
                    IsActive: BookIsActive,
                    Publisher: BookPublisher);

                var updateResult = await _bookService.UpdateBookAsync(_currentSession, updateRequest);
                if (!updateResult.Succeeded || updateResult.Data is null)
                {
                    ErrorMessage = updateResult.ErrorMessage ?? "Không thể cập nhật thông tin sách.";
                    return;
                }

                StatusMessage = $"Đã cập nhật sách '{updateResult.Data.Title}' (ISBN: {updateResult.Data.Isbn}). Tồn kho hiện tại được giữ nguyên: {updateResult.Data.StockQuantity}.";
                savedSuccessfully = true;
            }
            else
            {
                if (!int.TryParse(BookInitialStockText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var initialStock))
                {
                    ErrorMessage = "Tồn kho ban đầu phải là số nguyên.";
                    return;
                }

                var createRequest = new CreateBookRequest(
                    Isbn: BookIsbn,
                    Title: BookTitle,
                    Author: BookAuthor,
                    CategoryId: SelectedBookCategory.Id,
                    UnitPrice: unitPrice,
                    InitialStock: initialStock,
                    LowStockThreshold: lowStockThreshold,
                    Publisher: BookPublisher);

                var createResult = await _bookService.CreateBookAsync(_currentSession, createRequest);
                if (!createResult.Succeeded || createResult.Data is null)
                {
                    ErrorMessage = createResult.ErrorMessage ?? "Không thể thêm sách mới.";
                    return;
                }

                StatusMessage = $"Đã thêm sách '{createResult.Data.Title}' (ISBN: {createResult.Data.Isbn}) thành công.";
                savedSuccessfully = true;
            }
        }
        finally
        {
            IsBusy = false;
        }

        if (savedSuccessfully)
        {
            ResetBookForm();
            await SearchBooksAsync();
            if (CatalogChangedAsync is not null)
            {
                await CatalogChangedAsync.Invoke();
            }
        }
    }

    private void BeginEditBook(BookDto? book)
    {
        if (!IsAdmin || book is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;

        _editingBookId = book.Id;
        OnPropertyChanged(nameof(IsEditingBook));
        OnPropertyChanged(nameof(CanEditInitialStock));
        OnPropertyChanged(nameof(BookFormTitle));
        OnPropertyChanged(nameof(BookSaveButtonText));

        BookIsbn = book.Isbn;
        BookTitle = book.Title;
        BookAuthor = book.Author;
        BookPublisher = book.Publisher ?? string.Empty;
        BookUnitPriceText = book.UnitPrice.ToString("0.##", CultureInfo.InvariantCulture);
        BookInitialStockText = book.StockQuantity.ToString(CultureInfo.InvariantCulture);
        BookLowStockThresholdText = book.LowStockThreshold.ToString(CultureInfo.InvariantCulture);
        BookIsActive = book.IsActive;

        RebuildBookFormCategories(book.CategoryId);
    }

    private void ResetBookForm()
    {
        _editingBookId = null;
        OnPropertyChanged(nameof(IsEditingBook));
        OnPropertyChanged(nameof(CanEditInitialStock));
        OnPropertyChanged(nameof(BookFormTitle));
        OnPropertyChanged(nameof(BookSaveButtonText));

        BookIsbn = string.Empty;
        BookTitle = string.Empty;
        BookAuthor = string.Empty;
        BookPublisher = string.Empty;
        BookUnitPriceText = string.Empty;
        BookInitialStockText = "0";
        BookLowStockThresholdText = "5";
        BookIsActive = true;

        RebuildBookFormCategories(null);
    }

    private async Task ToggleBookActiveAsync(BookDto? book)
    {
        if (!IsAdmin || book is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;

        try
        {
            var nextActiveState = !book.IsActive;
            var result = await _bookService.SetBookActiveAsync(_currentSession, book.Id, nextActiveState);
            if (!result.Succeeded)
            {
                ErrorMessage = result.ErrorMessage ?? "Không thể cập nhật trạng thái kinh doanh sách.";
                return;
            }

            StatusMessage = nextActiveState
                ? $"Đã mở bán lại sách '{book.Title}'."
                : $"Đã ngừng kinh doanh sách '{book.Title}'.";
        }
        finally
        {
            IsBusy = false;
        }

        await SearchBooksAsync();
        if (CatalogChangedAsync is not null)
        {
            await CatalogChangedAsync.Invoke();
        }
    }

    private async Task SaveCategoryAsync()
    {
        if (!IsAdmin)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;
        var savedSuccessfully = false;

        try
        {
            if (IsEditingCategory)
            {
                var request = new UpdateCategoryRequest(
                    Id: _editingCategoryId!.Value,
                    Name: CategoryName,
                    Description: CategoryDescription,
                    IsActive: CategoryIsActive);

                var result = await _categoryService.UpdateCategoryAsync(_currentSession, request);
                if (!result.Succeeded || result.Data is null)
                {
                    ErrorMessage = result.ErrorMessage ?? "Không thể cập nhật thể loại.";
                    return;
                }

                StatusMessage = $"Đã cập nhật thể loại '{result.Data.Name}' thành công.";
                savedSuccessfully = true;
            }
            else
            {
                var request = new CreateCategoryRequest(CategoryName, CategoryDescription);
                var result = await _categoryService.CreateCategoryAsync(_currentSession, request);
                if (!result.Succeeded || result.Data is null)
                {
                    ErrorMessage = result.ErrorMessage ?? "Không thể tạo thể loại mới.";
                    return;
                }

                StatusMessage = $"Đã thêm thể loại '{result.Data.Name}' thành công.";
                savedSuccessfully = true;
            }
        }
        finally
        {
            IsBusy = false;
        }

        if (savedSuccessfully)
        {
            ResetCategoryForm();
            await ReloadAllAsync();
        }
    }

    private void BeginEditCategory(CategoryDto? category)
    {
        if (!IsAdmin || category is null)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;

        _editingCategoryId = category.Id;
        OnPropertyChanged(nameof(IsEditingCategory));
        OnPropertyChanged(nameof(CategoryFormTitle));
        OnPropertyChanged(nameof(CategorySaveButtonText));

        CategoryName = category.Name;
        CategoryDescription = category.Description ?? string.Empty;
        CategoryIsActive = category.IsActive;
    }

    private void ResetCategoryForm()
    {
        _editingCategoryId = null;
        OnPropertyChanged(nameof(IsEditingCategory));
        OnPropertyChanged(nameof(CategoryFormTitle));
        OnPropertyChanged(nameof(CategorySaveButtonText));

        CategoryName = string.Empty;
        CategoryDescription = string.Empty;
        CategoryIsActive = true;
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
