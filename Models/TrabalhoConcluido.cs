using System.ComponentModel.DataAnnotations;

namespace GestaoStocksLojaApi.Models;

public class TrabalhoConcluido
{
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string Titulo { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Descricao { get; set; }

    [Required, MaxLength(300)]
    public string ImagemUrl { get; set; } = string.Empty;

    public DateTime DataPublicacaoUtc { get; set; } = DateTime.UtcNow;
}