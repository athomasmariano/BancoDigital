namespace BancoDigital.Models;

public enum StatusContratacao
{
    Pendente,
    Aprovada,
    Recusada
}

public class Contratacao
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public Cliente Cliente { get; set; } = null!;
    public int ProdutoId { get; set; }
    public Produto Produto { get; set; } = null!;
    public StatusContratacao Status { get; set; } = StatusContratacao.Pendente;
    public string? MotivoRecusa { get; set; }
    public string? Observacoes { get; set; }

    // Dados específicos para CartaoDeCredito
    public decimal? LimiteAprovado { get; set; }
    public decimal? TaxaAplicada { get; set; }

    // Dados específicos para Emprestimo
    public decimal? ValorSolicitado { get; set; }
    public int? PrazoMeses { get; set; }
    public decimal? ValorParcela { get; set; }

    public int ScoreCalculado { get; set; }
    public DateTime SolicitadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessadoEm { get; set; }
}
