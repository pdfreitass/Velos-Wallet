using Velos.Application.Common;
using Velos.Domain.AccessKeys;

namespace Velos.Application.AccessKeys;

/// <summary>As chaves da pessoa, das mais novas para as mais antigas, com a situação de agora.</summary>
public sealed class ListAccessKeysHandler(IAccessKeyStore store, TimeProvider time)
{
    public async Task<Result<IReadOnlyList<AccessKeyListItem>>> HandleAsync(CancellationToken cancellationToken)
    {
        var keys = await store.ListAsync(cancellationToken);
        if (!keys.IsSuccess)
        {
            return Result.Failure<IReadOnlyList<AccessKeyListItem>>(keys.Error!);
        }

        var now = time.GetUtcNow();
        return Result.Success<IReadOnlyList<AccessKeyListItem>>(keys.Value
            .Select(key => new AccessKeyListItem(
                key.Id, key.Name, key.LastFour, key.CreatedAt, key.LastUsedAt, key.ExpiresAt, key.RevokedAt,
                AccessKeyRules.StatusAt(now, key.ExpiresAt, key.RevokedAt)))
            .ToList());
    }
}

/// <summary>Revogar vale na request seguinte (RN12): a chave revogada não resolve mais no banco.</summary>
public sealed class RevokeAccessKeyHandler(IAccessKeyStore store)
{
    public async Task<Result<Unit>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var revoked = await store.RevokeAsync(id, cancellationToken);
        if (!revoked.IsSuccess)
        {
            return Result.Failure<Unit>(revoked.Error!);
        }

        return revoked.Value ? Result.Ok() : Result.Failure<Unit>(AccessKeyErrors.NotFound);
    }
}
