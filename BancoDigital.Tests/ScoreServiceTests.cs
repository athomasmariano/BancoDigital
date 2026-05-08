using BancoDigital.Models;
using BancoDigital.Services;
using Xunit;

namespace BancoDigital.Tests;

public class ScoreServiceTests
{
    private readonly IScoreService _svc = new ScoreService();

    private static PessoaFisica PfComRenda(decimal renda, int idadeAnos = 35) => new()
    {
        Nome           = "Teste",
        Email          = "test@test.com",
        Telefone       = "11999999999",
        AgenciaId      = 1,
        Cpf            = "000.000.000-00",
        DataNascimento = DateTime.Today.AddYears(-idadeAnos),
        RendaMensal    = renda,
        CriadoEm       = DateTime.UtcNow.AddMonths(-2),
        Contratacoes   = new List<Contratacao>()
    };

    [Fact]
    public void Calcular_PFRendaAlta_ScoreAlto()
    {
        var pf    = PfComRenda(25_000m);
        var score = _svc.Calcular(pf);
        Assert.True(score >= 500, $"Score esperado >= 500, obtido: {score}");
    }

    [Fact]
    public void Calcular_PFRendaBaixa_ScoreBaixo()
    {
        var pf    = PfComRenda(800m, idadeAnos: 20);
        var score = _svc.Calcular(pf);
        Assert.True(score < 500, $"Score esperado < 500, obtido: {score}");
    }

    [Fact]
    public void Aprovado_ScoreAbaixo300_Reprovado()
    {
        Assert.False(_svc.Aprovado(299));
    }

    [Fact]
    public void Aprovado_Score300_Aprovado()
    {
        Assert.True(_svc.Aprovado(300));
    }

    [Fact]
    public void CalcularTaxaEmprestimo_ScoreAlto_TaxaMenor()
    {
        var taxaAlto  = _svc.CalcularTaxaEmprestimo(950, 0.05m);
        var taxaBaixo = _svc.CalcularTaxaEmprestimo(350, 0.05m);
        Assert.True(taxaAlto < taxaBaixo, "Score alto deve gerar taxa menor.");
    }

    [Fact]
    public void CalcularLimiteCartao_ScoreAlto_LimiteMaior()
    {
        var limAlto  = _svc.CalcularLimiteCartao(900, 5000m);
        var limBaixo = _svc.CalcularLimiteCartao(300, 5000m);
        Assert.True(limAlto > limBaixo, "Score alto deve gerar limite maior.");
    }

    [Fact]
    public void Calcular_PJFaturamentoAlto_ScoreAlto()
    {
        var pj = new PessoaJuridica
        {
            Nome             = "Empresa Teste",
            Email            = "empresa@test.com",
            Telefone         = "1130000000",
            AgenciaId        = 1,
            Cnpj             = "00.000.000/0001-00",
            RazaoSocial      = "Empresa Teste LTDA",
            FaturamentoAnual = 10_000_000m,
            CriadoEm         = DateTime.UtcNow.AddMonths(-36),
            Contratacoes     = new List<Contratacao>()
        };

        var score = _svc.Calcular(pj);
        Assert.True(score >= 600, $"Score esperado >= 600, obtido: {score}");
    }
}
