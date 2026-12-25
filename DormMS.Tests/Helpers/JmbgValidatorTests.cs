using FluentAssertions;

namespace DormMS.Tests.Helpers;

public class JmbgValidatorTests
{
    // Izmišljeni JMBG-ovi sa ispravno izračunatom kontrolnom cifrom.
    private const string ValidBornIn1990 = "0101990710008";
    private const string ValidBornIn2003 = "1506003715005";
    private const string ValidChecksumInvalidDate = "3102990710005"; // 31. februar

    [Theory]
    [InlineData(ValidBornIn1990)]
    [InlineData(ValidBornIn2003)]
    public void IsValid_WithCorrectControlDigit_ReturnsTrue(string jmbg)
    {
        JmbgValidator.IsValid(jmbg).Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("             ")]
    [InlineData("010199071000")]   // 12 cifara
    [InlineData("01019907100088")] // 14 cifara
    [InlineData("01019907100A8")]  // slovo
    public void IsValid_WithWrongFormat_ReturnsFalse(string? jmbg)
    {
        JmbgValidator.IsValid(jmbg!).Should().BeFalse();
    }

    [Fact]
    public void IsValid_WithWrongControlDigit_ReturnsFalse()
    {
        // Ispravna kontrolna cifra je 8
        JmbgValidator.IsValid("0101990710007").Should().BeFalse();
    }

    [Fact]
    public void ExtractBirthDate_WhenYearSuffixIsAtLeast900_ReturnsDateInTwentiethCentury()
    {
        JmbgValidator.ExtractBirthDate(ValidBornIn1990).Should().Be(new DateTime(1990, 1, 1));
    }

    [Fact]
    public void ExtractBirthDate_WhenYearSuffixIsBelow900_ReturnsDateInTwentyFirstCentury()
    {
        JmbgValidator.ExtractBirthDate(ValidBornIn2003).Should().Be(new DateTime(2003, 6, 15));
    }

    [Fact]
    public void ExtractBirthDate_WhenDateDoesNotExist_ReturnsNull()
    {
        // Kontrolna cifra je ispravna, pa null dolazi isključivo zbog datuma
        JmbgValidator.IsValid(ValidChecksumInvalidDate).Should().BeTrue();
        JmbgValidator.ExtractBirthDate(ValidChecksumInvalidDate).Should().BeNull();
    }

    [Fact]
    public void ExtractBirthDate_WhenJmbgIsInvalid_ReturnsNull()
    {
        JmbgValidator.ExtractBirthDate("0101990710007").Should().BeNull();
    }
}
