using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Velos.Infrastructure.Indicators;

/// <summary>Um ponto de uma série do SGS, como vem na API: <c>{"data":"10/12/2026","valor":"5.7344"}</c>.</summary>
internal sealed record SgsRow(string? Data, string? Valor);

/// <summary>Um valor lido e validado.</summary>
internal readonly record struct SgsPoint(DateOnly Date, decimal Value);

/// <summary>
/// A API de séries temporais (SGS) do Banco Central, grátis e sem chave (ADR 0026). Sempre com filtro de
/// datas: desde 2025 o BCB exige filtros nas séries diárias, e sem filtro a série 432 (meta Selic) devolve
/// uma data futura (o valor repetido até à próxima reunião do Copom). Falhas (rede, timeout, status,
/// JSON inválido ou conteúdo que não é JSON) viram <c>null</c> e um log com a série, nunca uma exceção.
/// </summary>
internal sealed partial class BcbSgsClient(HttpClient http, ILogger<BcbSgsClient> logger)
{
    public const string BaseAddress = "https://api.bcb.gov.br/";

    private const string DateFormat = "dd/MM/yyyy";

    /// <summary>O último valor da série com data até <paramref name="today"/>, ou <c>null</c>.</summary>
    public async Task<SgsPoint?> LatestAsync(int series, DateOnly from, DateOnly today, CancellationToken cancellationToken)
    {
        var path = string.Create(CultureInfo.InvariantCulture,
            $"dados/serie/bcdata.sgs.{series}/dados?formato=json&dataInicial={from.ToString(DateFormat, CultureInfo.InvariantCulture)}&dataFinal={today.ToString(DateFormat, CultureInfo.InvariantCulture)}");
        try
        {
            using var response = await http.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogStatus(logger, series, (int)response.StatusCode);
                return null;
            }

            var rows = await response.Content.ReadFromJsonAsync<SgsRow[]>(cancellationToken);
            var point = Latest(rows, today);
            if (point is null) LogEmpty(logger, series);
            return point;
        }
        catch (HttpRequestException exception)
        {
            LogFailed(logger, series, exception.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, series, "tempo esgotado");
        }
        catch (JsonException exception)
        {
            LogFailed(logger, series, exception.Message);
        }
        catch (NotSupportedException exception)
        {
            // 200 com HTML (página de manutenção ou WAF): o tipo do conteúdo não é JSON.
            LogFailed(logger, series, exception.Message);
        }

        return null;
    }

    /// <summary>
    /// O ponto mais recente com data até hoje. Linhas que não se leem são ignoradas: o valor usa ponto
    /// decimal e nunca separador de milhar (uma vírgula torna a linha inválida, em vez de 5,73 virar 573).
    /// </summary>
    internal static SgsPoint? Latest(IEnumerable<SgsRow>? rows, DateOnly today)
    {
        SgsPoint? best = null;
        foreach (var row in rows ?? [])
        {
            if (!DateOnly.TryParseExact(row.Data, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                || !decimal.TryParse(row.Valor, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out var value)
                || date > today)
            {
                continue;
            }

            if (best is null || date > best.Value.Date) best = new SgsPoint(date, value);
        }

        return best;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Banco Central: série {Series} respondeu {Status}")]
    private static partial void LogStatus(ILogger logger, int series, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Banco Central: série {Series} sem valor no período")]
    private static partial void LogEmpty(ILogger logger, int series);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Banco Central: série {Series} falhou: {Reason}")]
    private static partial void LogFailed(ILogger logger, int series, string reason);
}
