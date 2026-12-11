using Velos.Application.Common;
using Velos.Application.Profiles;

namespace Velos.Application.Abstractions;

/// <summary>
/// Os direitos do titular que o próprio app atende (spec 014, LGPD art. 18): corrigir o nome, levar
/// os dados e encerrar a conta. Tudo na sessão do usuário da request (RLS); nada recebe id de fora.
/// </summary>
public interface IMyAccountStore
{
    Task<Result<Unit>> RenameAsync(string name, CancellationToken cancellationToken);

    /// <summary>
    /// Todos os dados do usuário em JSON indentado, montados pelo banco (cada tabela sem o user_id).
    /// <c>null</c> quando há mais de <paramref name="maxTransactions"/> movimentações: o documento
    /// nem é montado.
    /// </summary>
    Task<Result<string?>> ExportJsonAsync(int maxTransactions, CancellationToken cancellationToken);

    /// <summary>
    /// As movimentações com os nomes de conta e categoria, para o CSV. Lê no máximo
    /// <paramref name="maxTransactions"/> + 1 linhas: a linha a mais diz que passou do teto.
    /// </summary>
    Task<Result<IReadOnlyList<ExportedTransaction>>> ExportTransactionsAsync(int maxTransactions, CancellationToken cancellationToken);

    /// <summary><c>public.delete_my_account()</c>: apaga quem chama e tudo o que é dele (migration 0024).</summary>
    Task<Result<Unit>> DeleteAsync(CancellationToken cancellationToken);
}
