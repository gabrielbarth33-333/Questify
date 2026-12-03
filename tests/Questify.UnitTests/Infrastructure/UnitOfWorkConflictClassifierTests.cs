using Microsoft.EntityFrameworkCore;
using Npgsql;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.UnitTests.Infrastructure;

public sealed class UnitOfWorkConflictClassifierTests
{
    [Fact]
    public void IsOccurrenceUniqueViolation_RecognizesOccurrenceIndex()
    {
        var postgresException = new PostgresException(
            "duplicate key",
            "ERROR",
            "ERROR",
            PostgresErrorCodes.UniqueViolation,
            null,
            null,
            0,
            0,
            null,
            null,
            null,
            null,
            null,
            null,
            "ix_activity_completions_activity_id_user_id_occurrence_date",
            null,
            null,
            null);

        var exception = new DbUpdateException("save failed", postgresException);

        Assert.True(UnitOfWorkConflictClassifier.IsOccurrenceUniqueViolation(exception));
    }

    [Fact]
    public void IsOccurrenceUniqueViolation_RejectsOtherUniqueIndexes()
    {
        var postgresException = new PostgresException(
            "duplicate key",
            "ERROR",
            "ERROR",
            PostgresErrorCodes.UniqueViolation,
            null,
            null,
            0,
            0,
            null,
            null,
            null,
            null,
            null,
            null,
            "ix_xp_transactions_source_completion_id",
            null,
            null,
            null);

        var exception = new DbUpdateException("save failed", postgresException);

        Assert.False(UnitOfWorkConflictClassifier.IsOccurrenceUniqueViolation(exception));
    }

    [Fact]
    public void IsPendingGroupInvitationUniqueViolation_RecognizesInvitationIndex()
    {
        var postgresException = new PostgresException(
            "duplicate key",
            "ERROR",
            "ERROR",
            PostgresErrorCodes.UniqueViolation,
            null,
            null,
            0,
            0,
            null,
            null,
            null,
            null,
            null,
            null,
            "ix_group_invitations_group_id_invited_user_id",
            null,
            null,
            null);

        Assert.True(UnitOfWorkConflictClassifier.IsPendingGroupInvitationUniqueViolation(
            new DbUpdateException("save failed", postgresException)));
    }
}
