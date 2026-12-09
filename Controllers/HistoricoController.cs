using GestaoStocksLojaApi.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
[Authorize(Policy = "EquipaLoja")]
public class HistoricoController : ControllerBase
{
    private readonly AppDbContext _context;

    public HistoricoController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Consulta o histórico cronológico unificado de vendas, reposições e encomendas da loja.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<object>>> GetAll(
        [FromQuery] DateTime? dataInicio = null,
        [FromQuery] DateTime? dataFim = null,
        [FromQuery] int? produtoId = null,
        CancellationToken ct = default)
    {
        DateTime? inicioUtc = dataInicio.HasValue
            ? DateTime.SpecifyKind(dataInicio.Value.Date, DateTimeKind.Utc)
            : null;

        DateTime? fimUtc = dataFim.HasValue
            ? DateTime.SpecifyKind(dataFim.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc)
            : null;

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

        var encomendasQuery = _context.Encomendas
            .AsNoTracking()
            .Include(e => e.Itens)
            .AsQueryable();

        if (inicioUtc.HasValue)
        {
            vendasQuery = vendasQuery.Where(v => v.DataVenda >= inicioUtc.Value);
            reposicoesQuery = reposicoesQuery.Where(r => r.DataReposicao >= inicioUtc.Value);
            encomendasQuery = encomendasQuery.Where(e => e.CriadaEmUtc >= inicioUtc.Value);
        }

        if (fimUtc.HasValue)
        {
            vendasQuery = vendasQuery.Where(v => v.DataVenda <= fimUtc.Value);
            reposicoesQuery = reposicoesQuery.Where(r => r.DataReposicao <= fimUtc.Value);
            encomendasQuery = encomendasQuery.Where(e => e.CriadaEmUtc <= fimUtc.Value);
        }

        if (produtoId.HasValue)
        {
            vendasQuery = vendasQuery.Where(v => v.ProdutoId == produtoId.Value);
            reposicoesQuery = reposicoesQuery.Where(r => r.ProdutoId == produtoId.Value);
            encomendasQuery = encomendasQuery.Where(e => e.Itens.Any(i => i.ProdutoId == produtoId.Value));
        }

        var vendas = await vendasQuery
            .Select(v => new RegistoHistorico(
                v.DataVenda,
                $"Venda ({v.TipoVenda})",
                v.Produto != null ? v.Produto.Referencia : string.Empty,
                v.Produto != null ? v.Produto.Nome : string.Empty,
                v.Cliente != null ? v.Cliente.Nome : "Consumidor Final",
                -v.Quantidade,
                v.ValorTotal
            ))
            .ToListAsync(ct);

        var reposicoes = await reposicoesQuery
            .Select(r => new RegistoHistorico(
                r.DataReposicao,
                "Reposição",
                r.Produto != null ? r.Produto.Referencia : string.Empty,
                r.Produto != null ? r.Produto.Nome : string.Empty,
                r.Fornecedor != null ? r.Fornecedor.Nome : "Fornecedor",
                r.Quantidade,
                r.CustoUnitario * r.Quantidade
            ))
            .ToListAsync(ct);

        var encomendas = await encomendasQuery
            .Select(e => new RegistoHistorico(
                e.CriadaEmUtc,
                $"Encomenda ({e.Estado})",
                e.Id.ToString().Substring(0, 8).ToUpper(),
                $"Loja Online ({e.CanalOrigem})",
                e.NomeCliente,
                -e.Itens.Sum(i => i.Quantidade),
                e.TotalEncomenda
            ))
            .ToListAsync(ct);

        var resultado = vendas
            .Concat(reposicoes)
            .Concat(encomendas)
            .OrderByDescending(r => r.DataUtc)
            .ToList();

        return Ok(resultado);
    }

    private sealed record RegistoHistorico(
        DateTime DataUtc,
        string TipoMovimento,
        string Referencia,
        string Descricao,
        string Entidade,
        int VariacaoStock,
        decimal ValorTotal
    );
}