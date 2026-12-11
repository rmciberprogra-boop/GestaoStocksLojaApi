using GestaoStocksLojaApi.Models.Enums;

namespace GestaoStocksLojaApi.DTOs;

public record ItemPedidoLojaDto(
    int ProdutoId,
    int Quantidade,
    bool ComDesignPersonalizado,
    string? NotasPersonalizacao,
    string? ChaveFicheiroArte
);

public record CriarEncomendaLojaDto(
    string NomeCliente,
    string TelemovelMbWay,
    string EmailCliente,
    string MoradaEnvio,
    string CodigoPostal,
    string? CanalOrigem,
    List<ItemPedidoLojaDto> Itens,
    bool LevantamentoEmMao = false
);

public record RespostaEncomendaCriadaDto(
    Guid EncomendaId,
    EstadoEncomenda Estado,
    decimal SubtotalArtigos,
    decimal AcrescimoPersonalizacao,
    decimal PortesCtt,
    decimal TotalEncomenda,
    decimal ValorSinal50,
    DateTime CriadaEmUtc,
    DateTime ExpiraEmUtc,
    string InstrucoesMbWay
);