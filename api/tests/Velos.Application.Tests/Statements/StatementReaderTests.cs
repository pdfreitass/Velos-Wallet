using System.Text;
using Velos.Application.Statements;

namespace Velos.Application.Tests.Statements;

/// <summary>Spec 015, RN1 e RN2: ler OFX e CSV por código, com os valores exatamente como no arquivo.</summary>
public class StatementReaderTests
{
    static StatementReaderTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    // OFX 1.x (SGML): o que os bancos brasileiros exportam. Tags de valor sem fecho, charset 1252.
    private const string OfxSgml = """
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        SECURITY:NONE
        ENCODING:USASCII
        CHARSET:1252
        COMPRESSION:NONE
        OLDFILEUID:NONE
        NEWFILEUID:NONE

        <OFX>
        <BANKMSGSRSV1><STMTTRNRS><STMTRS>
        <CURDEF>BRL
        <BANKTRANLIST>
        <DTSTART>20261101
        <DTEND>20261130
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261103120000[-3:BRT]
        <TRNAMT>-45.90
        <FITID>2026110301
        <MEMO>Padaria São João
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20261105
        <TRNAMT>3500.00
        <FITID>2026110502
        <NAME>SALARIO EMPRESA
        </STMTTRN>
        </BANKTRANLIST>
        </STMTRS></STMTTRNRS></BANKMSGSRSV1>
        </OFX>
        """;

    private static byte[] Win1252(string text) => Encoding.GetEncoding(1252).GetBytes(text);

    private static StatementRead ReadOk(byte[] content, bool positiveIsExpense = false)
    {
        var result = StatementReader.Read(content, positiveIsExpense);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value;
    }

    [Fact]
    public void Ofx_sgml_em_1252_le_data_valor_descricao_e_fitid()
    {
        var read = ReadOk(Win1252(OfxSgml));

        Assert.Equal(StatementFormat.Ofx, read.Format);
        Assert.Collection(read.Lines,
            line =>
            {
                Assert.Equal(new DateOnly(2026, 11, 3), line.Date);
                Assert.Equal(-4590, line.AmountCents);
                Assert.Equal("Padaria São João", line.Description);
                Assert.Equal("ofx:2026110301", line.ImportId);
            },
            line =>
            {
                Assert.Equal(new DateOnly(2026, 11, 5), line.Date);
                Assert.Equal(350000, line.AmountCents);
                Assert.Equal("SALARIO EMPRESA", line.Description);
            });
    }

