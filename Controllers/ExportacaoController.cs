using System.Text;
using GestaoStocksLojaApi.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "ApenasAdmin")]
public class ExportacaoController : ControllerBase
{
    private readonly AppDbContext _context;

    public ExportacaoController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Exporta o inventário atual de produtos (incluindo custos, margens, peso e alertas de stock) em CSV.
    /// </summary>
    [HttpGet("produtos-csv")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportarProdutosCsv(CancellationToken ct = default)
    {
        var produtos = await _context.Produtos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Fornecedor)
            .OrderBy(p => p.Nome)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("Id;Referencia;Nome;Categoria;Fornecedor;PesoGramas;PermitePersonalizacao;PrecoAquisicao;CustoPersonalizacao;PrecoGrosso;PrecoRetalho;MargemGrosso;MargemRetalho;StockAtual;StockMinimo;AlertaStockBaixo");

        foreach (var p in produtos)
        {
            string alerta = p.StockBaixo ? "SIM" : "NAO";
            string personalizavel = p.PermitePersonalizacao ? "SIM" : "NAO";

            sb.AppendLine(
                $"{p.Id};" +
                $"{EscaparCsv(p.Referencia)};" +
                $"{EscaparCsv(p.Nome)};" +
                $"{EscaparCsv(p.Categoria?.Nome)};" +
                $"{EscaparCsv(p.Fornecedor?.Nome)};" +
                $"{p.PesoGramas};" +
                $"{personalizavel};" +
                $"{p.PrecoAquisicao:F2};" +
                $"{p.CustoPersonalizacao:F2};" +
                $"{p.PrecoGrosso:F2};" +
                $"{p.PrecoRetalho:F2};" +
                $"{p.MargemGrosso:F2};" +
                $"{p.MargemRetalho:F2};" +
                $"{p.StockAtual};" +
                $"{p.StockMinimo};" +
                $"{alerta}");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"inventario_produtos_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    /// <summary>
    /// Exporta o histórico unificado de vendas e reposições em CSV, com filtro por período rápido ou datas.
    /// </summary>
    [HttpGet("historico-csv")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportarHistoricoCsv(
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

        var queryVendas = _context.Vendas
            .AsNoTracking()
            .Include(v => v.Produto)
            .Include(v => v.Cliente)
            .AsQueryable();

        var queryReposicoes = _context.Reposicoes
            .AsNoTracking()
            .Include(r => r.Produto)
            .Include(r => r.Fornecedor)
            .AsQueryable();

        if (dataInicio.HasValue)
        {
            var inicioUtc = DateTime.SpecifyKind(dataInicio.Value.Date, DateTimeKind.Utc);
            queryVendas = queryVendas.Where(v => v.DataVenda >= inicioUtc);
            queryReposicoes = queryReposicoes.Where(r => r.DataReposicao >= inicioUtc);
        }

        if (dataFim.HasValue)
        {
            var fimUtc = DateTime.SpecifyKind(dataFim.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            queryVendas = queryVendas.Where(v => v.DataVenda <= fimUtc);
            queryReposicoes = queryReposicoes.Where(r => r.DataReposicao <= fimUtc);
        }

        var vendas = await queryVendas
            .Select(v => new
            {
                Data = v.DataVenda,
                Tipo = $"Venda ({v.TipoVenda})",
                Referencia = v.Produto != null ? v.Produto.Referencia : "",
                Artigo = v.Produto != null ? v.Produto.Nome : "",
                Entidade = v.Cliente != null ? v.Cliente.Nome : "Consumidor Final",
                Quantidade = -v.Quantidade,
                Valor = v.ValorTotal
            })
            .ToListAsync(ct);

        var reposicoes = await queryReposicoes
            .Select(r => new
            {
                Data = r.DataReposicao,
                Tipo = "Reposição",
                Referencia = r.Produto != null ? r.Produto.Referencia : "",
                Artigo = r.Produto != null ? r.Produto.Nome : "",
                Entidade = r.Fornecedor != null ? r.Fornecedor.Nome : "",
                Quantidade = r.Quantidade,
                Valor = r.CustoUnitario * r.Quantidade
            })
            .ToListAsync(ct);

        var movimentos = vendas.Concat(reposicoes)
            .OrderByDescending(m => m.Data)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("Data;TipoMovimento;Referencia;Artigo;Entidade;Quantidade;ValorTotal");

        foreach (var m in movimentos)
        {
            sb.AppendLine(
                $"{m.Data:yyyy-MM-dd HH:mm:ss};" +
                $"{EscaparCsv(m.Tipo)};" +
                $"{EscaparCsv(m.Referencia)};" +
                $"{EscaparCsv(m.Artigo)};" +
                $"{EscaparCsv(m.Entidade)};" +
                $"{m.Quantidade};" +
                $"{m.Valor:F2}");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"historico_movimentos_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    /// <summary>
    /// Exporta todas as encomendas online (incluindo personalizações, portes CTT e sinais MB WAY) em CSV.
    /// </summary>
    [HttpGet("encomendas-csv")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportarEncomendasCsv(
        [FromQuery] DateTime? dataInicio = null,
        [FromQuery] DateTime? dataFim = null,
        CancellationToken ct = default)
    {
        var query = _context.Encomendas
            .AsNoTracking()
            .Include(e => e.Itens).ThenInclude(i => i.Produto)
            .AsQueryable();

        if (dataInicio.HasValue)
        {
            var inicioUtc = DateTime.SpecifyKind(dataInicio.Value.Date, DateTimeKind.Utc);
            query = query.Where(e => e.CriadaEmUtc >= inicioUtc);
        }

        if (dataFim.HasValue)
        {
            var fimUtc = DateTime.SpecifyKind(dataFim.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            query = query.Where(e => e.CriadaEmUtc <= fimUtc);
        }

        var encomendas = await query
            .OrderByDescending(e => e.CriadaEmUtc)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("Id;DataCriacao;ExpiraEm;Estado;CanalOrigem;NomeCliente;TelemovelMbWay;EmailCliente;CodigoPostal;MoradaEnvio;SubtotalArtigos;AcrescimoPersonalizacao;PortesCtt;TotalEncomenda;ValorSinal50;ValidadaPor;Artigos");

        foreach (var e in encomendas)
        {
            var resumoArtigos = string.Join(" | ", e.Itens.Select(i =>
            {
                var nome = i.Produto?.Nome ?? $"Produto#{i.ProdutoId}";
                var pers = i.ComDesignPersonalizado ? " [Personalizado +20%]" : "";
                return $"{i.Quantidade}x {nome}{pers}";
            }));

            sb.AppendLine(
                $"{e.Id};" +
                $"{e.CriadaEmUtc:yyyy-MM-dd HH:mm:ss};" +
                $"{e.ExpiraEmUtc:yyyy-MM-dd HH:mm:ss};" +
                $"{EscaparCsv(e.Estado.ToString())};" +
                $"{EscaparCsv(e.CanalOrigem)};" +
                $"{EscaparCsv(e.NomeCliente)};" +
                $"{EscaparCsv(e.TelemovelMbWay)};" +
                $"{EscaparCsv(e.EmailCliente)};" +
                $"{EscaparCsv(e.CodigoPostal)};" +
                $"{EscaparCsv(e.MoradaEnvio)};" +
                $"{e.SubtotalArtigos:F2};" +
                $"{e.AcrescimoPersonalizacao:F2};" +
                $"{e.PortesCtt:F2};" +
                $"{e.TotalEncomenda:F2};" +
                $"{e.ValorSinal50:F2};" +
                $"{EscaparCsv(e.ValidadaPorUtilizador)};" +
                $"{EscaparCsv(resumoArtigos)}");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"encomendas_loja_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    private static string EscaparCsv(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
            return "\"\"";

        return $"\"{valor.Replace("\"", "\"\"")}\"";
    }
}