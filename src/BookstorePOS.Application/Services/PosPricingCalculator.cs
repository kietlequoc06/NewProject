namespace BookstorePOS.Application.Services;

public readonly record struct OrderTotalsCalculation(
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TotalAmount,
    decimal ChangeAmount);

public readonly record struct MemberOrderTotalsCalculation(
    decimal Subtotal,
    decimal PercentDiscountAmount,
    decimal AfterPercentDiscount,
    decimal LoyaltyDiscountAmount,
    decimal TotalDiscountAmount,
    decimal TotalAmount,
    decimal ChangeAmount,
    int PointsEarned);

public static class PosPricingCalculator
{
    public const decimal LoyaltyPointRedemptionValueVnd = 1_000m;
    public const decimal LoyaltyPointEarnThresholdVnd = 10_000m;

    public static decimal CalculateLineTotal(decimal unitPrice, int quantity) =>
        unitPrice * quantity;

    public static decimal CalculateDiscountAmount(decimal subtotal, decimal discountPercent) =>
        Math.Round(subtotal * discountPercent / 100m, 2, MidpointRounding.AwayFromZero);

    public static decimal CalculateLoyaltyDiscountAmount(int pointsToRedeem) =>
        pointsToRedeem * LoyaltyPointRedemptionValueVnd;

    public static int CalculateEarnedPoints(decimal totalAmount) =>
        totalAmount <= 0m ? 0 : (int)Math.Floor(totalAmount / LoyaltyPointEarnThresholdVnd);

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

    public static MemberOrderTotalsCalculation CalculateMemberTotals(
        decimal subtotal,
        decimal discountPercent,
        int pointsToRedeem,
        decimal amountPaid)
    {
        var percentDiscountAmount = CalculateDiscountAmount(subtotal, discountPercent);
        var afterPercentDiscount = subtotal - percentDiscountAmount;
        var loyaltyDiscountAmount = CalculateLoyaltyDiscountAmount(pointsToRedeem);
        var totalDiscountAmount = percentDiscountAmount + loyaltyDiscountAmount;
        var totalAmount = subtotal - totalDiscountAmount;
        var changeAmount = amountPaid - totalAmount;
        var pointsEarned = CalculateEarnedPoints(totalAmount);

        return new MemberOrderTotalsCalculation(
            subtotal,
            percentDiscountAmount,
            afterPercentDiscount,
            loyaltyDiscountAmount,
            totalDiscountAmount,
            totalAmount,
            changeAmount,
            pointsEarned);
    }
}
