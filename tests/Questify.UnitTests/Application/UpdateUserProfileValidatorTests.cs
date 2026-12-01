using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class UpdateUserProfileValidatorTests
{
    [Fact]
    public void ValidateAndNormalize_TrimsEditableFields()
    {
        var result = UpdateUserProfileValidator.ValidateAndNormalize(
            new UpdateUserProfileCommand("  Ana Silva  ", " America/Sao_Paulo "));

        Assert.Equal("Ana Silva", result.DisplayName);
        Assert.Equal("America/Sao_Paulo", result.TimeZoneId);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void ValidateAndNormalize_RejectsInvalidDisplayName(string displayName)
    {
        var exception = Assert.Throws<ValidationException>(() => UpdateUserProfileValidator.ValidateAndNormalize(
            new UpdateUserProfileCommand(displayName, "America/Sao_Paulo")));

        Assert.Equal("validation_error", exception.Code);
        Assert.Equal("Nome de exibição deve ter entre 2 e 60 caracteres.", exception.Message);
    }

    [Fact]
    public void ValidateAndNormalize_RejectsEmptyTimeZone()
    {
        var exception = Assert.Throws<ValidationException>(() => UpdateUserProfileValidator.ValidateAndNormalize(
            new UpdateUserProfileCommand("Ana Silva", "   ")));

        Assert.Equal("validation_error", exception.Code);
        Assert.Equal("Time zone inválido.", exception.Message);
    }

    [Fact]
    public void ValidateAndNormalize_AcceptsIanaTimeZone()
    {
        var result = UpdateUserProfileValidator.ValidateAndNormalize(
            new UpdateUserProfileCommand("Ana Silva", "Europe/London"));

        Assert.Equal("Europe/London", result.TimeZoneId);
    }

    [Fact]
    public void ValidateAndNormalize_RejectsUnknownTimeZone()
    {
        var exception = Assert.Throws<ValidationException>(() => UpdateUserProfileValidator.ValidateAndNormalize(
            new UpdateUserProfileCommand("Ana Silva", "Invalid/Timezone")));

        Assert.Equal("validation_error", exception.Code);
        Assert.Equal("Time zone inválido.", exception.Message);
    }
}