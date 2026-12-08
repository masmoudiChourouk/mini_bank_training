using MiniBank.Transfers.Domain;
using Xunit;

namespace MiniBank.Transfers.Tests;

public sealed class TransferFeeCalculatorTests
{
    [Fact]
    public void Compute_UsesFixedFeeForSameCurrency()
    {
        Assert.Equal(0.50m, TransferFeeCalculator.Compute(425m, crossCurrency: false));
    }

    [Fact]
    public void Compute_EnforcesMinimumForCrossCurrency()
    {
        Assert.Equal(2.00m, TransferFeeCalculator.Compute(100m, crossCurrency: true));
    }

    [Fact]
    public void Compute_RoundsHalfCentUpForCrossCurrency()
    {
        Assert.Equal(2.13m, TransferFeeCalculator.Compute(425m, crossCurrency: true));
    }
}
