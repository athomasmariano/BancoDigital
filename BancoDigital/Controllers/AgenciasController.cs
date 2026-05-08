using BancoDigital.Data;
using BancoDigital.DTOs;
using BancoDigital.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BancoDigital.Controllers;

[ApiController]
[Route("api/agencias")]
public class AgenciasController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<AgenciasController> _logger;

    public AgenciasController(AppDbContext db, ILogger<AgenciasController> logger)
    {
        _db     = db;
        _logger = logger;
    }

    [HttpPost]
    [ProducesResponseType(typeof(AgenciaResponseDto), 201)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> Criar([FromBody] CriarAgenciaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nome) || string.IsNullOrWhiteSpace(dto.Numero))
            return BadRequest(new { erro = "Nome e Número são obrigatórios." });

        var agencia = new Agencia
        {
            Nome   = dto.Nome,
            Numero = dto.Numero,
            Cidade = dto.Cidade,
            Estado = dto.Estado
        };

        _db.Agencias.Add(agencia);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Agência criada: {Id} - {Nome}", agencia.Id, agencia.Nome);
        return CreatedAtAction(nameof(BuscarPorId), new { id = agencia.Id }, ToDto(agencia));
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(AgenciaResponseDto), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> BuscarPorId(int id)
    {
        var agencia = await _db.Agencias.FindAsync(id);
        if (agencia is null) return NotFound(new { erro = $"Agência {id} não encontrada." });
        return Ok(ToDto(agencia));
    }

    private static AgenciaResponseDto ToDto(Agencia a) =>
        new(a.Id, a.Nome, a.Numero, a.Cidade, a.Estado, a.CriadoEm);
}
