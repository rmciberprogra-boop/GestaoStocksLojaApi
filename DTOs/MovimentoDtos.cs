using System.ComponentModel.DataAnnotations;
using GestaoStocksLojaApi.Models.Enums;

namespace GestaoStocksLojaApi.DTOs;

public class CriarVendaDto
{
    [Range(1, int.MaxValue, ErrorMessage = "O ID do produto é obrigatório.")]
    public int ProdutoId { get; set; }

    public int? ClienteId { get; set; } // Opcional para vendas de balcão (retalho)

    [Required(ErrorMessage = "O tipo de venda (Retalho ou Grosso) é obrigatório.")]
    public TipoVenda TipoVenda { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "A quantidade vendida deve ser pelo menos 1.")]
    public int Quantidade { get; set; }
}

public class CriarReposicaoDto
{
    [Range(1, int.MaxValue, ErrorMessage = "O ID do produto é obrigatório.")]
    public int ProdutoId { get; set; }

    public int? FornecedorId { get; set; } // Opcional: se não for enviado, usa o fornecedor habitual do produto

    [Range(1, int.MaxValue, ErrorMessage = "A quantidade reposta deve ser pelo menos 1.")]
    public int Quantidade { get; set; }

    [Range(0.01, 999999, ErrorMessage = "O custo unitário deve ser superior a zero.")]
    public decimal? CustoUnitario { get; set; } // Opcional: se não for enviado, usa o PrecoAquisicao atual do produto
}
