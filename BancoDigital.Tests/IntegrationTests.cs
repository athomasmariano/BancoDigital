using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BancoDigital.Data;
using BancoDigital.DTOs;
using BancoDigital.Models;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BancoDigital.Tests;

public class IntegrationTests : IClassFixture<BancoApiFactory>
{
    private readonly HttpClient _client;
    private readonly BancoApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public IntegrationTests(BancoApiFactory factory)
    {
        _factory = factory;
        _client  = factory.CreateClient();
    }

    // ─── Helpers ──────────────────────────────────────────────────────────

    private async Task<AgenciaResponseDto> CriarAgencia(string nome = "Agência Central")
    {
        var res  = await _client.PostAsJsonAsync("/api/agencias",
            new CriarAgenciaDto(nome, "0001", "São Paulo", "SP"));
        var json = await res.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<AgenciaResponseDto>(json, JsonOpts)!;
    }

    private async Task<int> SeedProdutoCartao()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Evita duplicata entre testes que rodam no mesmo banco InMemory
        var existente = db.CartoesDeCredito.FirstOrDefault(c => c.Nome == "Cartão Prata");
        if (existente != null) return existente.Id;

        var cartao = new CartaoDeCredito
        {
            Nome              = "Cartão Prata",
            Descricao         = "Cartão de crédito sem anuidade",
            Bandeira          = "VISA",
            LimiteInicial     = 5000m,
            DiaVencimento     = 10,
            TaxaJurosRotativo = 0.15m
        };
        db.CartoesDeCredito.Add(cartao);
        await db.SaveChangesAsync();
        return cartao.Id;
    }

    private async Task<int> SeedProdutoEmprestimo()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var existente = db.Emprestimos.FirstOrDefault(e => e.Nome == "Empréstimo Pessoal");
        if (existente != null) return existente.Id;

        var emp = new Emprestimo
        {
            Nome             = "Empréstimo Pessoal",
            Descricao        = "Empréstimo com taxa variável por score",
            ValorMinimo      = 1000m,
            ValorMaximo      = 50000m,
            PrazoMaximoMeses = 60,
            TaxaJurosBase    = 0.03m
        };
        db.Emprestimos.Add(emp);
        await db.SaveChangesAsync();
        return emp.Id;
    }

    // ─── Testes: Agência ───────────────────────────────────────────────────

    [Fact]
    public async Task POST_Agencia_DeveRetornar201()
    {
        var res = await _client.PostAsJsonAsync("/api/agencias",
            new CriarAgenciaDto("Agência Teste", "9999", "Campinas", "SP"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    [Fact]
    public async Task GET_Agencia_Inexistente_DeveRetornar404()
    {
        var res = await _client.GetAsync("/api/agencias/99999");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    // ─── Testes: Cliente PF ────────────────────────────────────────────────

    [Fact]
    public async Task POST_ClientePF_DeveRetornar201()
    {
        var agencia = await CriarAgencia("Ag PF Teste");
        var res = await _client.PostAsJsonAsync("/api/clientes/pf",
            new CriarPessoaFisicaDto(
                "João Silva", "joao@test.com", "11999990001",
                agencia.Id, "111.111.111-01",
                new DateTime(1990, 1, 1), 5000m));

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    [Fact]
    public async Task POST_ClientePF_CPFDuplicado_DeveRetornar400()
    {
        var agencia = await CriarAgencia("Ag CPF Dup");
        var dto = new CriarPessoaFisicaDto(
            "Duplicado", "dup@test.com", "11988880001",
            agencia.Id, "222.222.222-22",
            new DateTime(1985, 5, 10), 3000m);

        await _client.PostAsJsonAsync("/api/clientes/pf", dto);
        var res2 = await _client.PostAsJsonAsync("/api/clientes/pf", dto);

        Assert.Equal(HttpStatusCode.BadRequest, res2.StatusCode);
    }

    [Fact]
    public async Task POST_ClientePF_AgenciaInexistente_DeveRetornar404()
    {
        var res = await _client.PostAsJsonAsync("/api/clientes/pf",
            new CriarPessoaFisicaDto(
                "Sem Agência", "sem@ag.com", "11900000000",
                99999, "333.333.333-33",
                new DateTime(1990, 1, 1), 2000m));

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    // ─── Testes: Cliente PJ ────────────────────────────────────────────────

    [Fact]
    public async Task POST_ClientePJ_DeveRetornar201()
    {
        var agencia = await CriarAgencia("Ag PJ Teste");
        var res = await _client.PostAsJsonAsync("/api/clientes/pj",
            new CriarPessoaJuridicaDto(
                "Empresa X", "empresa@x.com", "1130000000",
                agencia.Id, "11.111.111/0001-11",
                "Empresa X LTDA", 500_000m));

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    [Fact]
    public async Task POST_ClientePJ_CNPJDuplicado_DeveRetornar400()
    {
        var agencia = await CriarAgencia("Ag CNPJ Dup");
        var dto = new CriarPessoaJuridicaDto(
            "Empresa Y", "y@test.com", "1130000001",
            agencia.Id, "22.222.222/0001-22",
            "Empresa Y LTDA", 1_000_000m);

        await _client.PostAsJsonAsync("/api/clientes/pj", dto);
        var res2 = await _client.PostAsJsonAsync("/api/clientes/pj", dto);

        Assert.Equal(HttpStatusCode.BadRequest, res2.StatusCode);
    }

    // ─── Testes: Contratação ───────────────────────────────────────────────

    [Fact]
    public async Task POST_Contratacao_Valida_DeveRetornar202_E_PublicarNaFila()
    {
        var agencia   = await CriarAgencia("Ag Contratacao");
        var produtoId = await SeedProdutoCartao();

        var pfRes = await _client.PostAsJsonAsync("/api/clientes/pf",
            new CriarPessoaFisicaDto(
                "Maria Souza", "maria@test.com", "11977770001",
                agencia.Id, "444.444.444-44",
                new DateTime(1988, 3, 15), 8000m));
        var pf = JsonSerializer.Deserialize<ClienteResponseDto>(
            await pfRes.Content.ReadAsStringAsync(), JsonOpts)!;

        var res = await _client.PostAsJsonAsync("/api/contratacoes",
            new SolicitarContratacaoDto(pf.Id, produtoId, null, null));

        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);

        var contratacao = JsonSerializer.Deserialize<ContratacaoResponseDto>(
            await res.Content.ReadAsStringAsync(), JsonOpts)!;
        Assert.Equal("Pendente", contratacao.Status);
        Assert.Equal(pf.Id, contratacao.ClienteId);
    }

    [Fact]
    public async Task POST_Contratacao_ClienteInexistente_DeveRetornar404()
    {
        var produtoId = await SeedProdutoCartao();
        var res = await _client.PostAsJsonAsync("/api/contratacoes",
            new SolicitarContratacaoDto(99999, produtoId, null, null));

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task GET_Contratacao_Inexistente_DeveRetornar404()
    {
        var res = await _client.GetAsync("/api/contratacoes/99999");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task GET_Contratacao_AposCreacao_DeveRetornarStatusPendente()
    {
        var agencia   = await CriarAgencia("Ag Status");
        var produtoId = await SeedProdutoEmprestimo();

        var pfRes = await _client.PostAsJsonAsync("/api/clientes/pf",
            new CriarPessoaFisicaDto(
                "Carlos Lima", "carlos@test.com", "11966660001",
                agencia.Id, "555.555.555-55",
                new DateTime(1980, 7, 20), 6000m));
        var pf = JsonSerializer.Deserialize<ClienteResponseDto>(
            await pfRes.Content.ReadAsStringAsync(), JsonOpts)!;

        var ctRes = await _client.PostAsJsonAsync("/api/contratacoes",
            new SolicitarContratacaoDto(pf.Id, produtoId, 5000m, 24));
        var ct = JsonSerializer.Deserialize<ContratacaoResponseDto>(
            await ctRes.Content.ReadAsStringAsync(), JsonOpts)!;

        var getRes = await _client.GetAsync($"/api/contratacoes/{ct.Id}");
        Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);

        var consultado = JsonSerializer.Deserialize<ContratacaoResponseDto>(
            await getRes.Content.ReadAsStringAsync(), JsonOpts)!;
        Assert.Equal("Pendente", consultado.Status);
    }

    [Fact]
    public async Task GET_Health_DeveRetornarHealthy()
    {
        var res = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }
}
