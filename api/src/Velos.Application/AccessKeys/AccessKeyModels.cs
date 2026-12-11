using Velos.Application.Common;
using Velos.Domain.AccessKeys;

namespace Velos.Application.AccessKeys;

/// <summary>Uma chave como o banco a guarda, sem o hash (spec 022, RN2).</summary>
public sealed record AccessKeySummary(
    Guid Id,
    string Name,
    string LastFour,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt);

/// <summary>Uma linha da lista da tela, com a situação já calculada.</summary>
public sealed record AccessKeyListItem(
    Guid Id,
    string Name,
    string LastFour,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt,
    AccessKeyStatus Status);

/// <summary>O que o banco grava ao criar: o hash e o final, nunca a chave em claro (RN1).</summary>
public sealed record NewAccessKey(string Name, byte[] TokenHash, string LastFour, DateTimeOffset ExpiresAt);

/// <summary>A resposta da criação: a ÚNICA vez em que a chave em claro sai da API.</summary>
public sealed record CreatedAccessKey(Guid Id, string Token, string Name, string LastFour, DateTimeOffset ExpiresAt);

/// <summary>O dono de uma chave ativa, para a API montar os mesmos claims do JWT (RN10).</summary>
public sealed record AccessKeyOwner(Guid UserId, string? Email, Guid TokenId);

/// <summary>Chaves da pessoa da sessão: sempre como <c>authenticated</c>, com a RLS valendo.</summary>
public interface IAccessKeyStore
{
    Task<Result<IReadOnlyList<AccessKeySummary>>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Cria pela função do banco, no papel próprio e com a sessão viva (migration 0025).</summary>
    Task<Result<Guid>> CreateAsync(NewAccessKey key, CancellationToken cancellationToken);

    /// <summary>Revoga. Falso só se a chave não existe para esta pessoa; revogar duas vezes não é erro.</summary>
    Task<Result<bool>> RevokeAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Descobre de quem é a chave, ANTES de haver usuário na request.</summary>
public interface IAccessKeyResolver
{
    /// <summary>Nulo quando a chave não existe, foi revogada ou venceu (RN5: o motivo não sai daqui).</summary>
    Task<Result<AccessKeyOwner?>> ResolveAsync(byte[] tokenHash, CancellationToken cancellationToken);
}
