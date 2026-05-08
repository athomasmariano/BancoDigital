using BancoDigital.Data;
using BancoDigital.DTOs;
using BancoDigital.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BancoDigital.Controllers;

[ApiController]
[Route("api/clientes")]
public class ClientesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<ClientesController> _logger;

    public ClientesController(AppDbContext db, ILogger<ClientesController> logger)
    {
        _db     = db;
        _logger = logger;
    }

    [HttpPost("pf")]
    [ProducesResponseType(typeof(ClienteResponseDto), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> CriarPF([FromBody] CriarPessoaFisicaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Cpf))
            return BadRequest(new { erro = "CPF é obrigatório." });

        // FindAsync evita ORA-00904 com booleanos (conforme orientação do enunciado)
        var agencia = await _db.Agencias.FindAsync(dto.AgenciaId);
        if (agencia is null)
            return NotFound(new { erro = $"Agência {dto.AgenciaId} não encontrada." });

        var cpfExistente = await _db.PessoasFisicas
            .FirstOrDefaultAsync(p => p.Cpf == dto.Cpf);
        if (cpfExistente is not null)
            return BadRequest(new { erro = $"CPF {dto.Cpf} já cadastrado." });

        var pf = new PessoaFisica
        {
            Nome            = dto.Nome,
            Email           = dto.Email,
            Telefone        = dto.Telefone,
            AgenciaId       = dto.AgenciaId,
            Cpf             = dto.Cpf,
            DataNascimento  = dto.DataNascimento,
            RendaMensal     = dto.RendaMensal
        };

        _db.PessoasFisicas.Add(pf);
        await _db.SaveChangesAsync();

        _logger.LogInformation("PF criada: {Id} CPF: {Cpf}", pf.Id, pf.Cpf);
        return CreatedAtAction(nameof(BuscarPorId), new { id = pf.Id }, ToDto(pf, agencia));
    }

    [HttpPost("pj")]
    [ProducesResponseType(typeof(ClienteResponseDto), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> CriarPJ([FromBody] CriarPessoaJuridicaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Cnpj))
            return BadRequest(new { erro = "CNPJ é obrigatório." });

        var agencia = await _db.Agencias.FindAsync(dto.AgenciaId);
        if (agencia is null)
            return NotFound(new { erro = $"Agência {dto.AgenciaId} não encontrada." });

        var cnpjExistente = await _db.PessoasJuridicas
            .FirstOrDefaultAsync(p => p.Cnpj == dto.Cnpj);
        if (cnpjExistente is not null)
            return BadRequest(new { erro = $"CNPJ {dto.Cnpj} já cadastrado." });

        var pj = new PessoaJuridica
        {
            Nome              = dto.Nome,
            Email             = dto.Email,
            Telefone          = dto.Telefone,
            AgenciaId         = dto.AgenciaId,
            Cnpj              = dto.Cnpj,
            RazaoSocial       = dto.RazaoSocial,
            FaturamentoAnual  = dto.FaturamentoAnual
        };

        _db.PessoasJuridicas.Add(pj);
        await _db.SaveChangesAsync();

        _logger.LogInformation("PJ criada: {Id} CNPJ: {Cnpj}", pj.Id, pj.Cnpj);
        return CreatedAtAction(nameof(BuscarPorId), new { id = pj.Id }, ToDto(pj, agencia));
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ClienteResponseDto), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> BuscarPorId(int id)
    {
        var cliente = await _db.Clientes
            .Include(c => c.Agencia)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (cliente is null)
            return NotFound(new { erro = $"Cliente {id} não encontrado." });

        var dto = cliente switch
        {
            PessoaFisica pf   => ToDto(pf, pf.Agencia),
            PessoaJuridica pj => ToDto(pj, pj.Agencia),
            _                 => null
        };

        return dto is null ? NotFound() : Ok(dto);
    }

    private static ClienteResponseDto ToDto(PessoaFisica pf, Agencia a) =>
        new(pf.Id, "PF", pf.Nome, pf.Email, pf.Telefone, pf.AgenciaId, a.Nome,
            pf.Cpf, pf.DataNascimento, pf.RendaMensal,
            null, null, null, pf.CriadoEm);

    private static ClienteResponseDto ToDto(PessoaJuridica pj, Agencia a) =>
        new(pj.Id, "PJ", pj.Nome, pj.Email, pj.Telefone, pj.AgenciaId, a.Nome,
            null, null, null,
            pj.Cnpj, pj.RazaoSocial, pj.FaturamentoAnual, pj.CriadoEm);
}
