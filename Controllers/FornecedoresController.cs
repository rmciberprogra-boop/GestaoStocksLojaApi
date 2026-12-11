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
public class FornecedoresController : ControllerBase
{
    private readonly AppDbContext _context;

    public FornecedoresController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Lista todos os fornecedores registados, com pesquisa opcional por nome ou NIF.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<Fornecedor>>> GetAll(
        [FromQuery] string? pesquisa = null,
        CancellationToken ct = default)
    {
        var query = _context.Fornecedores.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(pesquisa))
        {
            var termo = pesquisa.Trim().ToLower();
            query = query.Where(f =>
                f.Nome.ToLower().Contains(termo) ||
                (f.Nif != null && f.Nif.Contains(termo)));
        }

        return Ok(await query.OrderBy(f => f.Nome).ToListAsync(ct));
    }

    /// <summary>
    /// Obtém os detalhes de um fornecedor específico pelo seu ID.
    /// </summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Fornecedor>> GetById(int id, CancellationToken ct = default)
    {
        var fornecedor = await _context.Fornecedores
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == id, ct);

        return fornecedor is null
            ? NotFound(new { mensagem = $"Fornecedor com ID {id} não encontrado." })
            : Ok(fornecedor);
    }

    /// <summary>
    /// Regista um novo fornecedor de matérias-primas ou artigos personalizáveis (Exclusivo Admin).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Fornecedor>> Create([FromBody] Fornecedor fornecedor, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(fornecedor.Nif))
        {
            bool nifExiste = await _context.Fornecedores.AnyAsync(f => f.Nif == fornecedor.Nif, ct);
            if (nifExiste)
                return Conflict(new { mensagem = $"Já existe um fornecedor registado com o NIF {fornecedor.Nif}." });
        }

        _context.Fornecedores.Add(fornecedor);
        await _context.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = fornecedor.Id }, fornecedor);
    }

    /// <summary>
    /// Atualiza os dados de contacto e identificação de um fornecedor existente (Exclusivo Admin).
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] Fornecedor dados, CancellationToken ct = default)
    {
        var fornecedor = await _context.Fornecedores.FindAsync(new object[] { id }, ct);
        if (fornecedor is null)
            return NotFound(new { mensagem = $"Fornecedor com ID {id} não encontrado." });

        if (!string.IsNullOrWhiteSpace(dados.Nif))
        {
            bool nifDuplicado = await _context.Fornecedores
                .AnyAsync(f => f.Nif == dados.Nif && f.Id != id, ct);

            if (nifDuplicado)
                return Conflict(new { mensagem = $"Já existe outro fornecedor registado com o NIF {dados.Nif}." });
        }

        fornecedor.Nome = dados.Nome;
        fornecedor.Nif = dados.Nif;
        fornecedor.Telefone = dados.Telefone;
        fornecedor.Email = dados.Email;

        await _context.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Elimina um fornecedor sem produtos nem reposições associadas (Exclusivo Admin).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var fornecedor = await _context.Fornecedores.FindAsync(new object[] { id }, ct);
        if (fornecedor is null)
            return NotFound(new { mensagem = $"Fornecedor com ID {id} não encontrado." });

        bool temRegistos =
            await _context.Produtos.AnyAsync(p => p.FornecedorId == id, ct) ||
            await _context.Reposicoes.AnyAsync(r => r.FornecedorId == id, ct);

        if (temRegistos)
            return Conflict(new
            {
                mensagem = $"O fornecedor '{fornecedor.Nome}' tem produtos ou reposições associadas e não pode ser apagado."
            });

        _context.Fornecedores.Remove(fornecedor);
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }
}