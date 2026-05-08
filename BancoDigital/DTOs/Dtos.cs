namespace BancoDigital.DTOs;

// ─── Agencia ───────────────────────────────────────────
public record CriarAgenciaDto(
    string Nome,
    string Numero,
    string Cidade,
    string Estado
);

public record AgenciaResponseDto(
    int Id,
    string Nome,
    string Numero,
    string Cidade,
    string Estado,
    DateTime CriadoEm
);

// ─── Cliente PF ────────────────────────────────────────
public record CriarPessoaFisicaDto(
    string Nome,
    string Email,
    string Telefone,
    int AgenciaId,
    string Cpf,
    DateTime DataNascimento,
    decimal RendaMensal
);

// ─── Cliente PJ ────────────────────────────────────────
public record CriarPessoaJuridicaDto(
    string Nome,
    string Email,
    string Telefone,
    int AgenciaId,
    string Cnpj,
    string RazaoSocial,
    decimal FaturamentoAnual
);

public record ClienteResponseDto(
    int Id,
    string Tipo,
    string Nome,
    string Email,
    string Telefone,
    int AgenciaId,
    string AgenciaNome,
    string? Cpf,
    DateTime? DataNascimento,
    decimal? RendaMensal,
    string? Cnpj,
    string? RazaoSocial,
    decimal? FaturamentoAnual,
    DateTime CriadoEm
);

// ─── Contratacao ───────────────────────────────────────
public record SolicitarContratacaoDto(
    int ClienteId,
    int ProdutoId,
    decimal? ValorSolicitado,   // para Empréstimo
    int? PrazoMeses             // para Empréstimo
);

public record ContratacaoResponseDto(
    int Id,
    int ClienteId,
    string ClienteNome,
    int ProdutoId,
    string ProdutoNome,
    string Status,
    string? MotivoRecusa,
    string? Observacoes,
    decimal? LimiteAprovado,
    decimal? TaxaAplicada,
    decimal? ValorSolicitado,
    int? PrazoMeses,
    decimal? ValorParcela,
    int ScoreCalculado,
    DateTime SolicitadoEm,
    DateTime? ProcessadoEm
);
