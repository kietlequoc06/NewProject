namespace BookstorePOS.Application.Services;

public readonly record struct OrderTotalsCalculation(
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TotalAmount,
    decimal ChangeAmount);

public static class PosPricingCalculator
{
    public static decimal CalculateLineTotal(decimal unitPrice, int quantity) =>
        unitPrice * quantity;

    public static decimal CalculateDiscountAmount(decimal subtotal, decimal discountPercent) =>
        Math.Round(subtotal * discountPercent / 100m, 2, MidpointRounding.AwayFromZero);

    public static OrderTotalsCalculation CalculateTotals(
        decimal subtotal,
        decimal discountPercent,
        decimal amountPaid)
    {
        var discountAmount = CalculateDiscountAmount(subtotal, discountPercent);
        var totalAmount = subtotal - discountAmount;
        var changeAmount = amountPaid - totalAmount;

        return new OrderTotalsCalculation(subtotal, discountAmount, totalAmount, changeAmount);
    }
}
