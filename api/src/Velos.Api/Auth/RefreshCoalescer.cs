using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Velos.Application.Auth;
using Velos.Application.Common;

namespace Velos.Api.Auth;

/// <summary>
/// Uma renovação só por refresh token, mesmo com várias requests ao mesmo tempo (spec 021, achado
/// VW-22). O painel abre várias chamadas em paralelo; com o token vencido, cada uma renovaria com
/// o MESMO refresh token. O GoTrue tolera esse reuso só por alguns segundos e, fora disso, trata
/// como roubo e derruba a sessão inteira — a pessoa seria deslogada do nada.
///
/// Aqui a primeira request faz a chamada e as outras, dentro de <see cref="Window"/>, esperam e
/// recebem o MESMO resultado. A chave é o hash do token: o token em si não fica guardado.
/// </summary>
internal sealed class RefreshCoalescer(TimeProvider time)
{
    /// <summary>Folga para as chamadas paralelas de uma mesma tela, e não mais que isso.</summary>
    internal static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public async Task<Result<AuthSession>> RefreshAsync(
        string refreshToken, Func<Task<Result<AuthSession>>> refresh)
    {
        ArgumentException.ThrowIfNullOrEmpty(refreshToken);
        ArgumentNullException.ThrowIfNull(refresh);

        var now = time.GetUtcNow();
        RemoveExpired(now);

        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
        var entry = _entries.AddOrUpdate(
            key,
            _ => new Entry(now + Window, new Lazy<Task<Result<AuthSession>>>(refresh)),
            (_, existing) => existing.ExpiresAt > now
                ? existing
                : new Entry(now + Window, new Lazy<Task<Result<AuthSession>>>(refresh)));

        // Falha não fica guardada: Supabase fora do ar por um instante não pode impedir a próxima
        // request de tentar de novo. Só sai a entrada desta tentativa, nunca uma mais nova.
        Result<AuthSession> result;
        try
        {
            result = await entry.Refresh.Value;
        }
        catch
        {
            _entries.TryRemove(new KeyValuePair<string, Entry>(key, entry));
            throw;
        }

        if (!result.IsSuccess)
        {
            _entries.TryRemove(new KeyValuePair<string, Entry>(key, entry));
        }

        return result;
    }

    private void RemoveExpired(DateTimeOffset now)
    {
        foreach (var pair in _entries)
        {
            if (pair.Value.ExpiresAt <= now)
            {
                _entries.TryRemove(pair);
            }
        }
    }

    private sealed record Entry(DateTimeOffset ExpiresAt, Lazy<Task<Result<AuthSession>>> Refresh);
}
