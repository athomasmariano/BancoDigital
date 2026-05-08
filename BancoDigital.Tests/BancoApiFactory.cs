using BancoDigital.Data;
using BancoDigital.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Microsoft.Extensions.Hosting;

namespace BancoDigital.Tests;

public class BancoApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            // Substitui Oracle por InMemory com nome fixo
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>(opt =>
                opt.UseInMemoryDatabase("TestDb"));

            // Remove o consumer real (evita conectar no RabbitMQ nos testes)
            services.RemoveAll<IHostedService>();

            // Mock do producer RabbitMQ
            services.RemoveAll<IRabbitMqProducer>();
            var mockProducer = new Mock<IRabbitMqProducer>();
            mockProducer.Setup(p => p.PublicarContratacao(It.IsAny<ContratacaoMessage>()));
            services.AddSingleton(mockProducer.Object);
        });
    }
}
