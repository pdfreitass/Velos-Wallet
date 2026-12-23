using Velos.Domain.Transactions;

namespace Velos.Domain.Tests.Transactions;

/// <summary>Spec 015, RN6: o nome que sobra quando sai o que o banco muda. Descrições inventadas.</summary>
public class BankDescriptionTests
{
    [Theory]
    [InlineData("COMPRA CARTAO 03/10 14:22 ACADEMIA X", "compra cartao academia x")]
    [InlineData("compra cartao   03/11 09h10  Academia X ", "compra cartao academia x")]
    [InlineData("STREAMING Y 03/10/2026 AUT 482913", "streaming y aut")]
    [InlineData("STREAMING Y 3/10/26 AUT 991204", "streaming y aut")]
    [InlineData("E1234567820261003AB12 NUVEM Z", "nuvem z")]
    [InlineData("PIX TRANSF MARIA03/12", "pix transf maria")]
    [InlineData("LOJA V PARC 01/10", "loja v parc")]
    [InlineData("LOJA V PARC 2/10", "loja v parc")]
    [InlineData("LOJA V 3 DE 10", "loja v")]
    [InlineData("PADARIA 5", "padaria 5")]
    [InlineData("COMPRA 08/10 C&A", "compra c&a")]
    public void Sai_o_que_o_banco_muda_e_fica_o_nome(string description, string name) =>
        Assert.Equal(name, BankDescription.Name(description));

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("PIX ENVIADO 05/10")]
    [InlineData("BOLETO BANCARIO 8400123")]
    [InlineData("Débito automático às 14:22")]
    [InlineData("12345678")]
    [InlineData("LIQUIDACAO BOLETO 8400123")]
    [InlineData("PIX EMITIDO 05/10")]
    [InlineData("PIX REC 05/10")]
    [InlineData("PIX ENVIADO CP :12345678")]
    [InlineData("TRANSFERENCIA ENTRE CONTAS 05/10")]
    [InlineData("DEVOLUCAO PIX 05/10")]
    [InlineData("De\u0301bito automa\u0301tico 05/10")]
    public void Frase_de_banco_nao_e_nome(string? description) => Assert.Null(BankDescription.Name(description));

    [Fact]
    public void Nomes_diferentes_nao_se_juntam_e_o_acento_decomposto_e_o_mesmo_nome()
    {
        Assert.NotEqual(BankDescription.Name("PADARIA 5 03/10"), BankDescription.Name("PADARIA 7 03/11"));
        Assert.NotEqual(BankDescription.Name("PIX JOAO SILVA 03/10"), BankDescription.Name("PIX JOAO SOUZA 03/10"));
        Assert.Equal("café x", BankDescription.Name("Cafe\u0301 X 03/10"));

        // Emoji partido pelo corte em 100 letras: não pode derrubar a tela.
        Assert.Equal("loja \ud83d", BankDescription.Name("LOJA \ud83d"));
    }

    [Fact]
    public void Codigo_de_cinco_digitos_fica_e_de_seis_sai()
    {
        Assert.Equal("loja 12345", BankDescription.Name("LOJA 12345"));
        Assert.Equal("loja", BankDescription.Name("LOJA 123456"));
    }
}
