using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace BancoDigital.Messaging;

public class ContratacaoMessage
{
    public int ContratacaoId { get; set; }
    public string TipoProduto { get; set; } = string.Empty; // "CARTAO" | "EMPRESTIMO"
    public DateTime EnviadoEm { get; set; } = DateTime.UtcNow;
}

public interface IRabbitMqProducer
{
    void PublicarContratacao(ContratacaoMessage message);
}

public class RabbitMqProducer : IRabbitMqProducer, IDisposable
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private const string ExchangeName = "banco.contratacoes";

    public RabbitMqProducer(IConfiguration configuration)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMQ:Host"] ?? "localhost",
            Port     = int.Parse(configuration["RabbitMQ:Port"] ?? "5672"),
            UserName = configuration["RabbitMQ:Username"] ?? "guest",
            Password = configuration["RabbitMQ:Password"] ?? "guest"
        };

        _connection = factory.CreateConnection();
        _channel    = _connection.CreateModel();

        // Exchange do tipo topic — routing key: contratacao.<tipo>
        _channel.ExchangeDeclare(
            exchange: ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false
        );

        // Filas por tipo de produto, vinculadas ao exchange
        DeclararFila("fila.cartao",     "contratacao.CARTAO");
        DeclararFila("fila.emprestimo", "contratacao.EMPRESTIMO");
    }

    private void DeclararFila(string nomeFila, string routingKey)
    {
        _channel.QueueDeclare(
            queue:      nomeFila,
            durable:    true,
            exclusive:  false,
            autoDelete: false,
            arguments:  null
        );
        _channel.QueueBind(nomeFila, ExchangeName, routingKey);
    }

    public void PublicarContratacao(ContratacaoMessage message)
    {
        var routingKey = $"contratacao.{message.TipoProduto}";
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

        var props = _channel.CreateBasicProperties();
        props.Persistent  = true;  // mensagem sobrevive a restart do broker
        props.ContentType = "application/json";

        _channel.BasicPublish(
            exchange:   ExchangeName,
            routingKey: routingKey,
            basicProperties: props,
            body: body
        );
    }

    public void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
    }
}
