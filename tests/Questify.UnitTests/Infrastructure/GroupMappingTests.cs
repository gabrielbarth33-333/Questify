using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.UnitTests.Infrastructure;

public sealed class GroupMappingTests
{
    [Fact]
    public void Group_model_has_required_columns_and_partial_leader_index()
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Group));

        Assert.NotNull(entity);
        Assert.Equal("groups", entity!.GetTableName());
        Assert.False(entity.FindProperty(nameof(Group.Name))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(Group.Description))!.IsNullable);

        var member = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(GroupMember));
        Assert.NotNull(member);
        Assert.Contains(
            member!.GetIndexes(),
            index => index.Properties.Select(property => property.Name)
                .SequenceEqual(["GroupId", "Role"])
                && index.IsUnique
                && index.GetFilter() == "\"role\" = 'Leader'");
    }

    [Fact]
    public void Invitation_model_has_unique_pending_group_user_index()
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(GroupInvitation));

        Assert.NotNull(entity);
        Assert.Contains(
            entity!.GetIndexes(),
            index => index.Properties.Select(property => property.Name)
                .SequenceEqual(["GroupId", "InvitedUserId"])
                && index.IsUnique
                && index.GetFilter() == "\"status\" = 'Pending'");
    }

    [Fact]
    public void Group_member_and_invitation_models_use_expected_relationships_and_enum_storage()
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var member = model.FindEntityType(typeof(GroupMember));
        var invitation = model.FindEntityType(typeof(GroupInvitation));

        Assert.NotNull(member);
        Assert.NotNull(invitation);
        Assert.Equal(["GroupId", "UserId"], member!.FindPrimaryKey()!.Properties.Select(property => property.Name));
        Assert.Equal("character varying(10)", member.FindProperty(nameof(GroupMember.Role))!.GetColumnType());
        Assert.Equal("character varying(10)", invitation!.FindProperty(nameof(GroupInvitation.Status))!.GetColumnType());
        Assert.All(
            member.GetForeignKeys().Where(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Group)),
            foreignKey => Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior));
        Assert.All(
            member.GetForeignKeys().Where(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(User)),
            foreignKey => Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior));
        Assert.All(
            invitation.GetForeignKeys().Where(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Group)),
            foreignKey => Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior));
        Assert.All(
            invitation.GetForeignKeys().Where(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(User)),
            foreignKey => Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior));
    }

    [Fact]
    public void Activity_model_supports_personal_or_group_scope()
    {
        using var context = CreateContext();
        var activity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Activity));

        Assert.NotNull(activity);
        Assert.True(activity!.FindProperty(nameof(Activity.OwnerUserId))!.IsNullable);
        Assert.True(activity.FindProperty(nameof(Activity.GroupId))!.IsNullable);
        Assert.Contains(
            activity.GetForeignKeys(),
            foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Group)
                && foreignKey.DeleteBehavior == DeleteBehavior.Restrict
                && foreignKey.Properties.Select(property => property.Name)
                    .SequenceEqual([nameof(Activity.GroupId)]));
    }

    private static QuestifyDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<QuestifyDbContext>()
            .UseNpgsql("Host=localhost;Database=questify;Username=questify;Password=test")
            .UseSnakeCaseNamingConvention()
            .Options;

        return new QuestifyDbContext(options);
    }
}
