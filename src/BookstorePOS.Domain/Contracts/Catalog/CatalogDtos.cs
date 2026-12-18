namespace BookstorePOS.Domain.Contracts.Catalog;

public sealed record CreateCategoryRequest(string Name, string? Description = null);

public sealed record UpdateCategoryRequest(int Id, string Name, string? Description = null, bool IsActive = true);

public sealed record CategoryDto(int Id, string Name, string? Description, bool IsActive);

public sealed record CreateBookRequest(
    string Isbn,
    string Title,
    string Author,
    int CategoryId,
    decimal UnitPrice,
    int InitialStock,
    int LowStockThreshold = 5,
    string? Publisher = null);

public sealed record UpdateBookRequest(
    int Id,
    string Isbn,
    string Title,
    string Author,
    int CategoryId,
    decimal UnitPrice,
    int LowStockThreshold = 5,
    bool IsActive = true,
    string? Publisher = null);

public sealed record BookSearchFilter(
    string? Keyword = null,
    int? CategoryId = null,
    bool IncludeInactive = false,
    bool LowStockOnly = false);

public sealed record BookDto(
    int Id,
    string Isbn,
    string Title,
    string Author,
    string? Publisher,
    int CategoryId,
    string CategoryName,
    decimal UnitPrice,
    int StockQuantity,
    int LowStockThreshold,
    bool IsLowStock,
    bool IsActive);
