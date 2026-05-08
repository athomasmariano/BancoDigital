using System.Text;
using System.Text.Json;
using BancoDigital.Data;
using BancoDigital.Models;
using BancoDigital.Services;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BancoDigital.Messaging;

public class ContratacaoConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ContratacaoConsumer> _logger;
    private IConnection? _connection;
    private IModel? _channel;

    private const string ExchangeName = "banco.contratacoes";

    public ContratacaoConsumer(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<ContratacaoConsumer> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var factory = new ConnectionFactory
            {
                HostName = _configuration["RabbitMQ:Host"] ?? "localhost",
                Port = int.Parse(_configuration["RabbitMQ:Port"] ?? "5672"),
                UserName = _configuration["RabbitMQ:Username"] ?? "guest",
                Password = _configuration["RabbitMQ:Password"] ?? "guest",
                DispatchConsumersAsync = true
            };

            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();

            // Declara o exchange e as filas aqui também (idempotente — não recria se já existir)
            _channel.ExchangeDeclare(
                exchange: ExchangeName,
                type: ExchangeType.Topic,
                durable: true,
                autoDelete: false
            );

            DeclararFila("fila.cartao", "contratacao.CARTAO");
            DeclararFila("fila.emprestimo", "contratacao.EMPRESTIMO");

            // prefetchCount = 1: não recebe nova mensagem até dar ACK na atual
            _channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

            AssinarFila("fila.cartao", stoppingToken);
            AssinarFila("fila.emprestimo", stoppingToken);

            _logger.LogInformation("Consumer RabbitMQ iniciado. Aguardando mensagens...");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao iniciar Consumer RabbitMQ. Verifique se o broker está rodando.");
        }

        return Task.CompletedTask;
    }

    private void DeclararFila(string nomeFila, string routingKey)
    {
        _channel!.QueueDeclare(
            queue: nomeFila,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null
        );
        _channel.QueueBind(nomeFila, ExchangeName, routingKey);
    }

    private void AssinarFila(string nomeFila, CancellationToken ct)
    {
        var consumer = new AsyncEventingBasicConsumer(_channel!);
        consumer.Received += async (_, ea) =>
        {
            var body = ea.Body.ToArray();
            var json = Encoding.UTF8.GetString(body);
            var message = JsonSerializer.Deserialize<ContratacaoMessage>(json);

            if (message is null)
            {
                _channel!.BasicNack(ea.DeliveryTag, false, requeue: false);
                return;
            }

            _logger.LogInformation(
                "Mensagem recebida — ContratacaoId: {Id} TipoProduto: {Tipo}",
                message.ContratacaoId, message.TipoProduto);

            try
            {
                await ProcessarContratacaoAsync(message, ct);
                _channel!.BasicAck(ea.DeliveryTag, false);
                _logger.LogInformation("ACK enviado para ContratacaoId: {Id}", message.ContratacaoId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao processar ContratacaoId: {Id}. Mensagem retorna para fila.", message.ContratacaoId);
                // NACK com requeue=true → mensagem retorna para a fila
                _channel!.BasicNack(ea.DeliveryTag, false, requeue: true);
            }
        };

        _channel!.BasicConsume(queue: nomeFila, autoAck: false, consumer: consumer);
    }

    private async Task ProcessarContratacaoAsync(ContratacaoMessage message, CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var scoreService = scope.ServiceProvider.GetRequiredService<IScoreService>();

        var contratacao = await db.Contratacoes
            .Include(c => c.Cliente)
                .ThenInclude(cl => cl.Contratacoes)
            .Include(c => c.Produto)
            .FirstOrDefaultAsync(c => c.Id == message.ContratacaoId, ct);

        if (contratacao is null)
        {
            _logger.LogWarning("Contratacao {Id} não encontrada no banco.", message.ContratacaoId);
            return;
        }

        var score = scoreService.Calcular(contratacao.Cliente);
        contratacao.ScoreCalculado = score;

        if (!scoreService.Aprovado(score))
        {
            contratacao.Status = StatusContratacao.Recusada;
            contratacao.MotivoRecusa = $"Score insuficiente: {score}/1000 (mínimo: 300).";
            contratacao.ProcessadoEm = DateTime.UtcNow;

            _logger.LogInformation("Contratacao {Id} RECUSADA. Score: {Score}", contratacao.Id, score);
        }
        else if (contratacao.Produto is CartaoDeCredito cartao)
        {
            var limite = scoreService.CalcularLimiteCartao(score, cartao.LimiteInicial);
            contratacao.LimiteAprovado = limite;
            contratacao.TaxaAplicada = cartao.TaxaJurosRotativo;
            contratacao.Status = StatusContratacao.Aprovada;
            contratacao.Observacoes = $"Cartão {cartao.Bandeira} aprovado. Limite: R$ {limite:N2}. Vencimento dia {cartao.DiaVencimento}.";
            contratacao.ProcessadoEm = DateTime.UtcNow;

            _logger.LogInformation("Contratacao {Id} APROVADA (Cartão). Limite: {Limite}", contratacao.Id, limite);
        }
        else if (contratacao.Produto is Emprestimo emprestimo)
        {
            var taxaAjustada = scoreService.CalcularTaxaEmprestimo(score, emprestimo.TaxaJurosBase);
            var valor = contratacao.ValorSolicitado ?? emprestimo.ValorMinimo;
            var prazo = contratacao.PrazoMeses ?? 12;
            var parcela = CalcularParcelaPrice(valor, taxaAjustada, prazo);

            contratacao.TaxaAplicada = taxaAjustada;
            contratacao.ValorParcela = parcela;
            contratacao.Status = StatusContratacao.Aprovada;
            contratacao.Observacoes = $"Empréstimo aprovado. Taxa: {taxaAjustada:P2}/mês. Parcela: R$ {parcela:N2}.";
            contratacao.ProcessadoEm = DateTime.UtcNow;

            _logger.LogInformation("Contratacao {Id} APROVADA (Empréstimo). Taxa: {Taxa}", contratacao.Id, taxaAjustada);
        }

        await db.SaveChangesAsync(ct);
    }

    private static decimal CalcularParcelaPrice(decimal valor, decimal taxaMensal, int prazo)
    {
        if (taxaMensal == 0) return Math.Round(valor / prazo, 2);
        var i = (double)taxaMensal;
        var pmt = (double)valor * (i * Math.Pow(1 + i, prazo)) / (Math.Pow(1 + i, prazo) - 1);
        return Math.Round((decimal)pmt, 2);
    }

    public override void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
        base.Dispose();
    }
}
