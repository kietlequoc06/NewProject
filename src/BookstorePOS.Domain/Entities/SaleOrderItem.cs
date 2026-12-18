namespace BookstorePOS.Domain.Entities;

public class SaleOrderItem
{
    public int Id { get; set; }
    public int SaleOrderId { get; set; }
    public SaleOrder? SaleOrder { get; set; }
    public int BookId { get; set; }
    public Book? Book { get; set; }
    public string BookIsbnSnapshot { get; set; } = string.Empty;
    public string BookTitleSnapshot { get; set; } = string.Empty;
    public decimal UnitPriceSnapshot { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}
