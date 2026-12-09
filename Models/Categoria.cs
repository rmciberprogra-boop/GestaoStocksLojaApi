using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace GestaoStocksLojaApi.Models;

public class Categoria
{
    public int Id { get; set; }

    [Required(ErrorMessage = "O nome da categoria é obrigatório.")]
    [MaxLength(100, ErrorMessage = "O nome não pode exceder 100 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    [MaxLength(250, ErrorMessage = "A descrição não pode exceder 250 caracteres.")]
    public string? Descricao { get; set; }

    public bool Ativa { get; set; } = true;

    [JsonIgnore]
    public ICollection<Produto> Produtos { get; set; } = new List<Produto>();
}