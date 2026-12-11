using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using GestaoStocksLojaApi.Models.Enums;

namespace GestaoStocksLojaApi.Models;

public class Encomenda
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required(ErrorMessage = "O nome do cliente é obrigatório.")]
    [MaxLength(150)]
    public string NomeCliente { get; set; } = string.Empty;

    [Required(ErrorMessage = "O telemóvel MB WAY é obrigatório.")]
    [MaxLength(20)]
    public string TelemovelMbWay { get; set; } = string.Empty;

    [Required(ErrorMessage = "O e-mail é obrigatório.")]
    [EmailAddress]
    [MaxLength(150)]
    public string EmailCliente { get; set; } = string.Empty;

    [Required(ErrorMessage = "A morada de envio é obrigatória.")]
    [MaxLength(300)]
    public string MoradaEnvio { get; set; } = string.Empty;

    [Required(ErrorMessage = "O código postal é obrigatório.")]
    [MaxLength(15)]
    public string CodigoPostal { get; set; } = string.Empty;

    // Guarda se veio do Instagram, TikTok, WhatsApp ou direto
    [MaxLength(50)]
    public string CanalOrigem { get; set; } = "direto";

    // Valores financeiros com 2 casas decimais exatas (numeric(18,2))
    [Column(TypeName = "numeric(18,2)")]
    public decimal SubtotalArtigos { get; set; }

    [Column(TypeName = "numeric(18,2)")]
    public decimal AcrescimoPersonalizacao { get; set; }

    [Column(TypeName = "numeric(18,2)")]
    public decimal PortesCtt { get; set; }

    [Column(TypeName = "numeric(18,2)")]
    public decimal TotalEncomenda { get; set; }

    [Column(TypeName = "numeric(18,2)")]
    public decimal ValorSinal50 { get; set; }

    public EstadoEncomenda Estado { get; set; } = EstadoEncomenda.AguardaSinal50;

    public DateTime CriadaEmUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiraEmUtc { get; set; } = DateTime.UtcNow.AddHours(48);

    public DateTime? ValidadaEmUtc { get; set; }

    [MaxLength(100)]
    public string? ValidadaPorUtilizador { get; set; }

    [MaxLength(40)]
    public string? CodigoRastreioCtt { get; set; }

    // Lista de artigos incluídos nesta encomenda
    public ICollection<ItemEncomenda> Itens { get; set; } = new List<ItemEncomenda>();
}