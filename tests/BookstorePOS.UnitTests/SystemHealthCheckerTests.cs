using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts;

namespace BookstorePOS.UnitTests;

public sealed class SystemHealthCheckerTests
{
    private readonly ISystemHealthChecker _checker = new SystemHealthChecker();

    [Fact]
    public void Check_ValidStoreName_ReturnsHealthyStatus()
    {
        var result = _checker.Check("Nha Sach Minh Khai");

        Assert.True(result.IsHealthy);
        Assert.Equal("Nha Sach Minh Khai", result.StoreName);
        Assert.Equal("Bookstore POS ready", result.Message);
    }

    [Fact]
    public void Check_StoreNameWithLeadingAndTrailingWhitespace_ReturnsTrimmedStoreName()
    {
        var result = _checker.Check("  POS Quay 1  ");

        Assert.True(result.IsHealthy);
        Assert.Equal("POS Quay 1", result.StoreName);
        Assert.Equal("Bookstore POS ready", result.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Check_NullOrWhitespaceStoreName_ThrowsArgumentException(string? invalidStoreName)
    {
        var ex = Assert.Throws<ArgumentException>(() => _checker.Check(invalidStoreName!));

        Assert.Equal("storeName", ex.ParamName);
    }
}
