using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.DTOs;
using GestaoStocksLojaApi.Models;
using GestaoStocksLojaApi.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Services;

public class EncomendaService
{
    private const decimal TaxaPersonalizacao = 0.20m;
    private const decimal PercentagemSinal = 0.50m;

    private readonly AppDbContext _context;
    private readonly ILogger<EncomendaService> _logger;

    public EncomendaService(AppDbContext context, ILogger<EncomendaService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<RespostaEncomendaCriadaDto> CriarEncomendaAsync(CriarEncomendaLojaDto dto, CancellationToken ct = default)
    {
        if (dto.Itens is null || dto.Itens.Count == 0)
            throw new ArgumentException("A encomenda deve conter pelo menos um artigo.");

        if (string.IsNullOrWhiteSpace(dto.NomeCliente) ||
            string.IsNullOrWhiteSpace(dto.TelemovelMbWay) ||
            string.IsNullOrWhiteSpace(dto.EmailCliente) ||
            string.IsNullOrWhiteSpace(dto.MoradaEnvio) ||
            string.IsNullOrWhiteSpace(dto.CodigoPostal))
            throw new ArgumentException("Preencha todos os dados obrigatórios do cliente e da morada.");

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        try
        {
            var idsProdutos = dto.Itens.Select(i => i.ProdutoId).Distinct().ToList();
            var produtos = await _context.Produtos
                .Where(p => idsProdutos.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, ct);

            var agora = DateTime.UtcNow;
            var encomenda = new Encomenda
            {
                Id = Guid.NewGuid(),
                NomeCliente = dto.NomeCliente.Trim(),
                TelemovelMbWay = dto.TelemovelMbWay.Trim(),
                EmailCliente = dto.EmailCliente.Trim(),
                MoradaEnvio = dto.MoradaEnvio.Trim(),
                CodigoPostal = dto.CodigoPostal.Trim(),
                CanalOrigem = string.IsNullOrWhiteSpace(dto.CanalOrigem)
                    ? "direto"
                    : dto.CanalOrigem.Trim().ToLowerInvariant(),
                Estado = EstadoEncomenda.AguardaSinal50,
                CriadaEmUtc = agora,
                ExpiraEmUtc = agora.AddHours(48)
            };

            decimal subtotalBase = 0m;
            decimal totalAcrescimo = 0m;
            int pesoTotalGramas = 0;

            foreach (var itemDto in dto.Itens)
            {
                if (itemDto.Quantidade <= 0)
                    throw new ArgumentException("A quantidade de cada artigo tem de ser superior a zero.");

                if (!produtos.TryGetValue(itemDto.ProdutoId, out var produto))
                    throw new KeyNotFoundException($"Produto com ID {itemDto.ProdutoId} não encontrado.");

                if (itemDto.ComDesignPersonalizado && !produto.PermitePersonalizacao)
                    throw new InvalidOperationException($"O produto '{produto.Nome}' não permite personalização.");

                if (produto.StockAtual < itemDto.Quantidade)
                    throw new InvalidOperationException(
                        $"Stock insuficiente para '{produto.Nome}'. Disponível: {produto.StockAtual}, pedido: {itemDto.Quantidade}.");

                // Reserva imediata de stock dentro da transação
                produto.StockAtual -= itemDto.Quantidade;

                decimal precoBase = produto.PrecoRetalho > 0 ? produto.PrecoRetalho : produto.PrecoAquisicao;
                decimal linhaSubtotal = precoBase * itemDto.Quantidade;
                decimal linhaAcrescimo = itemDto.ComDesignPersonalizado
                    ? Math.Round(linhaSubtotal * TaxaPersonalizacao, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                subtotalBase += linhaSubtotal;
                totalAcrescimo += linhaAcrescimo;
                pesoTotalGramas += produto.PesoGramas * itemDto.Quantidade;

                encomenda.Itens.Add(new ItemEncomenda
                {
                    ProdutoId = produto.Id,
                    Quantidade = itemDto.Quantidade,
                    ComDesignPersonalizado = itemDto.ComDesignPersonalizado,
                    NotasPersonalizacao = string.IsNullOrWhiteSpace(itemDto.NotasPersonalizacao)
                        ? null
                        : itemDto.NotasPersonalizacao.Trim(),
                    ChaveFicheiroArte = string.IsNullOrWhiteSpace(itemDto.ChaveFicheiroArte)
                        ? null
                        : itemDto.ChaveFicheiroArte.Trim(),
                    PrecoUnitarioAplicado = precoBase,
                    PesoUnitarioGramas = produto.PesoGramas
                });
            }

            encomenda.SubtotalArtigos = Math.Round(subtotalBase, 2, MidpointRounding.AwayFromZero);
            encomenda.AcrescimoPersonalizacao = Math.Round(totalAcrescimo, 2, MidpointRounding.AwayFromZero);
            encomenda.PortesCtt = dto.LevantamentoEmMao
                ? 0.00m
                : CalcularPortesCttPorPeso(pesoTotalGramas);
            encomenda.TotalEncomenda = Math.Round(
                encomenda.SubtotalArtigos + encomenda.AcrescimoPersonalizacao + encomenda.PortesCtt,
                2,
                MidpointRounding.AwayFromZero);
            encomenda.ValorSinal50 = Math.Round(
                encomenda.TotalEncomenda * PercentagemSinal,
                2,
                MidpointRounding.AwayFromZero);

            _context.Encomendas.Add(encomenda);
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            _logger.LogInformation(
                "Encomenda {EncomendaId} criada (origem: {CanalOrigem}, recolha atelier: {RecolhaAtelier}, total: {Total}€, sinal 50%: {Sinal}€).",
                encomenda.Id, encomenda.CanalOrigem, dto.LevantamentoEmMao, encomenda.TotalEncomenda, encomenda.ValorSinal50);

            var referenciaCurta = encomenda.Id.ToString("N")[..8].ToUpperInvariant();
            return new RespostaEncomendaCriadaDto(
                encomenda.Id,
                encomenda.Estado,
                encomenda.SubtotalArtigos,
                encomenda.AcrescimoPersonalizacao,
                encomenda.PortesCtt,
                encomenda.TotalEncomenda,
                encomenda.ValorSinal50,
                encomenda.CriadaEmUtc,
                encomenda.ExpiraEmUtc,
                $"Envie {encomenda.ValorSinal50:F2} € por MB WAY com a referência {referenciaCurta} nas próximas 48 horas."
            );
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            throw new InvalidOperationException(
                "Outro cliente reservou stock em simultâneo. Tente novamente.");
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task MarcarSinalPagoParaValidacaoAsync(Guid encomendaId, CancellationToken ct = default)
    {
        var encomenda = await _context.Encomendas.FirstOrDefaultAsync(e => e.Id == encomendaId, ct)
            ?? throw new KeyNotFoundException("Encomenda não encontrada.");

        if (encomenda.Estado == EstadoEncomenda.ExpiradaStockReposto)
            throw new InvalidOperationException("Esta encomenda já expirou após 48 horas e o stock foi reposto.");

        if (encomenda.Estado != EstadoEncomenda.AguardaSinal50)
            throw new InvalidOperationException($"Não é possível marcar sinal pago no estado '{encomenda.Estado}'.");

        encomenda.Estado = EstadoEncomenda.SinalPagoAguardaValidacao;
        await _context.SaveChangesAsync(ct);
    }

    public async Task ValidarEncomendaPelaEquipaAsync(Guid encomendaId, string utilizadorEquipa, CancellationToken ct = default)
    {
        var encomenda = await _context.Encomendas.FirstOrDefaultAsync(e => e.Id == encomendaId, ct)
            ?? throw new KeyNotFoundException("Encomenda não encontrada.");

        if (encomenda.Estado == EstadoEncomenda.ExpiradaStockReposto)
            throw new InvalidOperationException("A encomenda já expirou às 48 horas e o stock foi reposto.");

        if (encomenda.Estado is not (EstadoEncomenda.AguardaSinal50 or EstadoEncomenda.SinalPagoAguardaValidacao))
            throw new InvalidOperationException($"A encomenda no estado '{encomenda.Estado}' não pode ser validada.");

        encomenda.Estado = EstadoEncomenda.ValidadaEmProducao;
        encomenda.ValidadaEmUtc = DateTime.UtcNow;
        encomenda.ValidadaPorUtilizador = string.IsNullOrWhiteSpace(utilizadorEquipa) ? "Equipa" : utilizadorEquipa.Trim();

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Encomenda {EncomendaId} validada por {Utilizador}.", encomendaId, encomenda.ValidadaPorUtilizador);
    }

    public static decimal CalcularPortesCttPorPeso(int pesoGramas) => pesoGramas switch
    {
        <= 0 => 0.00m,
        <= 500 => 4.20m,
        <= 2000 => 6.50m,
        <= 5000 => 9.90m,
        _ => 14.50m
    };
}