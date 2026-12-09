using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace GestaoStocksLojaApi.Models;

public class ItemEncomenda
{
    public int Id { get; set; }

    public Guid EncomendaId { get; set; }

    [JsonIgnore]
    public Encomenda? Encomenda { get; set; }

    public int ProdutoId { get; set; }
    public Produto? Produto { get; set; }

    [Range(1, 10000)]
    public int Quantidade { get; set; }

    public bool ComDesignPersonalizado { get; set; }

    [MaxLength(500)]
    public string? NotasPersonalizacao { get; set; }

    // Caminho/chave da imagem enviada pelo cliente (nunca o ficheiro solto no disco local)
    [MaxLength(300)]
    public string? ChaveFicheiroArte { get; set; }

    [Column(TypeName = "numeric(18,2)")]
    public decimal PrecoUnitarioAplicado { get; set; }

    public int PesoUnitarioGramas { get; set; }
}