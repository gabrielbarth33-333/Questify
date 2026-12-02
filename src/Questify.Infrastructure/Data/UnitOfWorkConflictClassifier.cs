using Npgsql;

namespace Questify.Infrastructure.Data;

public static class UnitOfWorkConflictClassifier
{
    public static bool IsOccurrenceUniqueViolation(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgresException)
            {
                return postgresException.SqlState == PostgresErrorCodes.UniqueViolation
                    && postgresException.ConstraintName
                        == "ix_activity_completions_activity_id_user_id_occurrence_date";
            }
        }

        return false;
    }
}
