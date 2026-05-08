using BancoDigital.Models;

namespace BancoDigital.Services;

public interface IScoreService
{
    int Calcular(Cliente cliente);
    bool Aprovado(int score);
    decimal CalcularTaxaEmprestimo(int score, decimal taxaBase);
    decimal CalcularLimiteCartao(int score, decimal limiteInicial);
}

public class ScoreService : IScoreService
{
    /// <summary>
    /// Calcula score de 0-1000 baseado nos dados do cliente.
    /// Critérios:
    ///   - Renda mensal (PF) / Faturamento (PJ): até 400 pts
    ///   - Idade (PF): até 200 pts
    ///   - Tempo de relacionamento com o banco: até 200 pts
    ///   - Quantidade de contratações anteriores aprovadas: até 200 pts
    /// </summary>
    public int Calcular(Cliente cliente)
    {
        int score = 0;

        if (cliente is PessoaFisica pf)
        {
            // Renda mensal (até 400 pts)
            score += pf.RendaMensal switch
            {
                >= 20000 => 400,
                >= 10000 => 320,
                >= 5000  => 240,
                >= 3000  => 160,
                >= 1500  => 80,
                _        => 20
            };

            // Idade (até 200 pts) — perfil de risco por faixa etária
            var idade = DateTime.Today.Year - pf.DataNascimento.Year;
            score += idade switch
            {
                >= 30 and <= 55 => 200,
                >= 25 and < 30  => 160,
                >= 56 and <= 65 => 140,
                >= 18 and < 25  => 100,
                _               => 60
            };
        }
        else if (cliente is PessoaJuridica pj)
        {
            // Faturamento anual (até 400 pts)
            score += pj.FaturamentoAnual switch
            {
                >= 5_000_000 => 400,
                >= 1_000_000 => 320,
                >= 500_000   => 240,
                >= 100_000   => 160,
                >= 50_000    => 80,
                _            => 20
            };

            // PJ recebe 150 pts fixos no quesito "maturidade"
            score += 150;
        }

        // Tempo de relacionamento (usando CriadoEm como proxy): até 200 pts
        var mesesRelacionamento = (DateTime.UtcNow - cliente.CriadoEm).Days / 30;
        score += mesesRelacionamento switch
        {
            >= 60 => 200,
            >= 24 => 160,
            >= 12 => 120,
            >= 6  => 80,
            >= 1  => 40,
            _     => 10
        };

        // Contratações aprovadas anteriores: até 200 pts
        var aprovadas = cliente.Contratacoes.Count(c => c.Status == StatusContratacao.Aprovada);
        score += aprovadas switch
        {
            >= 5 => 200,
            >= 3 => 150,
            >= 1 => 100,
            _    => 0
        };

        return Math.Min(score, 1000);
    }

    public bool Aprovado(int score) => score >= 300;

    /// <summary>
    /// Taxa variável: quanto maior o score, menor a taxa de juros.
    /// Score 1000 → taxa mínima (taxaBase * 0.5)
    /// Score 300  → taxa máxima (taxaBase * 2.0)
    /// </summary>
    public decimal CalcularTaxaEmprestimo(int score, decimal taxaBase)
    {
        var fator = score switch
        {
            >= 900 => 0.50m,
            >= 800 => 0.70m,
            >= 700 => 0.90m,
            >= 600 => 1.10m,
            >= 500 => 1.40m,
            >= 400 => 1.70m,
            _      => 2.00m
        };
        return Math.Round(taxaBase * fator, 4);
    }

    /// <summary>
    /// Limite do cartão ajustado pelo score.
    /// </summary>
    public decimal CalcularLimiteCartao(int score, decimal limiteInicial)
    {
        var fator = score switch
        {
            >= 900 => 2.00m,
            >= 800 => 1.60m,
            >= 700 => 1.30m,
            >= 600 => 1.10m,
            >= 500 => 0.90m,
            >= 400 => 0.70m,
            _      => 0.50m
        };
        return Math.Round(limiteInicial * fator, 2);
    }
}
