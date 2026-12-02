using Questify.Application.DTOs;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class UpdateActivityUseCaseTests
{
    [Fact]
    public void UpdateActivityCommand_DoesNotExposeXpReward() =>
        Assert.Null(typeof(UpdateActivityCommand).GetProperty("XpReward"));
}
