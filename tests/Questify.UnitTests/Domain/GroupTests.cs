using Questify.Domain.Entities;
using Questify.Domain.Exceptions;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class GroupTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_NormalizesValuesAndStartsActive()
    {
        var group = Group.Create(" Estudos ", " Plano semanal ", "America/Sao_Paulo", FixedNow);

        Assert.NotEqual(Guid.Empty, group.Id);
        Assert.Equal("Estudos", group.Name);
        Assert.Equal("Plano semanal", group.Description);
        Assert.Equal("America/Sao_Paulo", group.TimeZoneId);
        Assert.Null(group.ArchivedAt);
        Assert.Equal(FixedNow.UtcDateTime, group.CreatedAt);
        Assert.Equal(FixedNow.UtcDateTime, group.UpdatedAt);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Create_RejectsNameOutsideRange(string name)
    {
        Assert.Throws<ArgumentException>(() => Group.Create(name, null, "UTC", FixedNow));
    }

    [Fact]
    public void Create_RejectsDescriptionOverMaximum()
    {
        Assert.Throws<ArgumentException>(() =>
            Group.Create("Estudos", new string('a', 501), "UTC", FixedNow));
    }

    [Fact]
    public void Create_RejectsInvalidTimeZone()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            Group.Create("Estudos", null, "Invalid/Timezone", FixedNow));

        Assert.Equal("timeZoneId", exception.ParamName);
    }

    [Fact]
    public void Update_UpdatesValuesAndTimestamp()
    {
        var group = Group.Create("Estudos", null, "UTC", FixedNow);
        var later = FixedNow.AddHours(2);

        group.Update("  Novo nome  ", "  Descrição  ", "America/New_York", later);

        Assert.Equal("Novo nome", group.Name);
        Assert.Equal("Descrição", group.Description);
        Assert.Equal("America/New_York", group.TimeZoneId);
        Assert.Equal(FixedNow.UtcDateTime, group.CreatedAt);
        Assert.Equal(later.UtcDateTime, group.UpdatedAt);
    }

    [Fact]
    public void ArchivedGroup_CannotBeUpdated()
    {
        var group = Group.Create("Estudos", null, "UTC", FixedNow);
        group.Archive(FixedNow.AddHours(1));

        var exception = Assert.Throws<DomainException>(() =>
            group.Update("Novo nome", null, "UTC", FixedNow.AddHours(2)));

        Assert.Equal("group_archived", exception.Code);
    }

    [Fact]
    public void Archive_IsIdempotent()
    {
        var archivedAt = FixedNow.AddHours(1);
        var group = Group.Create("Estudos", null, "UTC", FixedNow);

        group.Archive(archivedAt);
        group.Archive(archivedAt.AddHours(1));

        Assert.Equal(archivedAt.UtcDateTime, group.ArchivedAt);
        Assert.Equal(archivedAt.UtcDateTime, group.UpdatedAt);
    }
}
