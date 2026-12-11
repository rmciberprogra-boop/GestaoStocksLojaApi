using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace GestaoStocksLojaApi.Models;

public class Produto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "A referência do produto é obrigatória.")]
    [MaxLength(50, ErrorMessage = "A referência não pode exceder 50 caracteres.")]
    public string Referencia { get; set; } = string.Empty;

    [Required(ErrorMessage = "O nome do produto é obrigatório.")]
    [MaxLength(150, ErrorMessage = "O nome não pode exceder 150 caracteres.")]
   
    public string Nome { get; set; } = string.Empty;
    [MaxLength(300)]
    public string? ImagemUrl { get; set; }


    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, double.MaxValue, ErrorMessage = "O preço de aquisição deve ser superior a zero.")]
    public decimal PrecoAquisicao { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0, double.MaxValue, ErrorMessage = "O custo de personalização não pode ser negativo.")]
    public decimal CustoPersonalizacao { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, double.MaxValue, ErrorMessage = "O preço por grosso deve ser superior a zero.")]
    public decimal PrecoGrosso { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0.01, double.MaxValue, ErrorMessage = "O preço de retalho deve ser superior a zero.")]
    public decimal PrecoRetalho { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "O stock atual não pode ser negativo.")]
    public int StockAtual { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "O stock mínimo não pode ser negativo.")]
    public int StockMinimo { get; set; }

    // Chaves Estrangeiras
    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }

    public int FornecedorId { get; set; }
    public Fornecedor? Fornecedor { get; set; }

    [JsonIgnore]
    public ICollection<Venda> Vendas { get; set; } = new List<Venda>();

    [JsonIgnore]
    public ICollection<Reposicao> Reposicoes { get; set; } = new List<Reposicao>();

    // Propriedades Calculadas (não criam colunas no PostgreSQL)
    [NotMapped]
    public bool StockBaixo => StockAtual <= StockMinimo;

    [NotMapped]
    public decimal CustoTotalProducao => PrecoAquisicao + CustoPersonalizacao;

    [NotMapped]
    public decimal MargemRetalho => PrecoRetalho - CustoTotalProducao;

    [NotMapped]
    public decimal MargemGrosso => PrecoGrosso - CustoTotalProducao;

    [NotMapped]
    public decimal PercentagemLucroRetalho => CustoTotalProducao > 0
        ? Math.Round((MargemRetalho / CustoTotalProducao) * 100, 2)
        : 0;

    [NotMapped]
    public decimal PercentagemLucroGrosso => CustoTotalProducao > 0
        ? Math.Round((MargemGrosso / CustoTotalProducao) * 100, 2)
        : 0;

    [Range(0, 100000, ErrorMessage = "O peso deve estar entre 0 e 100000 gramas.")]
    public int PesoGramas { get; set; } = 0;

    public bool PermitePersonalizacao { get; set; } = true;

    // Proteção automática do PostgreSQL contra compras simultâneas do mesmo artigo
    [Timestamp]
    public uint Version { get; set; }
}