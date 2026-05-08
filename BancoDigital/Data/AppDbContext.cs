using BancoDigital.Models;
using Microsoft.EntityFrameworkCore;

namespace BancoDigital.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Cliente> Clientes { get; set; }
    public DbSet<PessoaFisica> PessoasFisicas { get; set; }
    public DbSet<PessoaJuridica> PessoasJuridicas { get; set; }
    public DbSet<Agencia> Agencias { get; set; }
    public DbSet<Produto> Produtos { get; set; }
    public DbSet<CartaoDeCredito> CartoesDeCredito { get; set; }
    public DbSet<Emprestimo> Emprestimos { get; set; }
    public DbSet<Contratacao> Contratacoes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // TPH (Table Per Hierarchy) para Cliente
        modelBuilder.Entity<Cliente>(entity =>
        {
            entity.ToTable("CLIENTES");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("ID");
            entity.Property(e => e.Nome).HasColumnName("NOME").HasMaxLength(200).IsRequired();
            entity.Property(e => e.Email).HasColumnName("EMAIL").HasMaxLength(200).IsRequired();
            entity.Property(e => e.Telefone).HasColumnName("TELEFONE").HasMaxLength(20);
            entity.Property(e => e.AgenciaId).HasColumnName("AGENCIA_ID");
            entity.Property(e => e.CriadoEm).HasColumnName("CRIADO_EM");

            entity.HasDiscriminator<string>("TIPO")
                .HasValue<PessoaFisica>("PF")
                .HasValue<PessoaJuridica>("PJ");

            entity.HasOne(e => e.Agencia)
                .WithMany(a => a.Clientes)
                .HasForeignKey(e => e.AgenciaId);
        });

        modelBuilder.Entity<PessoaFisica>(entity =>
        {
            entity.Property(e => e.Cpf).HasColumnName("CPF").HasMaxLength(14);
            entity.Property(e => e.DataNascimento).HasColumnName("DATA_NASCIMENTO");
            entity.Property(e => e.RendaMensal).HasColumnName("RENDA_MENSAL").HasColumnType("NUMBER(18,2)");

            entity.HasIndex(e => e.Cpf).IsUnique();
        });

        modelBuilder.Entity<PessoaJuridica>(entity =>
        {
            entity.Property(e => e.Cnpj).HasColumnName("CNPJ").HasMaxLength(18);
            entity.Property(e => e.RazaoSocial).HasColumnName("RAZAO_SOCIAL").HasMaxLength(300);
            entity.Property(e => e.FaturamentoAnual).HasColumnName("FATURAMENTO_ANUAL").HasColumnType("NUMBER(18,2)");

            entity.HasIndex(e => e.Cnpj).IsUnique();
        });

        // Agencia
        modelBuilder.Entity<Agencia>(entity =>
        {
            entity.ToTable("AGENCIAS");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("ID");
            entity.Property(e => e.Nome).HasColumnName("NOME").HasMaxLength(200).IsRequired();
            entity.Property(e => e.Numero).HasColumnName("NUMERO").HasMaxLength(10).IsRequired();
            entity.Property(e => e.Cidade).HasColumnName("CIDADE").HasMaxLength(100);
            entity.Property(e => e.Estado).HasColumnName("ESTADO").HasMaxLength(2);
            entity.Property(e => e.CriadoEm).HasColumnName("CRIADO_EM");
        });

        // TPH para Produto
        modelBuilder.Entity<Produto>(entity =>
        {
            entity.ToTable("PRODUTOS");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("ID");
            entity.Property(e => e.Nome).HasColumnName("NOME").HasMaxLength(200);
            entity.Property(e => e.Descricao).HasColumnName("DESCRICAO").HasMaxLength(500);
            entity.Property(e => e.Ativo).HasColumnName("ATIVO");

            entity.HasDiscriminator<string>("TIPO")
                .HasValue<CartaoDeCredito>("CARTAO")
                .HasValue<Emprestimo>("EMPRESTIMO");
        });

        modelBuilder.Entity<CartaoDeCredito>(entity =>
        {
            entity.Property(e => e.LimiteInicial).HasColumnName("LIMITE_INICIAL").HasColumnType("NUMBER(18,2)");
            entity.Property(e => e.Bandeira).HasColumnName("BANDEIRA").HasMaxLength(20);
            entity.Property(e => e.DiaVencimento).HasColumnName("DIA_VENCIMENTO");
            entity.Property(e => e.TaxaJurosRotativo).HasColumnName("TAXA_JUROS_ROTATIVO").HasColumnType("NUMBER(5,4)");
        });

        modelBuilder.Entity<Emprestimo>(entity =>
        {
            entity.Property(e => e.ValorMinimo).HasColumnName("VALOR_MINIMO").HasColumnType("NUMBER(18,2)");
            entity.Property(e => e.ValorMaximo).HasColumnName("VALOR_MAXIMO").HasColumnType("NUMBER(18,2)");
            entity.Property(e => e.PrazoMaximoMeses).HasColumnName("PRAZO_MAXIMO_MESES");
            entity.Property(e => e.TaxaJurosBase).HasColumnName("TAXA_JUROS_BASE").HasColumnType("NUMBER(5,4)");
        });

        // Contratacao
        modelBuilder.Entity<Contratacao>(entity =>
        {
            entity.ToTable("CONTRATACOES");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("ID");
            entity.Property(e => e.ClienteId).HasColumnName("CLIENTE_ID");
            entity.Property(e => e.ProdutoId).HasColumnName("PRODUTO_ID");
            entity.Property(e => e.Status).HasColumnName("STATUS").HasMaxLength(20)
                .HasConversion<string>();
            entity.Property(e => e.MotivoRecusa).HasColumnName("MOTIVO_RECUSA").HasMaxLength(500);
            entity.Property(e => e.Observacoes).HasColumnName("OBSERVACOES").HasMaxLength(500);
            entity.Property(e => e.LimiteAprovado).HasColumnName("LIMITE_APROVADO").HasColumnType("NUMBER(18,2)");
            entity.Property(e => e.TaxaAplicada).HasColumnName("TAXA_APLICADA").HasColumnType("NUMBER(5,4)");
            entity.Property(e => e.ValorSolicitado).HasColumnName("VALOR_SOLICITADO").HasColumnType("NUMBER(18,2)");
            entity.Property(e => e.PrazoMeses).HasColumnName("PRAZO_MESES");
            entity.Property(e => e.ValorParcela).HasColumnName("VALOR_PARCELA").HasColumnType("NUMBER(18,2)");
            entity.Property(e => e.ScoreCalculado).HasColumnName("SCORE_CALCULADO");
            entity.Property(e => e.SolicitadoEm).HasColumnName("SOLICITADO_EM");
            entity.Property(e => e.ProcessadoEm).HasColumnName("PROCESSADO_EM");

            entity.HasOne(e => e.Cliente)
                .WithMany(c => c.Contratacoes)
                .HasForeignKey(e => e.ClienteId);

            entity.HasOne(e => e.Produto)
                .WithMany()
                .HasForeignKey(e => e.ProdutoId);
        });
    }
}
