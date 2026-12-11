using GestaoStocksLojaApi.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
[Authorize(Policy = "ApenasAdmin")]
public class HistoricoController : ControllerBase
{
    private readonly AppDbContext _context;

    public HistoricoController(AppDbContext context)
    {
        _context = context;
    }

    public record MovimentoHistoricoDto(
        int Id,
        DateTime DataUtc,
        string TipoMovimento,
        string Descricao,
        string Referencia,
        string Entidade,
        int VariacaoStock,
        decimal ValorTotal
    );

    /// <summary>
    /// Consulta o histórico unificado de vendas e reposições (Exclusivo Admin),
    /// com filtro por período rápido ("hoje", "semana", "mes", "ultimos30dias", "ano") ou intervalo de datas.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<MovimentoHistoricoDto>>> GetHistorico(
        [FromQuery] string? periodo = null,
        [FromQuery] DateTime? dataInicio = null,
        [FromQuery] DateTime? dataFim = null,
        [FromQuery] string? tipo = null,
        [FromQuery] int? produtoId = null,
        CancellationToken ct = default)
    {
        var agora = DateTime.UtcNow;

        if (!dataInicio.HasValue && !string.IsNullOrWhiteSpace(periodo))
        {
            dataInicio = periodo.Trim().ToLowerInvariant() switch
            {
                "hoje" => agora.Date,
                "semana" => agora.Date.AddDays(-7),
                "mes" => new DateTime(agora.Year, agora.Month, 1, 0, 0, 0, DateTimeKind.Utc),
                "ultimos30dias" => agora.Date.AddDays(-30),
                "ano" => new DateTime(agora.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                _ => null
            };
            dataFim ??= agora;
        }

        var vendasQuery = _context.Vendas
            .AsNoTracking()
            .Include(v => v.Produto)
            .Include(v => v.Cliente)
            .AsQueryable();

        var reposicoesQuery = _context.Reposicoes
            .AsNoTracking()
            .Include(r => r.Produto)
            .Include(r => r.Fornecedor)
            .AsQueryable();

        if (produtoId.HasValue)
        {
            vendasQuery = vendasQuery.Where(v => v.ProdutoId == produtoId.Value);
            reposicoesQuery = reposicoesQuery.Where(r => r.ProdutoId == produtoId.Value);
        }

        if (dataInicio.HasValue)
        {
            var inicioUtc = DateTime.SpecifyKind(dataInicio.Value.Date, DateTimeKind.Utc);
            vendasQuery = vendasQuery.Where(v => v.DataVenda >= inicioUtc);
            reposicoesQuery = reposicoesQuery.Where(r => r.DataReposicao >= inicioUtc);
        }

        if (dataFim.HasValue)
        {
            var fimUtc = DateTime.SpecifyKind(dataFim.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            vendasQuery = vendasQuery.Where(v => v.DataVenda <= fimUtc);
            reposicoesQuery = reposicoesQuery.Where(r => r.DataReposicao <= fimUtc);
        }

        var listaMovimentos = new List<MovimentoHistoricoDto>();

        if (!string.Equals(tipo, "reposicao", StringComparison.OrdinalIgnoreCase))
        {
            var vendas = await vendasQuery
                .Select(v => new MovimentoHistoricoDto(
                    v.Id,
                    v.DataVenda,
                    $"Venda ({v.TipoVenda})",
                    v.Produto != null ? v.Produto.Nome : string.Empty,
                    v.Produto != null ? v.Produto.Referencia : string.Empty,
                    v.Cliente != null ? $"Cliente: {v.Cliente.Nome}" : "Cliente: Consumidor Final",
                    -v.Quantidade,
                    v.ValorTotal
                ))
                .ToListAsync(ct);

            listaMovimentos.AddRange(vendas);
        }

        if (!string.Equals(tipo, "venda", StringComparison.OrdinalIgnoreCase))
        {
            var reposicoes = await reposicoesQuery
                .Select(r => new MovimentoHistoricoDto(
                    r.Id,
                    r.DataReposicao,
                    "Reposição",
                    r.Produto != null ? r.Produto.Nome : string.Empty,
                    r.Produto != null ? r.Produto.Referencia : string.Empty,
                    r.Fornecedor != null ? $"Fornecedor: {r.Fornecedor.Nome}" : "Fornecedor: N/D",
                    r.Quantidade,
                    r.CustoUnitario * r.Quantidade
                ))
                .ToListAsync(ct);

            listaMovimentos.AddRange(reposicoes);
        }

        var resultadoOrdenado = listaMovimentos
            .OrderByDescending(m => m.DataUtc)
            .ToList();

        return Ok(resultadoOrdenado);
    }

    /// <summary>
    /// Devolve o resumo financeiro agregado (Total Vendas, Total Reposições e Saldo) para um período.
    /// </summary>
    [HttpGet("resumo")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetResumoFinanceiro(
        [FromQuery] string? periodo = null,
        [FromQuery] DateTime? dataInicio = null,
        [FromQuery] DateTime? dataFim = null,
        CancellationToken ct = default)
    {
        var agora = DateTime.UtcNow;

        if (!dataInicio.HasValue && !string.IsNullOrWhiteSpace(periodo))
        {
            dataInicio = periodo.Trim().ToLowerInvariant() switch
            {
                "hoje" => agora.Date,
                "semana" => agora.Date.AddDays(-7),
                "mes" => new DateTime(agora.Year, agora.Month, 1, 0, 0, 0, DateTimeKind.Utc),
                "ultimos30dias" => agora.Date.AddDays(-30),
                "ano" => new DateTime(agora.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                _ => null
            };
            dataFim ??= agora;
        }

        var vendasQuery = _context.Vendas.AsNoTracking().AsQueryable();
        var reposicoesQuery = _context.Reposicoes.AsNoTracking().AsQueryable();

        if (dataInicio.HasValue)
        {
            var inicioUtc = DateTime.SpecifyKind(dataInicio.Value.Date, DateTimeKind.Utc);
            vendasQuery = vendasQuery.Where(v => v.DataVenda >= inicioUtc);
            reposicoesQuery = reposicoesQuery.Where(r => r.DataReposicao >= inicioUtc);
        }

        if (dataFim.HasValue)
        {
            var fimUtc = DateTime.SpecifyKind(dataFim.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            vendasQuery = vendasQuery.Where(v => v.DataVenda <= fimUtc);
            reposicoesQuery = reposicoesQuery.Where(r => r.DataReposicao <= fimUtc);
        }

        decimal totalVendas = await vendasQuery.SumAsync(v => (decimal?)v.ValorTotal, ct) ?? 0m;
        decimal totalReposicoes = await reposicoesQuery.SumAsync(r => (decimal?)(r.CustoUnitario * r.Quantidade), ct) ?? 0m;

        return Ok(new
        {
            Periodo = periodo ?? "personalizado",
            DataInicio = dataInicio,
            DataFim = dataFim,
            TotalVendas = totalVendas,
            TotalReposicoes = totalReposicoes,
            SaldoLiquido = totalVendas - totalReposicoes
        });
    }
}