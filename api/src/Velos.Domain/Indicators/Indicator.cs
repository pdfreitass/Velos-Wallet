namespace Velos.Domain.Indicators;

/// <summary>Indicadores públicos do mercado (spec 019), da fonte oficial: o SGS do Banco Central.</summary>
public enum IndicatorKind
{
    /// <summary>Meta Selic definida pelo Copom, % a.a.</summary>
    Selic,

    /// <summary>CDI anualizado (base 252), % a.a.</summary>
    Cdi,

    /// <summary>IPCA acumulado em 12 meses, %. A data é o 1.º dia do mês de referência.</summary>
    Ipca12Months,

    /// <summary>Dólar americano, PTAX de venda, R$ por US$.</summary>
    Dollar,
}

/// <summary>Um valor publicado e a data a que se refere.</summary>
public sealed record Indicator(IndicatorKind Kind, decimal Value, DateOnly ReferenceDate);
