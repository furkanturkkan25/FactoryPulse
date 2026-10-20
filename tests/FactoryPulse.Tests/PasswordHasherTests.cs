using FactoryPulse.Infrastructure.Auth;

namespace FactoryPulse.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_ThenVerify_Succeeds()
    {
        var hash = PasswordHasher.Hash("operator123");

        Assert.True(PasswordHasher.Verify("operator123", hash));
    }

    [Fact]
    public void WrongPassword_Fails()
    {
        var hash = PasswordHasher.Hash("operator123");

        Assert.False(PasswordHasher.Verify("yanlis-sifre", hash));
    }

    [Fact]
    public void SamePassword_TwoHashesDiffer()
    {
        // Random salt per hash — identical passwords must not produce identical hashes.
        Assert.NotEqual(PasswordHasher.Hash("admin123"), PasswordHasher.Hash("admin123"));
    }

    [Fact]
    public void MalformedStoredHash_Fails()
    {
        Assert.False(PasswordHasher.Verify("admin123", "not-a-hash"));
    }
}
