using System;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Architecture.CQRS;

/// <summary>
/// Estado acumulado DURANTE um comando que precisa ser descartado quando a transação dele é
/// desfeita e o comando vai rodar de novo — change tracker do EF, caches de "ainda não commitado".
/// Sem isso, a segunda tentativa reenvia exatamente o que acabou de falhar.
/// </summary>
public interface IScopedStateReset
{
    void ResetScopedState();
}

/// <summary>
/// Identifica violação de índice/constraint ÚNICO (Postgres 23505) em qualquer ponto da cadeia
/// de exceções — o EF embrulha a <c>PostgresException</c> numa <c>DbUpdateException</c>.
/// </summary>
public static class UniqueViolation
{
    public const string PostgresUniqueViolation = "23505";

    public static bool Matches(Exception? exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            if (current is Npgsql.PostgresException { SqlState: PostgresUniqueViolation }) return true;
        }
        return false;
    }
}
