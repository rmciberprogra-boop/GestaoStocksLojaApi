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
public class ClientesController : ControllerBase
{
    private readonly AppDbContext _context;

    public ClientesController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Lista todos os clientes, com opção de filtrar por revendedor ou pesquisar por nome/NIF.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<Cliente>>> GetAll(
        [FromQuery] bool? revendedor = null,
        [FromQuery] string? pesquisa = null,
        CancellationToken ct = default)
    {
        var query = _context.Clientes.AsNoTracking().AsQueryable();

        if (revendedor.HasValue)
            query = query.Where(c => c.Revendedor == revendedor.Value);

        if (!string.IsNullOrWhiteSpace(pesquisa))
        {
            var termo = pesquisa.Trim().ToLower();
            query = query.Where(c =>
                c.Nome.ToLower().Contains(termo) ||
                (c.Nif != null && c.Nif.Contains(termo)));
        }

        return Ok(await query.OrderBy(c => c.Nome).ToListAsync(ct));
    }

    /// <summary>
    /// Obtém os detalhes de um cliente específico pelo seu ID.
    /// </summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Cliente>> GetById(int id, CancellationToken ct = default)
    {
        var cliente = await _context.Clientes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        return cliente is null
            ? NotFound(new { mensagem = $"Cliente com ID {id} não encontrado." })
            : Ok(cliente);
    }

    /// <summary>
    /// Regista um novo cliente (particular ou revendedor).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Cliente>> Create([FromBody] Cliente cliente, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(cliente.Nif))
        {
            bool nifExiste = await _context.Clientes.AnyAsync(c => c.Nif == cliente.Nif, ct);
            if (nifExiste)
                return Conflict(new { mensagem = $"Já existe um cliente registado com o NIF {cliente.Nif}." });
        }

        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = cliente.Id }, cliente);
    }

    /// <summary>
    /// Atualiza os dados de um cliente existente (Exclusivo Admin).
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] Cliente dados, CancellationToken ct = default)
    {
        var cliente = await _context.Clientes.FindAsync(new object[] { id }, ct);
        if (cliente is null)
            return NotFound(new { mensagem = $"Cliente com ID {id} não encontrado." });

        if (!string.IsNullOrWhiteSpace(dados.Nif))
        {
            bool nifDuplicado = await _context.Clientes
                .AnyAsync(c => c.Nif == dados.Nif && c.Id != id, ct);

            if (nifDuplicado)
                return Conflict(new { mensagem = $"Já existe outro cliente registado com o NIF {dados.Nif}." });
        }

        cliente.Nome = dados.Nome;
        cliente.Nif = dados.Nif;
        cliente.Telefone = dados.Telefone;
        cliente.Email = dados.Email;
        cliente.Revendedor = dados.Revendedor;

        await _context.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Elimina um cliente que não tenha vendas nem encomendas associadas (Exclusivo Admin).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var cliente = await _context.Clientes.FindAsync(new object[] { id }, ct);
        if (cliente is null)
            return NotFound(new { mensagem = $"Cliente com ID {id} não encontrado." });

        bool temVendas = await _context.Vendas.AnyAsync(v => v.ClienteId == id, ct);
        bool temEncomendas = !string.IsNullOrWhiteSpace(cliente.Email) &&
            await _context.Encomendas.AnyAsync(e => e.EmailCliente.ToLower() == cliente.Email.ToLower(), ct);

        if (temVendas || temEncomendas)
            return Conflict(new
            {
                mensagem = $"O cliente '{cliente.Nome}' possui vendas ou encomendas registadas e não pode ser apagado."
            });

        _context.Clientes.Remove(cliente);
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }
}