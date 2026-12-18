namespace BookstorePOS.Domain.Entities;

public class StockReceiptItem
{
    public int Id { get; set; }
    public int StockReceiptId { get; set; }
    public StockReceipt? StockReceipt { get; set; }
    public int BookId { get; set; }
    public Book? Book { get; set; }
    public string BookIsbnSnapshot { get; set; } = string.Empty;
    public string BookTitleSnapshot { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }
}
