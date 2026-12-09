using System.ComponentModel.DataAnnotations;

namespace GestaoStocksLojaApi.Models;

public class UtilizadorLoja
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Nome { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    // Valores aceites: "Admin" ou "Funcionaria"
    [Required]
    [MaxLength(30)]
    public string Perfil { get; set; } = "Funcionaria";

    public bool Ativo { get; set; } = true;

    public DateTime CriadoEmUtc { get; set; } = DateTime.UtcNow;
}