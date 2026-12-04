using Sahyog.Api.Domain;

namespace Sahyog.Api.Tests.Unit;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("9876543210")]
    [InlineData("98765 43210")]
    [InlineData("+91 98765-43210")]
    [InlineData("919876543210")]
    [InlineData("09876543210")]
    public void Normalises_common_formats(string input)
    {
        Assert.True(PhoneNumber.TryNormalize(input, out var n));
        Assert.Equal("+919876543210", n);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("5876543210")] // Indian mobiles start with 6-9
    [InlineData("98765432101")]
    [InlineData("abcdefghij")]
    public void Rejects_invalid(string? input) => Assert.False(PhoneNumber.TryNormalize(input, out _));
}
