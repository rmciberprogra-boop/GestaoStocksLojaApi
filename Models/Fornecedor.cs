using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace GestaoStocksLojaApi.Models;

public class Fornecedor
{
    public int Id { get; set; }

    [Required(ErrorMessage = "O nome do fornecedor é obrigatório.")]
    [MaxLength(150, ErrorMessage = "O nome não pode exceder 150 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    [MaxLength(20)]
    [RegularExpression(@"^\d{9}$", ErrorMessage = "O NIF deve conter exatamente 9 dígitos.")]
    public string? Nif { get; set; }

    [MaxLength(20)]
    [Phone(ErrorMessage = "Formato de telefone inválido.")]
    public string? Telefone { get; set; }

    [MaxLength(150)]
    [EmailAddress(ErrorMessage = "Formato de e-mail inválido.")]
    public string? Email { get; set; }

    [JsonIgnore]
    public ICollection<Produto> Produtos { get; set; } = new List<Produto>();

    [JsonIgnore]
    public ICollection<Reposicao> Reposicoes { get; set; } = new List<Reposicao>();
}
