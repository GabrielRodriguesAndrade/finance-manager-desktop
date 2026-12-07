namespace FinanceManager.Application.Invoices;

public static class InstallmentCalculator
{
    public static IReadOnlyList<decimal> Split(decimal totalAmount, int installmentCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(totalAmount, 0m);
        if (decimal.Round(totalAmount, 2, MidpointRounding.ToEven) != totalAmount) throw new ArgumentOutOfRangeException(nameof(totalAmount));
        ArgumentOutOfRangeException.ThrowIfLessThan(installmentCount, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(installmentCount, 120);

        var cents = decimal.ToInt64(totalAmount * 100m);
        var baseCents = cents / installmentCount;
        var remainder = cents % installmentCount;
        var installments = new decimal[installmentCount];
        for (var index = 0; index < installmentCount; index++) installments[index] = (baseCents + (index < remainder ? 1 : 0)) / 100m;
        return installments;
    }
}
