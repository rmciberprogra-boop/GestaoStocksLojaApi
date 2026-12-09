using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.BackgroundJobs;

public class ExpiracaoEncomendasWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiracaoEncomendasWorker> _logger;

    public ExpiracaoEncomendasWorker(IServiceScopeFactory scopeFactory, ILogger<ExpiracaoEncomendasWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));

        while (!stoppingToken.IsCancellationRequested &&
               await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessarEncomendasExpiradasAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro inesperado ao processar encomendas expiradas após 48 horas.");
            }
        }
    }

    private async Task ProcessarEncomendasExpiradasAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var agoraUtc = DateTime.UtcNow;

        var expiradas = await context.Encomendas
            .Include(e => e.Itens)
            .Where(e =>
                (e.Estado == EstadoEncomenda.AguardaSinal50 || e.Estado == EstadoEncomenda.SinalPagoAguardaValidacao)
                && e.ExpiraEmUtc <= agoraUtc)
            .OrderBy(e => e.ExpiraEmUtc)
            .Take(50)
            .ToListAsync(ct);

        if (expiradas.Count == 0)
            return;

        foreach (var encomenda in expiradas)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(ct);

            try
            {
                foreach (var item in encomenda.Itens)
                {
                    var produto = await context.Produtos.FirstOrDefaultAsync(p => p.Id == item.ProdutoId, ct);
                    if (produto is not null)
                    {
                        produto.StockAtual += item.Quantidade;
                    }
                }

                encomenda.Estado = EstadoEncomenda.ExpiradaStockReposto;

                await context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                _logger.LogInformation(
                    "Encomenda {EncomendaId} expirada (>48h). Stock reposto para {Cliente} ({Email}).",
                    encomenda.Id, encomenda.NomeCliente, encomenda.EmailCliente);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(ct);
                _logger.LogError(ex, "Falha ao repor stock da encomenda expirada {EncomendaId}.", encomenda.Id);
            }
        }
    }
}