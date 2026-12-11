using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
[Authorize(Policy = "EquipaLoja")]
public class CategoriasController : ControllerBase
{
    private readonly AppDbContext _context;

    public CategoriasController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Lista todas as categorias de produtos (público para o catálogo da loja).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<Categoria>>> GetAll(
        [FromQuery] bool? apenasAtivas = null,
        CancellationToken ct = default)
    {
        var query = _context.Categorias.AsNoTracking().AsQueryable();

        if (apenasAtivas.HasValue)
            query = query.Where(c => c.Ativa == apenasAtivas.Value);

        return Ok(await query.OrderBy(c => c.Nome).ToListAsync(ct));
    }

    /// <summary>
    /// Obtém os detalhes de uma categoria pelo ID.
    /// </summary>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Categoria>> GetById(int id, CancellationToken ct = default)
    {
        var categoria = await _context.Categorias
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        return categoria is null
            ? NotFound(new { mensagem = $"Categoria com ID {id} não encontrada." })
            : Ok(categoria);
    }

    /// <summary>
    /// Regista uma nova categoria de artigos (Exclusivo Admin).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Categoria>> Create([FromBody] Categoria categoria, CancellationToken ct = default)
    {
        var nomeNormalizado = categoria.Nome.Trim();

        bool nomeExiste = await _context.Categorias
            .AnyAsync(c => c.Nome.ToLower() == nomeNormalizado.ToLower(), ct);

        if (nomeExiste)
            return Conflict(new { mensagem = $"Já existe uma categoria registada com o nome '{nomeNormalizado}'." });

        categoria.Nome = nomeNormalizado;
        categoria.Descricao = categoria.Descricao?.Trim();

        _context.Categorias.Add(categoria);
        await _context.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = categoria.Id }, categoria);
    }

    /// <summary>
    /// Atualiza os dados ou estado ativo de uma categoria (Exclusivo Admin).
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] Categoria dados, CancellationToken ct = default)
    {
        var categoria = await _context.Categorias.FindAsync(new object[] { id }, ct);
        if (categoria is null)
            return NotFound(new { mensagem = $"Categoria com ID {id} não encontrada." });

        var nomeNormalizado = dados.Nome.Trim();

        bool nomeDuplicado = await _context.Categorias
            .AnyAsync(c => c.Nome.ToLower() == nomeNormalizado.ToLower() && c.Id != id, ct);

        if (nomeDuplicado)
            return Conflict(new { mensagem = $"Já existe outra categoria registada com o nome '{nomeNormalizado}'." });

        categoria.Nome = nomeNormalizado;
        categoria.Descricao = dados.Descricao?.Trim();
        categoria.Ativa = dados.Ativa;

        await _context.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Elimina uma categoria que não tenha produtos associados (Exclusivo Admin).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var categoria = await _context.Categorias.FindAsync(new object[] { id }, ct);
        if (categoria is null)
            return NotFound(new { mensagem = $"Categoria com ID {id} não encontrada." });

        bool temProdutos = await _context.Produtos.AnyAsync(p => p.CategoriaId == id, ct);
        if (temProdutos)
            return Conflict(new
            {
                mensagem = $"A categoria '{categoria.Nome}' tem produtos associados e não pode ser apagada. Pode desativá-la (Ativa = false) através da edição."
            });

        _context.Categorias.Remove(categoria);
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }
}