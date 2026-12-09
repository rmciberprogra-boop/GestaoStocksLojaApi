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

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<Categoria>>> GetAll([FromQuery] bool? apenasAtivas = null)
    {
        var query = _context.Categorias.AsNoTracking().AsQueryable();

        if (apenasAtivas.HasValue)
            query = query.Where(c => c.Ativa == apenasAtivas.Value);

        return Ok(await query.OrderBy(c => c.Nome).ToListAsync());
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Categoria>> GetById(int id)
    {
        var categoria = await _context.Categorias
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);

        return categoria is null
            ? NotFound(new { mensagem = $"Categoria com ID {id} não encontrada." })
            : Ok(categoria);
    }

    [HttpPost]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Categoria>> Create([FromBody] Categoria categoria)
    {
        var nomeNormalizado = categoria.Nome.Trim();

        bool nomeExiste = await _context.Categorias
            .AnyAsync(c => c.Nome.ToLower() == nomeNormalizado.ToLower());

        if (nomeExiste)
            return Conflict(new { mensagem = $"Já existe uma categoria registada com o nome '{nomeNormalizado}'." });

        categoria.Nome = nomeNormalizado;
        categoria.Descricao = categoria.Descricao?.Trim();

        _context.Categorias.Add(categoria);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = categoria.Id }, categoria);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] Categoria dados)
    {
        var categoria = await _context.Categorias.FindAsync(id);
        if (categoria is null)
            return NotFound(new { mensagem = $"Categoria com ID {id} não encontrada." });

        var nomeNormalizado = dados.Nome.Trim();

        bool nomeDuplicado = await _context.Categorias
            .AnyAsync(c => c.Nome.ToLower() == nomeNormalizado.ToLower() && c.Id != id);

        if (nomeDuplicado)
            return Conflict(new { mensagem = $"Já existe outra categoria registada com o nome '{nomeNormalizado}'." });

        categoria.Nome = nomeNormalizado;
        categoria.Descricao = dados.Descricao?.Trim();
        categoria.Ativa = dados.Ativa;

        await _context.SaveChangesAsync();
        return NoContent();
    }
}