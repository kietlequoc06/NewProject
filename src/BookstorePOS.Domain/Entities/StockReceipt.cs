namespace BookstorePOS.Domain.Entities;

public class StockReceipt
{
    public int Id { get; set; }
    public string ReceiptCode { get; set; } = string.Empty;
    public int StaffId { get; set; }
    public StaffAccount? Staff { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public decimal TotalCost { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<StockReceiptItem> Items { get; set; } = new List<StockReceiptItem>();
}
