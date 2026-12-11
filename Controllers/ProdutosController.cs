using System.Security.Claims;
using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.DTOs;
using GestaoStocksLojaApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class ProdutosController : ControllerBase
{
    private readonly AppDbContext _context;

    public ProdutosController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Lista o catálogo de produtos com projeção de campos por perfil:
    /// - Admin: todos os preços, custos, margens e fornecedor.
    /// - Funcionária: preços de grosso/retalho, peso, personalização e stock.
    /// - Cliente Revendedor: preços de retalho e grosso (com e sem personalização +20%).
    /// - Visitante / Cliente Particular: apenas preço de retalho (com e sem personalização +20%).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<object>>> GetAll(
        [FromQuery] int? categoriaId = null,
        [FromQuery] int? fornecedorId = null,
        [FromQuery] string? pesquisa = null,
        CancellationToken ct = default)
    {
        bool isAdmin = User.Identity?.IsAuthenticated == true && User.IsInRole("Admin");
        bool isFuncionaria = User.Identity?.IsAuthenticated == true && User.IsInRole("Funcionaria");
        bool isCliente = User.Identity?.IsAuthenticated == true && User.IsInRole("Cliente");

        bool isRevendedor = false;
        if (isCliente)
        {
            var emailCliente = User.FindFirst(ClaimTypes.Email)?.Value?.ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(emailCliente))
            {
                isRevendedor = await _context.Clientes
                    .AsNoTracking()
                    .AnyAsync(c => c.Email != null && c.Email.ToLower() == emailCliente && c.Revendedor, ct);
            }
        }

        var query = _context.Produtos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Fornecedor)
            .AsQueryable();

        if (categoriaId.HasValue)
            query = query.Where(p => p.CategoriaId == categoriaId.Value);

        if (isAdmin && fornecedorId.HasValue)
            query = query.Where(p => p.FornecedorId == fornecedorId.Value);

        if (!string.IsNullOrWhiteSpace(pesquisa))
        {
            var termo = pesquisa.Trim().ToLower();
            query = query.Where(p =>
                p.Nome.ToLower().Contains(termo) ||
                p.Referencia.ToLower().Contains(termo));
        }

        var lista = await query.OrderBy(p => p.Nome).ToListAsync(ct);

        // 1. Vista do Administrador: informação financeira e de produção completa
        if (isAdmin)
        {
            return Ok(lista.Select(p => new
            {
                p.Id,
                p.Referencia,
                p.Nome,
                Categoria = p.Categoria != null ? p.Categoria.Nome : string.Empty,
                Fornecedor = p.Fornecedor != null ? p.Fornecedor.Nome : string.Empty,
                p.PrecoAquisicao,
                p.CustoPersonalizacao,
                p.CustoTotalProducao,
                p.PrecoGrosso,
                p.PrecoRetalho,
                p.MargemGrosso,
                p.PercentagemLucroGrosso,
                p.MargemRetalho,
                p.PercentagemLucroRetalho,
                p.PesoGramas,
                p.PermitePersonalizacao,
                p.StockAtual,
                p.StockMinimo,
                AbaixoDoMinimo = p.StockBaixo
            }));
        }

        // 2. Vista da Funcionária: preços de venda e gestão de stock (sem custos nem margens)
        if (isFuncionaria)
        {
            return Ok(lista.Select(p => new
            {
                p.Id,
                p.Referencia,
                p.Nome,
                Categoria = p.Categoria != null ? p.Categoria.Nome : string.Empty,
                p.PrecoGrosso,
                p.PrecoRetalho,
                p.PesoGramas,
                p.PermitePersonalizacao,
                p.StockAtual,
                p.StockMinimo,
                AbaixoDoMinimo = p.StockBaixo
            }));
        }

        // 3. Vista de Cliente / Visitante Público: sem custos, margens ou fornecedores
        return Ok(lista.Select(p => new
        {
            p.Id,
            p.Referencia,
            p.Nome,
            Categoria = p.Categoria != null ? p.Categoria.Nome : string.Empty,
            p.PrecoRetalho,
            PrecoPersonalizadoRetalho = p.PermitePersonalizacao
                ? Math.Round(p.PrecoRetalho * 1.20m, 2, MidpointRounding.AwayFromZero)
                : p.PrecoRetalho,
            PrecoGrosso = isRevendedor ? (decimal?)p.PrecoGrosso : null,
            PrecoPersonalizadoGrosso = isRevendedor
                ? (decimal?)(p.PermitePersonalizacao
                    ? Math.Round(p.PrecoGrosso * 1.20m, 2, MidpointRounding.AwayFromZero)
                    : p.PrecoGrosso)
                : null,
            p.PesoGramas,
            p.PermitePersonalizacao,
            p.StockAtual,
            Disponivel = p.StockAtual > 0
        }));
    }

    /// <summary>
    /// Identifica os produtos com stock atual igual ou inferior ao mínimo definido.
    /// </summary>
    [HttpGet("stock-baixo")]
    [Authorize(Policy = "EquipaLoja")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<object>>> GetStockBaixo(CancellationToken ct = default)
    {
        var produtos = await _context.Produtos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Fornecedor)
            .Where(p => p.StockAtual <= p.StockMinimo)
            .OrderBy(p => p.StockAtual)
            .Select(p => new
            {
                p.Id,
                p.Referencia,
                p.Nome,
                Categoria = p.Categoria != null ? p.Categoria.Nome : string.Empty,
                Fornecedor = User.IsInRole("Admin") && p.Fornecedor != null ? p.Fornecedor.Nome : null,
                p.StockAtual,
                p.StockMinimo,
                UnidadesEmFalta = p.StockMinimo - p.StockAtual
            })
            .ToListAsync(ct);

        return Ok(produtos);
    }

    /// <summary>
    /// Obtém os detalhes de um produto pelo ID, respeitando o nível de permissão do utilizador.
    /// </summary>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> GetById(int id, CancellationToken ct = default)
    {
        var p = await _context.Produtos
            .AsNoTracking()
            .Include(x => x.Categoria)
            .Include(x => x.Fornecedor)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (p is null)
            return NotFound(new { mensagem = $"Produto com ID {id} não encontrado." });

        bool isAdmin = User.Identity?.IsAuthenticated == true && User.IsInRole("Admin");
        if (isAdmin)
            return Ok(p);

        return Ok(new
        {
            p.Id,
            p.Referencia,
            p.Nome,
            p.CategoriaId,
            Categoria = p.Categoria?.Nome ?? string.Empty,
            p.PrecoRetalho,
            p.PrecoGrosso,
            p.PesoGramas,
            p.PermitePersonalizacao,
            p.StockAtual
        });
    }

    /// <summary>
    /// Regista um novo produto no catálogo (Exclusivo Admin).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Produto>> Create([FromBody] CriarProdutoDto dto, CancellationToken ct = default)
    {
        var categoria = await _context.Categorias.FindAsync(new object[] { dto.CategoriaId }, ct);
        if (categoria is null)
            return BadRequest(new { mensagem = "A Categoria indicada não existe." });

        if (!categoria.Ativa)
            return BadRequest(new { mensagem = $"A Categoria '{categoria.Nome}' encontra-se desativada." });

        if (!await _context.Fornecedores.AnyAsync(f => f.Id == dto.FornecedorId, ct))
            return BadRequest(new { mensagem = "O Fornecedor indicado não existe." });

        var referenciaNormalizada = dto.Referencia.Trim().ToUpperInvariant();

        if (await _context.Produtos.AnyAsync(p => p.Referencia.ToUpper() == referenciaNormalizada, ct))
            return Conflict(new { mensagem = $"Já existe um produto com a referência '{referenciaNormalizada}'." });

        var produto = new Produto
        {
            Referencia = referenciaNormalizada,
            Nome = dto.Nome.Trim(),
            PrecoAquisicao = dto.PrecoAquisicao,
            PrecoGrosso = dto.PrecoGrosso,
            PrecoRetalho = dto.PrecoRetalho,
            PesoGramas = dto.PesoGramas,
            PermitePersonalizacao = dto.PermitePersonalizacao,
            StockAtual = dto.StockAtual,
            StockMinimo = dto.StockMinimo,
            CategoriaId = dto.CategoriaId,
            FornecedorId = dto.FornecedorId
        };

        _context.Produtos.Add(produto);
        await _context.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = produto.Id }, produto);
    }

    /// <summary>
    /// Atualiza um produto existente (Exclusivo Admin).
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] AtualizarProdutoDto dto, CancellationToken ct = default)
    {
        var produto = await _context.Produtos.FindAsync(new object[] { id }, ct);
        if (produto is null)
            return NotFound(new { mensagem = $"Produto com ID {id} não encontrado." });

        var categoria = await _context.Categorias.FindAsync(new object[] { dto.CategoriaId }, ct);
        if (categoria is null)
            return BadRequest(new { mensagem = "A Categoria indicada não existe." });

        if (!categoria.Ativa)
            return BadRequest(new { mensagem = $"A Categoria '{categoria.Nome}' encontra-se desativada." });

        if (!await _context.Fornecedores.AnyAsync(f => f.Id == dto.FornecedorId, ct))
            return BadRequest(new { mensagem = "O Fornecedor indicado não existe." });

        produto.Nome = dto.Nome.Trim();
        produto.PrecoAquisicao = dto.PrecoAquisicao;
        produto.PrecoGrosso = dto.PrecoGrosso;
        produto.PrecoRetalho = dto.PrecoRetalho;
        produto.PesoGramas = dto.PesoGramas;
        produto.PermitePersonalizacao = dto.PermitePersonalizacao;
        produto.StockMinimo = dto.StockMinimo;
        produto.CategoriaId = dto.CategoriaId;
        produto.FornecedorId = dto.FornecedorId;

        await _context.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Elimina um produto que ainda não tenha vendas, reposições ou encomendas associadas (Exclusivo Admin).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var produto = await _context.Produtos.FindAsync(new object[] { id }, ct);
        if (produto is null)
            return NotFound(new { mensagem = $"Produto com ID {id} não encontrado." });

        bool temMovimentos =
            await _context.Vendas.AnyAsync(v => v.ProdutoId == id, ct) ||
            await _context.Reposicoes.AnyAsync(r => r.ProdutoId == id, ct) ||
            await _context.ItensEncomenda.AnyAsync(i => i.ProdutoId == id, ct);

        if (temMovimentos)
            return Conflict(new
            {
                mensagem = $"O produto '{produto.Nome}' já tem vendas, reposições ou encomendas associadas e não pode ser apagado para preservar o histórico."
            });

        _context.Produtos.Remove(produto);
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }
}