using BookstorePOS.Application.Security;

namespace BookstorePOS.UnitTests;

public sealed class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void HashPassword_GeneratesSaltedNonPlaintextHashAndVerifiesCorrectPassword()
    {
        const string password = "Admin@123";

        var hash = _hasher.HashPassword(password);

        Assert.False(string.IsNullOrWhiteSpace(hash));
        Assert.DoesNotContain(password, hash, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("PBKDF2$SHA256$", hash, StringComparison.Ordinal);
        Assert.True(_hasher.VerifyPassword(password, hash));
    }

    [Fact]
    public void HashPassword_CalledTwiceWithSamePassword_ProducesDifferentSaltsAndHashes()
    {
        const string password = "SamePassword#2026";

        var firstHash = _hasher.HashPassword(password);
        var secondHash = _hasher.HashPassword(password);

        Assert.NotEqual(firstHash, secondHash);
        Assert.True(_hasher.VerifyPassword(password, firstHash));
        Assert.True(_hasher.VerifyPassword(password, secondHash));
    }

    [Theory]
    [InlineData("admin@123")]
    [InlineData("ADMIN@123")]
    [InlineData(" Admin@123")]
    [InlineData("Admin@123 ")]
    [InlineData("WrongPassword")]
    public void VerifyPassword_WithWrongCaseUntrimmedOrIncorrectPassword_ReturnsFalse(string candidate)
    {
        var hash = _hasher.HashPassword("Admin@123");

        Assert.False(_hasher.VerifyPassword(candidate, hash));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void HashPassword_WithNullOrEmptyPassword_ThrowsArgumentException(string? invalidPassword)
    {
        Assert.Throws<ArgumentException>(() => _hasher.HashPassword(invalidPassword!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-valid-hash")]
    [InlineData("PBKDF2$MD5$100000$AAAA$BBBB")]
    [InlineData("PBKDF2$SHA256$0$AAAA$BBBB")]
    [InlineData("PBKDF2$SHA256$100000$not-base64!$not-base64!")]
    public void VerifyPassword_WithMalformedStoredHash_ReturnsFalseWithoutThrowing(string? malformedHash)
    {
        Assert.False(_hasher.VerifyPassword("Admin@123", malformedHash!));
    }
}
