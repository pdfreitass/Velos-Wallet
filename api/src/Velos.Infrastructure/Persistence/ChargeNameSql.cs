namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Spec 027, RN8: o que sai da descrição só para comparar (expressões regulares do Postgres, sobre o texto já
/// em minúsculas). Fixas de propósito: uma expressão montada por linha é recompilada a cada uma (L78).
/// </summary>
internal static class ChargeNameSql
{
    /// <summary>Data com ano, hora e código de 6 dígitos ou mais: nunca são parcela.</summary>
    public const string Noise =
        @"(?<![0-9/])\d{2}/\d{2}/(?:\d{4}|\d{2})(?![0-9/])" // 03/10/2026, 03/10/26
        + @"|(?<![0-9:])(?:[01]?\d|2[0-3])[:h][0-5]\d(?::[0-5]\d)?(?![0-9:])" // 14:22, 14h22:05
        + @"|(?<![a-z0-9])[a-z]?\d{6,}[a-z0-9]*|\d{6,}";

    /// <summary>"dd/mm" solto: pode ser a data ou a parcela.</summary>
    public const string DayMonth = @"(?<![0-9/])\d{2}/\d{2}(?![0-9/])";

    /// <summary>O que separa uma palavra da outra: tudo o que não é letra.</summary>
    public const string NotLetters = "[^a-zà-ÿ]+";

    /// <summary>Sobrou um nome: pelo menos duas letras fora das <see cref="BankWords"/>.</summary>
    public const int MinNameLetters = 2;

    /// <summary>
    /// Palavras de banco: sozinhas não são o nome de ninguém. Comparadas uma a uma, e não numa expressão só:
    /// com 70 alternativas, um texto feito de propósito levava a consulta a 50 s (L78).
    /// </summary>
    public static readonly string[] BankWords =
    [
        // O movimento.
        "compra", "compras", "cartao", "cartão", "debito", "débito", "credito", "crédito", "deb", "cred", "pix", "ted", "doc", "tef",
        "transf", "transferencia", "transferência", "pagamento", "pagto", "pgto", "pag", "boleto", "titulo", "título", "tit",
        "cobranca", "cobrança", "saque", "fatura", "lancamento", "lançamento", "operacao", "operação", "transacao", "transação",
        "parc", "parcela", "parcelado", "parcelada", "vista", "avista",
        // O estado dele.
        "enviado", "enviada", "recebido", "recebida", "pago", "paga", "efetuado", "efetuada", "realizado", "realizada",
        "aprovado", "aprovada", "agendado", "agendada", "autorizado", "autorizada", "autorizacao", "autorização",
        "automatico", "automático", "automatica", "automática", "autom", "aut",
        // Meio e identificação.
        "qr", "qrs", "qrcode", "code", "estatico", "estático", "dinamico", "dinâmico", "chave", "eletronico", "eletrônico",
        "eletronica", "eletrônica", "internet", "online", "visa", "electron", "master", "mastercard", "maestro", "elo",
        "banco", "bco", "bancario", "bancário", "bancaria", "bancária", "conta", "ag", "agencia", "agência", "mc",
        "codigo", "código", "cod", "nr", "num", "numero", "número", "ref", "id", "nsu", "cpf", "cnpj", "data", "dia", "hora",
        // As que ligam.
        "de", "do", "da", "dos", "das", "em", "no", "na", "nos", "nas", "para", "por", "pelo", "pela", "com", "via", "ao", "as", "às",
    ];
}
