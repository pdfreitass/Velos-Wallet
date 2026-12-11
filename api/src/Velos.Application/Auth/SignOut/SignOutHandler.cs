using Velos.Application.Abstractions;

namespace Velos.Application.Auth.SignOut;

/// <summary>
/// RN12: "Sair" revoga a sessão no Supabase, não só apaga cookies. É melhor esforço:
/// mesmo que a revogação falhe ou não haja token, a API apaga os cookies.
/// </summary>
/// <remarks>
/// Spec 021 (achado VW-05): o cookie do access token vence junto com ele (1 hora), mas o refresh
/// token vale 30 dias. Quem saía depois de uma hora parado chegava SEM access token, nada era
/// revogado e o refresh token seguia vivo no Supabase — uma cópia dele continuaria entrando. Agora,
/// sem access token válido, o refresh token é trocado por um novo par só para encerrar a sessão.
/// </remarks>
public sealed class SignOutHandler(IIdentityProvider identity)
{
    public async Task HandleAsync(string? accessToken, string? refreshToken, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(accessToken) && await identity.SignOutAsync(accessToken, cancellationToken))
        {
            return;
        }

        if (string.IsNullOrEmpty(refreshToken))
        {
            return;
        }

        var refreshed = await identity.RefreshAsync(refreshToken, cancellationToken);
        if (refreshed.IsSuccess)
        {
            await identity.SignOutAsync(refreshed.Value.AccessToken, cancellationToken);
        }
    }
}
