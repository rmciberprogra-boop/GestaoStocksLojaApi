using System.ComponentModel.DataAnnotations;

namespace GestaoStocksLojaApi.Models;

public class DesignPersonalizacao
{
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string Titulo { get; set; } = string.Empty;

    [MaxLength(80)]
    public string? Categoria { get; set; }

    [Required, MaxLength(300)]
    public string ImagemUrl { get; set; } = string.Empty;

    public bool Ativo { get; set; } = true;

    public DateTime CriadoEmUtc { get; set; } = DateTime.UtcNow;
}