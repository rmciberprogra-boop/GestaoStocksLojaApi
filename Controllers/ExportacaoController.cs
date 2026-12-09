using System.Globalization;
using System.Text;
using GestaoStocksLojaApi.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "EquipaLoja")]
public class ExportacaoController : ControllerBase
{
    private readonly AppDbContext _context;

    public ExportacaoController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Exporta o inventário atual de produtos para ficheiro CSV codificado em UTF-8 com BOM.
    /// </summary>
    [HttpGet("produtos-csv")]
    public async Task<IActionResult> ExportarProdutosCsv(CancellationToken ct)
    {
        var produtos = await _context.Produtos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Fornecedor)
            .OrderBy(p => p.Nome)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("Id;Referencia;Nome;Categoria;Fornecedor;PrecoAquisicao;PrecoGrosso;PrecoRetalho;PesoGramas;PermitePersonalizacao;StockAtual;StockMinimo");

        foreach (var p in produtos)
        {
            sb.AppendLine(string.Join(";",
                p.Id,
                EscaparCsv(p.Referencia),
                EscaparCsv(p.Nome),
                EscaparCsv(p.Categoria?.Nome),
                EscaparCsv(p.Fornecedor?.Nome),
                p.PrecoAquisicao.ToString("F2", CultureInfo.InvariantCulture),
                p.PrecoGrosso.ToString("F2", CultureInfo.InvariantCulture),
                p.PrecoRetalho.ToString("F2", CultureInfo.InvariantCulture),
                p.PesoGramas,
                p.PermitePersonalizacao ? "Sim" : "Nao",
                p.StockAtual,
                p.StockMinimo
            ));
        }

