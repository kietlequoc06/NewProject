namespace BookstorePOS.Domain.Entities;

public class CustomerOrderRecord
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int SaleOrderId { get; set; }
    public SaleOrder? SaleOrder { get; set; }
    public int PointsRedeemed { get; set; }
    public decimal LoyaltyDiscountAmount { get; set; }
    public int PointsEarned { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
