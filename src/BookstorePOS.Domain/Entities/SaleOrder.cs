using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Domain.Entities;

public class SaleOrder
{
    public int Id { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public int StaffId { get; set; }
    public StaffAccount? Staff { get; set; }
    public string? CustomerName { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal ChangeAmount { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<SaleOrderItem> Items { get; set; } = new List<SaleOrderItem>();
}
