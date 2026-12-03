using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Questify.Infrastructure.Data;

[SuppressMessage("Major Code Smell", "S138:Methods should not be too long",
    Justification = "The transaction boundary keeps rollback and explicit conflict classification together.")]
public sealed class UnitOfWork(QuestifyDbContext dbContext) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await action(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await RollbackAndClearAsync(transaction, cancellationToken);
            throw new ConflictException(
                "concurrency_conflict",
                "A atividade foi alterada por outra operação.");
        }
        catch (DbUpdateException exception) when (
            UnitOfWorkConflictClassifier.IsPendingGroupInvitationUniqueViolation(exception))
        {
            await RollbackAndClearAsync(transaction, cancellationToken);
            throw new ConflictException(
                "invitation_already_pending",
                "Já existe um convite pendente para este usuário.");
        }
        catch (DbUpdateException exception) when (
            UnitOfWorkConflictClassifier.IsGroupMemberUniqueViolation(exception))
        {
            await RollbackAndClearAsync(transaction, cancellationToken);
            throw new ConflictException(
                "already_member",
                "O usuário já participa do grupo.");
        }
        catch (DbUpdateException exception) when (
            UnitOfWorkConflictClassifier.IsOccurrenceUniqueViolation(exception))
        {
            await RollbackAndClearAsync(transaction, cancellationToken);
            throw new ConflictException(
                "occurrence_already_completed",
                "A ocorrência já foi concluída.");
        }
        catch
        {
            await RollbackAndClearAsync(transaction, cancellationToken);
            throw;
        }
    }

    private async Task RollbackAndClearAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        try
        {
            await transaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            dbContext.ChangeTracker.Clear();
        }
    }

}
