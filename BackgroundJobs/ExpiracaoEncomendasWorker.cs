using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.BackgroundJobs;

public class ExpiracaoEncomendasWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiracaoEncomendasWorker> _logger;

    public ExpiracaoEncomendasWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<ExpiracaoEncomendasWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Worker de expiração de encomendas (48h) iniciado.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessarExpiracoesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao processar encomendas expiradas após 48h.");
            }

            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }

    private async Task ProcessarExpiracoesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var agora = DateTime.UtcNow;

        var encomendasExpiradas = await db.Encomendas
            .Include(e => e.Itens)
            .ThenInclude(i => i.Produto)
            .Where(e => e.Estado == EstadoEncomenda.AguardaSinal50 && e.ExpiraEmUtc <= agora)
            .ToListAsync(ct);

        if (encomendasExpiradas.Count == 0)
            return;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        try
        {
            foreach (var encomenda in encomendasExpiradas)
            {
                foreach (var item in encomenda.Itens)
                {
                    if (item.Produto != null)
                    {
                        item.Produto.StockAtual += item.Quantidade;
                    }
                }

                encomenda.Estado = EstadoEncomenda.ExpiradaStockReposto;

                _logger.LogInformation(
                    "Encomenda {EncomendaId} expirada após 48h sem pagamento/validação. Stock reposto.",
                    encomenda.Id);
            }

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}