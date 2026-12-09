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
    /// Lista o catálogo de produtos com filtros opcionais e projeção adaptada ao perfil autenticado.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<object>>> GetAll(
        [FromQuery] int? categoriaId = null,
        [FromQuery] int? fornecedorId = null,
        [FromQuery] string? pesquisa = null)
    {
        var isAdmin = User.IsInRole("Admin");
        var isFuncionaria = User.IsInRole("Funcionaria");

        var query = _context.Produtos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Fornecedor)
            .AsQueryable();

        if (categoriaId.HasValue)
            query = query.Where(p => p.CategoriaId == categoriaId.Value);

        if (fornecedorId.HasValue)
            query = query.Where(p => p.FornecedorId == fornecedorId.Value);

        if (!string.IsNullOrWhiteSpace(pesquisa))
        {
            var termo = pesquisa.Trim().ToLower();
            query = query.Where(p =>
                p.Nome.ToLower().Contains(termo) ||
                p.Referencia.ToLower().Contains(termo));
        }

        var ordenados = await query
            .OrderBy(p => p.Nome)
            .ToListAsync();

        if (isAdmin)
        {
            return Ok(ordenados.Select(p => new
            {
                p.Id,
                p.Referencia,
                p.Nome,
                Categoria = p.Categoria != null ? p.Categoria.Nome : string.Empty,
                Fornecedor = p.Fornecedor != null ? p.Fornecedor.Nome : string.Empty,
                p.PrecoAquisicao,
                p.PrecoGrosso,
                p.PrecoRetalho,
                p.PesoGramas,
                p.PermitePersonalizacao,
                MargemGrosso = p.PrecoGrosso - p.PrecoAquisicao,
                PercentagemLucroGrosso = p.PrecoAquisicao > 0
                    ? Math.Round(((p.PrecoGrosso - p.PrecoAquisicao) / p.PrecoAquisicao) * 100, 2)
                    : 0,
                MargemRetalho = p.PrecoRetalho - p.PrecoAquisicao,
                PercentagemLucroRetalho = p.PrecoAquisicao > 0
                    ? Math.Round(((p.PrecoRetalho - p.PrecoAquisicao) / p.PrecoAquisicao) * 100, 2)
                    : 0,
                p.StockAtual,
                p.StockMinimo,
                AbaixoDoMinimo = p.StockAtual <= p.StockMinimo
            }));
        }

        if (isFuncionaria)
        {
            return Ok(ordenados.Select(p => new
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
                AbaixoDoMinimo = p.StockAtual <= p.StockMinimo
            }));
        }

        return Ok(ordenados.Select(p => new
        {
            p.Id,
            p.Referencia,
            p.Nome,
            Categoria = p.Categoria != null ? p.Categoria.Nome : string.Empty,
            p.PrecoRetalho,
            p.PesoGramas,
            p.PermitePersonalizacao,
            StockAtual = p.StockAtual > 0 ? 1 : 0,
            Disponivel = p.StockAtual > 0
        }));
    }

    /// <summary>
    /// Identifica e lista os produtos com stock atual igual ou inferior ao mínimo definido (R10).
    /// </summary>
    [HttpGet("stock-baixo")]
    [Authorize(Policy = "EquipaLoja")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<object>>> GetStockBaixo()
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
                Fornecedor = p.Fornecedor != null ? p.Fornecedor.Nome : string.Empty,
                p.PesoGramas,
                p.PermitePersonalizacao,
                p.StockAtual,
                p.StockMinimo,
                UnidadesEmFalta = p.StockMinimo - p.StockAtual
            })
            .ToListAsync();

        return Ok(produtos);
    }

    /// <summary>
    /// Obtém os detalhes de um produto pelo seu ID de acordo com o perfil do utilizador.
    /// </summary>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> GetById(int id)
    {
        var produto = await _context.Produtos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Fornecedor)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (produto is null)
            return NotFound(new { mensagem = $"Produto com ID {id} não encontrado." });

        if (User.IsInRole("Admin"))
            return Ok(produto);

        if (User.IsInRole("Funcionaria"))
        {
            return Ok(new
            {
                produto.Id,
                produto.Referencia,
                produto.Nome,
                Categoria = produto.Categoria?.Nome,
                produto.CategoriaId,
                produto.PrecoGrosso,
                produto.PrecoRetalho,
                produto.PesoGramas,
                produto.PermitePersonalizacao,
                produto.StockAtual,
                produto.StockMinimo
            });
        }

        return Ok(new
        {
            produto.Id,
            produto.Referencia,
            produto.Nome,
            Categoria = produto.Categoria?.Nome,
            produto.PrecoRetalho,
            produto.PesoGramas,
            produto.PermitePersonalizacao,
            StockAtual = produto.StockAtual > 0 ? 1 : 0,
            Disponivel = produto.StockAtual > 0
        });
    }

    /// <summary>
    /// Regista um novo produto personalizável no catálogo com os três níveis de preço (R03).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Produto>> Create([FromBody] CriarProdutoDto dto)
    {
        var categoria = await _context.Categorias.FindAsync(dto.CategoriaId);
        if (categoria is null)
            return BadRequest(new { mensagem = "A Categoria indicada não existe." });

        if (!categoria.Ativa)
            return BadRequest(new { mensagem = $"A Categoria '{categoria.Nome}' encontra-se desativada." });

        if (!await _context.Fornecedores.AnyAsync(f => f.Id == dto.FornecedorId))
            return BadRequest(new { mensagem = "O Fornecedor indicado não existe." });

        var referenciaNormalizada = dto.Referencia.Trim().ToUpperInvariant();

        if (await _context.Produtos.AnyAsync(p => p.Referencia.ToUpper() == referenciaNormalizada))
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
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = produto.Id }, produto);
    }

    /// <summary>
    /// Atualiza a designação, preços, peso, personalização, stock mínimo, categoria ou fornecedor de um produto existente.
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] AtualizarProdutoDto dto)
    {
        var produto = await _context.Produtos.FindAsync(id);
        if (produto is null)
            return NotFound(new { mensagem = $"Produto com ID {id} não encontrado." });

        var categoria = await _context.Categorias.FindAsync(dto.CategoriaId);
        if (categoria is null)
            return BadRequest(new { mensagem = "A Categoria indicada não existe." });

        if (!categoria.Ativa)
            return BadRequest(new { mensagem = $"A Categoria '{categoria.Nome}' encontra-se desativada." });

        if (!await _context.Fornecedores.AnyAsync(f => f.Id == dto.FornecedorId))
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

        await _context.SaveChangesAsync();
        return NoContent();
    }
}