    [Fact]
    public void Ofx_xml_versao_2_tambem_e_lido()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <?OFX OFXHEADER="200" VERSION="220"?>
            <OFX><CREDITCARDMSGSRSV1><CCSTMTTRNRS><CCSTMTRS><BANKTRANLIST>
            <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20261110</DTPOSTED><TRNAMT>-1234,56</TRNAMT>
            <FITID>abc-1</FITID><NAME>Mercado</NAME><MEMO>Compra no cartão</MEMO></STMTTRN>
            </BANKTRANLIST></CCSTMTRS></CCSTMTTRNRS></CREDITCARDMSGSRSV1></OFX>
            """;

        var line = Assert.Single(ReadOk(Encoding.UTF8.GetBytes(xml)).Lines);

        Assert.Equal(-123456, line.AmountCents);
        Assert.Equal("Compra no cartão", line.Description);
        Assert.Equal("ofx:abc-1", line.ImportId);
    }

    [Fact]
    public void Csv_com_ponto_e_virgula_decimal_com_virgula_e_aspas()
    {
        const string csv = """
            Data;Descrição;Valor
            03/11/2026;"Padaria; centro";-45,90
            05/11/2026;Salário;"3.500,00"
            """;

        var read = ReadOk(Win1252(csv));

        Assert.Equal(StatementFormat.Csv, read.Format);
        Assert.Collection(read.Lines,
            line =>
            {
                Assert.Equal(new DateOnly(2026, 11, 3), line.Date);
                Assert.Equal(-4590, line.AmountCents);
                Assert.Equal("Padaria; centro", line.Description);
                Assert.StartsWith("csv:", line.ImportId);
            },
            line => Assert.Equal(350000, line.AmountCents));
    }

    [Fact]
    public void Csv_com_virgula_data_iso_e_nomes_em_ingles()
    {
        const string csv = "date,title,amount\n2026-11-10,Uber *Trip,23.40\n";

        var line = Assert.Single(ReadOk(Encoding.UTF8.GetBytes(csv), positiveIsExpense: true).Lines);

        Assert.Equal(new DateOnly(2026, 11, 10), line.Date);
        Assert.Equal("Uber *Trip", line.Description);
        Assert.Equal(-2340, line.AmountCents); // fatura: positivo é gasto (RN2)
    }

    [Fact]
    public void Csv_com_duas_linhas_iguais_gera_ids_diferentes_e_estaveis()
    {
        const string csv = "Data,Valor,Descrição\n01/11/2026,-10.00,Café\n01/11/2026,-10.00,Café\n";
        var bytes = Encoding.UTF8.GetBytes(csv);

        var first = ReadOk(bytes).Lines;
        var second = ReadOk(bytes).Lines;

        Assert.NotEqual(first[0].ImportId, first[1].ImportId);
        Assert.Equal(first.Select(l => l.ImportId), second.Select(l => l.ImportId));
    }

    [Fact]
    public void Inverter_sinal_nao_afeta_ofx()
    {
        var line = ReadOk(Win1252(OfxSgml), positiveIsExpense: true).Lines[0];

        Assert.Equal(-4590, line.AmountCents);
    }

    [Theory]
    [InlineData("")]
    [InlineData("isto não é um extrato")]
    [InlineData("Nome,Idade\nPedro,30\n")]
    public void Formato_desconhecido_e_recusado(string content)
    {
        var result = StatementReader.Read(Encoding.UTF8.GetBytes(content), positiveIsExpense: false);

        Assert.False(result.IsSuccess);
        Assert.Equal("import_unrecognized_format", result.Error!.Code);
    }

    [Fact]
    public void Arquivo_sem_movimentos_e_recusado()
    {
        var result = StatementReader.Read(Encoding.UTF8.GetBytes("Data;Valor;Descrição\n"), positiveIsExpense: false);

        Assert.Equal("import_empty", result.Error!.Code);
    }

    [Fact]
    public void Linha_com_data_invalida_recusa_o_arquivo_dizendo_qual()
    {
        var result = StatementReader.Read(
            Encoding.UTF8.GetBytes("Data;Valor;Descrição\n31/02/2026;-1,00;X\n"), positiveIsExpense: false);

        Assert.Equal("import_invalid_line", result.Error!.Code);
        Assert.Contains("linha 2", result.Error.Message);
    }

    [Fact]
    public void Mais_de_500_movimentos_e_recusado()
    {
        var csv = new StringBuilder("Data;Valor;Descrição\n");
        for (var i = 0; i < StatementReader.MaxLines + 1; i++) csv.Append("01/11/2026;-1,00;X\n");

        var result = StatementReader.Read(Encoding.UTF8.GetBytes(csv.ToString()), positiveIsExpense: false);

        Assert.Equal("import_too_many_lines", result.Error!.Code);
    }

    [Fact]
    public void Ofx_com_mais_de_500_movimentos_tambem_para_no_limite()
    {
        var ofx = new StringBuilder("OFXHEADER:100\n<OFX><BANKTRANLIST>\n");
        for (var i = 0; i < StatementReader.MaxLines + 1; i++)
        {
            ofx.Append("<STMTTRN><DTPOSTED>20261101<TRNAMT>-1.00<FITID>").Append(i).Append("<MEMO>X</STMTTRN>\n");
        }

        var result = StatementReader.Read(Encoding.UTF8.GetBytes(ofx.Append("</BANKTRANLIST></OFX>").ToString()), positiveIsExpense: false);

        Assert.Equal("import_too_many_lines", result.Error!.Code);
    }

    [Theory]
    [InlineData("79228162514264337593543950335")]
    [InlineData("1000000000000,01")]
    public void Valor_absurdo_e_linha_invalida_e_nao_erro_500(string valor)
    {
        // Spec 021 (VW-17): perto do máximo do decimal, "valor * 100" estourava com OverflowException.
        var csv = $"Data;Valor;Descrição\n01/11/2026;{valor};X\n";

        var result = StatementReader.Read(Encoding.UTF8.GetBytes(csv), positiveIsExpense: false);

        Assert.Equal("import_invalid_line", result.Error!.Code);
    }

    [Fact]
    public void Arquivo_acima_de_1_mb_e_recusado()
    {
        var result = StatementReader.Read(new byte[StatementReader.MaxBytes + 1], positiveIsExpense: false);

        Assert.Equal("import_too_large", result.Error!.Code);
    }

    [Fact]
    public void Valor_zero_e_ignorado()
    {
        const string csv = "Data;Valor;Descrição\n01/11/2026;0,00;Estorno\n02/11/2026;-5,00;Pão\n";

        var line = Assert.Single(ReadOk(Encoding.UTF8.GetBytes(csv)).Lines);

        Assert.Equal("Pão", line.Description);
    }

    [Fact]
    public void Fitid_repetido_no_mesmo_arquivo_gera_ids_distintos()
    {
        var duplicated = OfxSgml.Replace("<FITID>2026110502", "<FITID>2026110301", StringComparison.Ordinal);

        var lines = ReadOk(Win1252(duplicated)).Lines;

        Assert.Equal(["ofx:2026110301", "ofx:2026110301#2"], lines.Select(l => l.ImportId));
    }
}
