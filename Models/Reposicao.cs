using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestaoStocksLojaApi.Models;

public class Reposicao
{
    public int Id { get; set; }

    public DateTime DataReposicao { get; set; } = DateTime.UtcNow;

    [Range(1, int.MaxValue, ErrorMessage = "A quantidade reposta deve ser pelo menos 1 unidade.")]
    public int Quantidade { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, double.MaxValue, ErrorMessage = "O custo unitário deve ser superior a zero.")]
    public decimal CustoUnitario { get; set; }

    [NotMapped]
    public decimal CustoTotal => Quantidade * CustoUnitario;

    // Chaves Estrangeiras
    public int ProdutoId { get; set; }
    public Produto? Produto { get; set; }

    public int FornecedorId { get; set; }
    public Fornecedor? Fornecedor { get; set; }
}
