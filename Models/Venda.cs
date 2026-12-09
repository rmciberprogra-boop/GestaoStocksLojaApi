using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using GestaoStocksLojaApi.Models.Enums;

namespace GestaoStocksLojaApi.Models;

public class Venda
{
    public int Id { get; set; }

    public DateTime DataVenda { get; set; } = DateTime.UtcNow;

    [Required(ErrorMessage = "O tipo de venda (Retalho ou Grosso) é obrigatório.")]
    public TipoVenda TipoVenda { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "A quantidade vendida deve ser pelo menos 1 unidade.")]
    public int Quantidade { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal PrecoUnitarioAplicado { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal ValorTotal { get; set; }

    // Chaves Estrangeiras
    public int ProdutoId { get; set; }
    public Produto? Produto { get; set; }

    // Opcional para permitir vendas anónimas de retalho ao balcão
    public int? ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
}
