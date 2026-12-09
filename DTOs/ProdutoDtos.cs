using System.ComponentModel.DataAnnotations;

namespace GestaoStocksLojaApi.DTOs;

public class CriarProdutoDto : IValidatableObject
{
    [Required(ErrorMessage = "A referência do produto é obrigatória.")]
    [MaxLength(50, ErrorMessage = "A referência não pode exceder 50 caracteres.")]
    public string Referencia { get; set; } = string.Empty;

    [Required(ErrorMessage = "O nome do produto é obrigatório.")]
    [MaxLength(150, ErrorMessage = "O nome não pode exceder 150 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    [Range(0.01, 999999, ErrorMessage = "O preço de aquisição deve ser superior a zero.")]
    public decimal PrecoAquisicao { get; set; }

    [Range(0.01, 999999, ErrorMessage = "O preço por grosso deve ser superior a zero.")]
    public decimal PrecoGrosso { get; set; }

    [Range(0.01, 999999, ErrorMessage = "O preço de retalho deve ser superior a zero.")]
    public decimal PrecoRetalho { get; set; }

    [Range(0, 100000, ErrorMessage = "O peso deve estar entre 0 e 100000 gramas.")]
    public int PesoGramas { get; set; } = 0;

    public bool PermitePersonalizacao { get; set; } = true;

    [Range(0, int.MaxValue, ErrorMessage = "O stock inicial não pode ser negativo.")]
    public int StockAtual { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "O stock mínimo não pode ser negativo.")]
    public int StockMinimo { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Deve indicar uma categoria válida.")]
    public int CategoriaId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Deve indicar um fornecedor válido.")]
    public int FornecedorId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PrecoGrosso < PrecoAquisicao)
            yield return new ValidationResult(
                "O preço por grosso não deve ser inferior ao preço de aquisição.",
                new[] { nameof(PrecoGrosso) });

        if (PrecoRetalho < PrecoGrosso)
            yield return new ValidationResult(
                "O preço de retalho não deve ser inferior ao preço por grosso.",
                new[] { nameof(PrecoRetalho) });
    }
}

public class AtualizarProdutoDto : IValidatableObject
{
    [Required(ErrorMessage = "O nome do produto é obrigatório.")]
    [MaxLength(150, ErrorMessage = "O nome não pode exceder 150 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    [Range(0.01, 999999, ErrorMessage = "O preço de aquisição deve ser superior a zero.")]
    public decimal PrecoAquisicao { get; set; }

    [Range(0.01, 999999, ErrorMessage = "O preço por grosso deve ser superior a zero.")]
    public decimal PrecoGrosso { get; set; }

    [Range(0.01, 999999, ErrorMessage = "O preço de retalho deve ser superior a zero.")]
    public decimal PrecoRetalho { get; set; }

    [Range(0, 100000, ErrorMessage = "O peso deve estar entre 0 e 100000 gramas.")]
    public int PesoGramas { get; set; } = 0;

    public bool PermitePersonalizacao { get; set; } = true;

    [Range(0, int.MaxValue, ErrorMessage = "O stock mínimo não pode ser negativo.")]
    public int StockMinimo { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Deve indicar uma categoria válida.")]
    public int CategoriaId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Deve indicar um fornecedor válido.")]
    public int FornecedorId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PrecoGrosso < PrecoAquisicao)
            yield return new ValidationResult(
                "O preço por grosso não deve ser inferior ao preço de aquisição.",
                new[] { nameof(PrecoGrosso) });

        if (PrecoRetalho < PrecoGrosso)
            yield return new ValidationResult(
                "O preço de retalho não deve ser inferior ao preço por grosso.",
                new[] { nameof(PrecoRetalho) });
    }
}