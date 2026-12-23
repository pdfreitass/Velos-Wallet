using System.Collections.Frozen;
using System.Text;
using System.Text.RegularExpressions;

namespace Velos.Domain.Transactions;

/// <summary>
/// O nome de quem recebeu, dentro da descrição que o banco escreve (spec 015, RN6). O radar de assinaturas
/// (spec 027, RN8) faz a conta dele em SQL, com a mesma lista de palavras, mas lá a parcela fica.
/// </summary>
public static partial class BankDescription
{
    /// <summary>Sobrou um nome: pelo menos duas letras fora das <see cref="BankWords"/>.</summary>
    public const int MinNameLetters = 2;

    /// <summary>Palavras de banco: sozinhas não são o nome de ninguém.</summary>
    public static readonly FrozenSet<string> BankWords = new[]
    {
        // O movimento.
        "compra", "compras", "cartao", "cartão", "debito", "débito", "credito", "crédito", "deb", "cred", "pix", "ted", "doc", "tef",
        "transf", "transferencia", "transferência", "pagamento", "pagto", "pgto", "pag", "boleto", "titulo", "título", "tit",
        "cobranca", "cobrança", "saque", "fatura", "lancamento", "lançamento", "operacao", "operação", "transacao", "transação",
        "liquidacao", "liquidação", "estorno", "devolucao", "devolução", "parc", "parcela", "parcelado", "parcelada", "vista", "avista",
        // O estado dele.
        "enviado", "enviada", "emitido", "emitida", "rec", "recebido", "recebida", "pago", "paga", "efetuado", "efetuada", "realizado", "realizada",
        "aprovado", "aprovada", "agendado", "agendada", "autorizado", "autorizada", "autorizacao", "autorização",
        "automatico", "automático", "automatica", "automática", "autom", "aut",
        // Meio e identificação.
        "qr", "qrs", "qrcode", "code", "estatico", "estático", "dinamico", "dinâmico", "chave", "eletronico", "eletrônico",
        "eletronica", "eletrônica", "internet", "online", "visa", "electron", "master", "mastercard", "maestro", "elo",
        "banco", "bco", "bancario", "bancário", "bancaria", "bancária", "conta", "contas", "remetente", "destinatario", "destinatário", "ag", "agencia", "agência", "mc",
        "codigo", "código", "cod", "nr", "num", "numero", "número", "ref", "id", "nsu", "cpf", "cnpj", "cp", "data", "dia", "hora",
        // As que ligam.
        "de", "do", "da", "dos", "das", "em", "no", "na", "nos", "nas", "para", "por", "entre", "pelo", "pela", "com", "via", "ao", "as", "às",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Minúsculas, espaços repetidos viram um, pontas sem espaço: a mesma conta do SQL dos stores.</summary>
    public static string Normalize(string? description) =>
        description is null ? "" : string.Join(' ', description.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// A descrição normalizada sem o que o banco muda de uma compra para outra: data, hora, código de 6
    /// dígitos ou mais e número de parcela. <c>null</c> quando só sobram palavras de banco.
    /// </summary>
    public static string? Name(string? description)
    {
        var name = Normalize(Changing().Replace(Normalize(Compose(description)), " "));
        var letters = Words().Matches(name).Where(word => !BankWords.Contains(word.Value)).Sum(word => word.Length);
        return letters >= MinNameLetters ? name : null;
    }

    /// <summary>O acento escrito como letra separada vira a letra acentuada.</summary>
    private static string? Compose(string? text)
    {
        try
        {
            return text?.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Emoji partido ao meio pelo corte em 100 letras: o texto fica como veio.
            return text;
        }
    }

    [GeneratedRegex(
        "(?<![0-9/])[0-9]{1,2}/[0-9]{1,2}(?:/(?:[0-9]{4}|[0-9]{2}))?(?![0-9/])" // 03/10, 3/10/26, PARC 02/10
        + "|(?<![0-9:])(?:[01]?[0-9]|2[0-3])[:h][0-5][0-9](?::[0-5][0-9])?(?![0-9:])" // 14:22, 14h22:05
        + "|(?<![a-z0-9])[0-9]{1,2} de [0-9]{1,2}(?![a-z0-9])" // 3 de 10
        + "|(?<![a-z0-9])[a-z]?[0-9]{6,}[a-z0-9]*|[0-9]{6,}", // códigos
        RegexOptions.CultureInvariant)]
    private static partial Regex Changing();

    [GeneratedRegex(@"\p{L}+", RegexOptions.CultureInvariant)]
    private static partial Regex Words();
}