        return GerarFicheiroCsv(sb.ToString(), $"inventario_produtos_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    /// <summary>
    /// Exporta o histórico unificado (Vendas, Reposições e Encomendas) com filtro opcional por data e cliente.
    /// </summary>
    [HttpGet("historico-csv")]
    public async Task<IActionResult> ExportarHistoricoCsv(
        [FromQuery] DateTime? dataInicio,
        [FromQuery] DateTime? dataFim,
        [FromQuery] int? clienteId,
        [FromQuery] string? cliente,
        CancellationToken ct)
    {
        var (inicioUtc, fimUtc) = NormalizarIntervaloDatas(dataInicio, dataFim);
        var termoCliente = cliente?.Trim();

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

        if (clienteId.HasValue || !string.IsNullOrWhiteSpace(termoCliente))
        {
            reposicoesQuery = reposicoesQuery.Where(_ => false);

            if (clienteId.HasValue)
            {
                vendasQuery = vendasQuery.Where(v => v.ClienteId == clienteId.Value);

                var dadosCliente = await _context.Clientes
                    .AsNoTracking()
                    .Where(c => c.Id == clienteId.Value)
                    .Select(c => new { c.Nome, c.Email, c.Telefone })
                    .FirstOrDefaultAsync(ct);

                if (dadosCliente is not null)
                {
                    encomendasQuery = encomendasQuery.Where(e =>
                        (!string.IsNullOrEmpty(dadosCliente.Email) && e.EmailCliente.ToLower() == dadosCliente.Email.ToLower()) ||
                        (!string.IsNullOrEmpty(dadosCliente.Telefone) && e.TelemovelMbWay == dadosCliente.Telefone) ||
                        e.NomeCliente.ToLower().Contains(dadosCliente.Nome.ToLower()));
                }
                else
                {
                    encomendasQuery = encomendasQuery.Where(_ => false);
                }
            }

            if (!string.IsNullOrWhiteSpace(termoCliente))
            {
                var pattern = $"%{termoCliente}%";
                vendasQuery = vendasQuery.Where(v =>
                    v.Cliente != null &&
                    (EF.Functions.ILike(v.Cliente.Nome, pattern) ||
                     (v.Cliente.Nif != null && EF.Functions.ILike(v.Cliente.Nif, pattern))));

                encomendasQuery = encomendasQuery.Where(e =>
                    EF.Functions.ILike(e.NomeCliente, pattern) ||
                    EF.Functions.ILike(e.EmailCliente, pattern) ||
                    EF.Functions.ILike(e.TelemovelMbWay, pattern));
            }
        }

        var vendas = await vendasQuery
            .Select(v => new LinhaHistoricoCsv(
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
            .Select(r => new LinhaHistoricoCsv(
                r.DataReposicao,
                "Reposicao",
                r.Produto != null ? r.Produto.Referencia : string.Empty,
                r.Produto != null ? r.Produto.Nome : string.Empty,
                r.Fornecedor != null ? $"Fornecedor: {r.Fornecedor.Nome}" : "Fornecedor: N/D",
                r.Quantidade,
                r.CustoUnitario * r.Quantidade
            ))
            .ToListAsync(ct);

        var encomendas = await encomendasQuery
            .Select(e => new LinhaHistoricoCsv(
                e.CriadaEmUtc,
                $"Encomenda ({e.Estado})",
                e.Id.ToString().Substring(0, 8).ToUpper(),
                $"Loja Online ({e.CanalOrigem})",
                e.NomeCliente,
                -e.Itens.Sum(i => i.Quantidade),
                e.TotalEncomenda
            ))
            .ToListAsync(ct);

        var linhas = vendas
            .Concat(reposicoes)
            .Concat(encomendas)
            .OrderByDescending(l => l.DataUtc)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("DataUtc;TipoMovimento;Referencia;Descricao;ClienteOuEntidade;Quantidade;ValorTotal");

        foreach (var l in linhas)
        {
            sb.AppendLine(string.Join(";",
                l.DataUtc.ToString("yyyy-MM-dd HH:mm"),
                EscaparCsv(l.TipoMovimento),
                EscaparCsv(l.Referencia),
                EscaparCsv(l.Descricao),
                EscaparCsv(l.ClienteOuEntidade),
                l.Quantidade,
                l.ValorTotal.ToString("F2", CultureInfo.InvariantCulture)
            ));
        }

        return GerarFicheiroCsv(sb.ToString(), $"historico_movimentos_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    /// <summary>
    /// Exporta as encomendas da loja online para CSV, com filtro opcional por data e cliente.
    /// </summary>
    [HttpGet("encomendas-csv")]
    public async Task<IActionResult> ExportarEncomendasCsv(
        [FromQuery] DateTime? dataInicio,
        [FromQuery] DateTime? dataFim,
        [FromQuery] string? cliente,
        CancellationToken ct)
    {
        var (inicioUtc, fimUtc) = NormalizarIntervaloDatas(dataInicio, dataFim);
        var termoCliente = cliente?.Trim();

        var query = _context.Encomendas
            .AsNoTracking()
            .Include(e => e.Itens)
            .AsQueryable();

        if (inicioUtc.HasValue)
            query = query.Where(e => e.CriadaEmUtc >= inicioUtc.Value);

        if (fimUtc.HasValue)
            query = query.Where(e => e.CriadaEmUtc <= fimUtc.Value);

        if (!string.IsNullOrWhiteSpace(termoCliente))
        {
            var pattern = $"%{termoCliente}%";
            query = query.Where(e =>
                EF.Functions.ILike(e.NomeCliente, pattern) ||
                EF.Functions.ILike(e.EmailCliente, pattern) ||
                EF.Functions.ILike(e.TelemovelMbWay, pattern));
        }

        var encomendas = await query
            .OrderByDescending(e => e.CriadaEmUtc)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("Id;ReferenciaCurta;DataCriacaoUtc;ExpiraEmUtc;Estado;CanalOrigem;NomeCliente;TelemovelMbWay;EmailCliente;SubtotalArtigos;AcrescimoPersonalizacao;PortesCtt;TotalEncomenda;ValorSinal50;TotalUnidades");

        foreach (var e in encomendas)
        {
            var totalUnidades = e.Itens.Sum(i => i.Quantidade);
            var refCurta = e.Id.ToString("N")[..8].ToUpperInvariant();

            sb.AppendLine(string.Join(";",
                e.Id,
                refCurta,
                e.CriadaEmUtc.ToString("yyyy-MM-dd HH:mm"),
                e.ExpiraEmUtc.ToString("yyyy-MM-dd HH:mm"),
                e.Estado,
                EscaparCsv(e.CanalOrigem),
                EscaparCsv(e.NomeCliente),
                EscaparCsv(e.TelemovelMbWay),
                EscaparCsv(e.EmailCliente),
                e.SubtotalArtigos.ToString("F2", CultureInfo.InvariantCulture),
                e.AcrescimoPersonalizacao.ToString("F2", CultureInfo.InvariantCulture),
                e.PortesCtt.ToString("F2", CultureInfo.InvariantCulture),
                e.TotalEncomenda.ToString("F2", CultureInfo.InvariantCulture),
                e.ValorSinal50.ToString("F2", CultureInfo.InvariantCulture),
                totalUnidades
            ));
        }

        return GerarFicheiroCsv(sb.ToString(), $"encomendas_loja_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    private static (DateTime? InicioUtc, DateTime? FimUtc) NormalizarIntervaloDatas(DateTime? dataInicio, DateTime? dataFim)
    {
        DateTime? inicioUtc = dataInicio.HasValue
            ? DateTime.SpecifyKind(dataInicio.Value.Date, DateTimeKind.Utc)
            : null;

        DateTime? fimUtc = dataFim.HasValue
            ? (dataFim.Value.TimeOfDay == TimeSpan.Zero
                ? DateTime.SpecifyKind(dataFim.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc)
                : DateTime.SpecifyKind(dataFim.Value, DateTimeKind.Utc))
            : null;

        return (inicioUtc, fimUtc);
    }

    private FileContentResult GerarFicheiroCsv(string conteudo, string nomeFicheiro)
    {
        var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        var bytes = utf8Bom.GetBytes(conteudo);
        return File(bytes, "text/csv; charset=utf-8", nomeFicheiro);
    }

    private static string EscaparCsv(string? valor)
    {
        if (string.IsNullOrEmpty(valor)) return string.Empty;
        var limpo = valor.Replace("\"", "\"\"");
        return limpo.Contains(';') || limpo.Contains('"') || limpo.Contains('\n') || limpo.Contains('\r')
            ? $"\"{limpo}\""
            : limpo;
    }

    private record LinhaHistoricoCsv(
        DateTime DataUtc,
        string TipoMovimento,
        string Referencia,
        string Descricao,
        string ClienteOuEntidade,
        int Quantidade,
        decimal ValorTotal
    );
}