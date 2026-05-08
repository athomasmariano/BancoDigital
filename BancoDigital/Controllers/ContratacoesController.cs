using BancoDigital.Data;
using BancoDigital.DTOs;
using BancoDigital.Messaging;
using BancoDigital.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BancoDigital.Controllers;

[ApiController]
[Route("api/contratacoes")]
public class ContratacoesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IRabbitMqProducer _producer;
    private readonly ILogger<ContratacoesController> _logger;

    public ContratacoesController(
        AppDbContext db,
        IRabbitMqProducer producer,
        ILogger<ContratacoesController> logger)
    {
        _db       = db;
        _producer = producer;
        _logger   = logger;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ContratacaoResponseDto), 202)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Solicitar([FromBody] SolicitarContratacaoDto dto)
    {
        var cliente = await _db.Clientes
            .Include(c => c.Agencia)
            .FirstOrDefaultAsync(c => c.Id == dto.ClienteId);

        if (cliente is null)
            return NotFound(new { erro = $"Cliente {dto.ClienteId} não encontrado." });

        var produto = await _db.Produtos.FindAsync(dto.ProdutoId);
        if (produto is null)
            return NotFound(new { erro = $"Produto {dto.ProdutoId} não encontrado." });

        // Validação específica para Empréstimo
        if (produto is Emprestimo emp)
        {
            if (dto.ValorSolicitado is null || dto.PrazoMeses is null)
                return BadRequest(new { erro = "ValorSolicitado e PrazoMeses são obrigatórios para Empréstimo." });

            if (dto.ValorSolicitado < emp.ValorMinimo || dto.ValorSolicitado > emp.ValorMaximo)
                return BadRequest(new { erro = $"Valor deve estar entre R$ {emp.ValorMinimo:N2} e R$ {emp.ValorMaximo:N2}." });

            if (dto.PrazoMeses > emp.PrazoMaximoMeses)
                return BadRequest(new { erro = $"Prazo máximo é {emp.PrazoMaximoMeses} meses." });
        }

        var contratacao = new Contratacao
        {
            ClienteId       = dto.ClienteId,
            ProdutoId       = dto.ProdutoId,
            Status          = StatusContratacao.Pendente,
            ValorSolicitado = dto.ValorSolicitado,
            PrazoMeses      = dto.PrazoMeses
        };

        _db.Contratacoes.Add(contratacao);
        await _db.SaveChangesAsync();

        // Determina o tipo para o routing key
        var tipoProduto = produto is CartaoDeCredito ? "CARTAO" : "EMPRESTIMO";

        _producer.PublicarContratacao(new ContratacaoMessage
        {
            ContratacaoId = contratacao.Id,
            TipoProduto   = tipoProduto
        });

        _logger.LogInformation(
            "Contratação {Id} criada (PENDENTE) e publicada na fila. Cliente: {ClienteId} Produto: {Tipo}",
            contratacao.Id, dto.ClienteId, tipoProduto);

        return AcceptedAtAction(nameof(BuscarPorId), new { id = contratacao.Id },
            ToDto(contratacao, cliente, produto));
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ContratacaoResponseDto), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> BuscarPorId(int id)
    {
        var contratacao = await _db.Contratacoes
            .Include(c => c.Cliente)
            .Include(c => c.Produto)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (contratacao is null)
            return NotFound(new { erro = $"Contratação {id} não encontrada." });

        return Ok(ToDto(contratacao, contratacao.Cliente, contratacao.Produto));
    }

    private static ContratacaoResponseDto ToDto(Contratacao c, Cliente cli, Produto prod) =>
        new(c.Id, c.ClienteId, cli.Nome, c.ProdutoId, prod.Nome,
            c.Status.ToString(), c.MotivoRecusa, c.Observacoes,
            c.LimiteAprovado, c.TaxaAplicada,
            c.ValorSolicitado, c.PrazoMeses, c.ValorParcela,
            c.ScoreCalculado, c.SolicitadoEm, c.ProcessadoEm);
}
