namespace BancoDigital.Models;

public abstract class Produto
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Descricao { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
}

public class CartaoDeCredito : Produto
{
    public decimal LimiteInicial { get; set; }
    public string Bandeira { get; set; } = string.Empty; // VISA, MASTERCARD, etc.
    public int DiaVencimento { get; set; } = 10;
    public decimal TaxaJurosRotativo { get; set; } // % ao mês
}

public class Emprestimo : Produto
{
    public decimal ValorMinimo { get; set; }
    public decimal ValorMaximo { get; set; }
    public int PrazoMaximoMeses { get; set; }
    public decimal TaxaJurosBase { get; set; } // % ao mês — será ajustada pelo score
}
