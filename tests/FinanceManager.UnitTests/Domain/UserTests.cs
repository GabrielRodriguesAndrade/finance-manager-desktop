using System;
using FinanceManager.Domain.Entities;

namespace FinanceManager.UnitTests.Domain;

public sealed class UserTests
{
    [Fact]
    public void Constructor_NormalizesEmailForUniqueLookup()
    {
        var user = new User("  Alice@Example.com  ", "hashed-password", DateTimeOffset.UnixEpoch);

        Assert.Equal("Alice@Example.com", user.Email);
        Assert.Equal("ALICE@EXAMPLE.COM", user.NormalizedEmail);
        Assert.True(user.IsActive);
    }

    [Fact]
    public void Constructor_RejectsEmptyPasswordHash()
    {
        Assert.Throws<ArgumentException>(() =>
            new User("alice@example.com", " ", DateTimeOffset.UnixEpoch));
    }
}
