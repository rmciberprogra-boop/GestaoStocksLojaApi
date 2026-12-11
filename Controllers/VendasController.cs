using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.DTOs;
using GestaoStocksLojaApi.Models;
using GestaoStocksLojaApi.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class VendasController : ControllerBase
{
    private readonly AppDbContext _context;

    public VendasController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Consulta o histórico de vendas efetuadas (Exclusivo Admin).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<object>>> GetAll(
        [FromQuery] DateTime? dataInicio = null,
        [FromQuery] DateTime? dataFim = null,
        [FromQuery] TipoVenda? tipoVenda = null,
        [FromQuery] int? produtoId = null,
        [FromQuery] int? clienteId = null,
        CancellationToken ct = default)
    {
        var query = _context.Vendas
            .AsNoTracking()
            .Include(v => v.Produto)
            .Include(v => v.Cliente)
            .AsQueryable();

        if (tipoVenda.HasValue)
            query = query.Where(v => v.TipoVenda == tipoVenda.Value);

        if (produtoId.HasValue)
            query = query.Where(v => v.ProdutoId == produtoId.Value);

        if (clienteId.HasValue)
            query = query.Where(v => v.ClienteId == clienteId.Value);

        if (dataInicio.HasValue)
            query = query.Where(v => v.DataVenda >= DateTime.SpecifyKind(dataInicio.Value.Date, DateTimeKind.Utc));

        if (dataFim.HasValue)
            query = query.Where(v => v.DataVenda <= DateTime.SpecifyKind(dataFim.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc));

        var vendas = await query
            .OrderByDescending(v => v.DataVenda)
            .Select(v => new
            {
                v.Id,
                v.DataVenda,
                TipoVenda = v.TipoVenda.ToString(),
                Cliente = v.Cliente != null ? v.Cliente.Nome : "Consumidor Final",
                Produto = v.Produto != null ? v.Produto.Nome : string.Empty,
                Referencia = v.Produto != null ? v.Produto.Referencia : string.Empty,
                v.Quantidade,
                v.PrecoUnitarioAplicado,
                v.ValorTotal
            })
            .ToListAsync(ct);

        return Ok(vendas);
    }

    /// <summary>
    /// Obtém os detalhes de uma venda específica pelo seu ID (Exclusivo Admin).
    /// </summary>
    [HttpGet("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> GetById(int id, CancellationToken ct = default)
    {
        var venda = await _context.Vendas
            .AsNoTracking()
            .Include(v => v.Produto)
            .Include(v => v.Cliente)
            .Where(v => v.Id == id)
            .Select(v => new
            {
                v.Id,
                v.DataVenda,
                TipoVenda = v.TipoVenda.ToString(),
                Cliente = v.Cliente != null ? v.Cliente.Nome : "Consumidor Final",
                Produto = v.Produto != null ? v.Produto.Nome : string.Empty,
                Referencia = v.Produto != null ? v.Produto.Referencia : string.Empty,
                v.Quantidade,
                v.PrecoUnitarioAplicado,
                v.ValorTotal
            })
            .FirstOrDefaultAsync(ct);

        return venda is null
            ? NotFound(new { mensagem = $"Venda com ID {id} não encontrada." })
            : Ok(venda);
    }

    /// <summary>
    /// Regista uma venda (Retalho ou Grosso) e abate automaticamente o stock (Admin e Funcionária).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "EquipaLoja")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> RegistarVenda([FromBody] CriarVendaDto dto, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(typeof(TipoVenda), dto.TipoVenda))
            return BadRequest(new { mensagem = "Tipo de venda inválido. Use 'Retalho' (1) ou 'Grosso' (2)." });

        var produto = await _context.Produtos.FindAsync(new object[] { dto.ProdutoId }, ct);
        if (produto is null)
            return NotFound(new { mensagem = $"Produto com ID {dto.ProdutoId} não encontrado." });

        Cliente? cliente = null;
        if (dto.ClienteId.HasValue)
        {
            cliente = await _context.Clientes.FindAsync(new object[] { dto.ClienteId.Value }, ct);
            if (cliente is null)
                return NotFound(new { mensagem = $"Cliente com ID {dto.ClienteId.Value} não encontrado." });
        }

        if (dto.TipoVenda == TipoVenda.Grosso)
        {
            if (cliente is null)
                return BadRequest(new { mensagem = "As vendas por grosso exigem a identificação de um cliente revendedor." });

            if (!cliente.Revendedor)
                return BadRequest(new { mensagem = $"O cliente '{cliente.Nome}' não está registado como revendedor para compras por grosso." });
        }

        if (produto.StockAtual < dto.Quantidade)
            return BadRequest(new
            {
                mensagem = $"Stock insuficiente para '{produto.Nome}'. Disponível: {produto.StockAtual}, Solicitado: {dto.Quantidade}."
            });

        decimal precoAplicado = dto.TipoVenda == TipoVenda.Grosso
            ? produto.PrecoGrosso
            : produto.PrecoRetalho;

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        try
        {
            var venda = new Venda
            {
                DataVenda = DateTime.UtcNow,
                TipoVenda = dto.TipoVenda,
                Quantidade = dto.Quantidade,
                PrecoUnitarioAplicado = precoAplicado,
                ValorTotal = precoAplicado * dto.Quantidade,
                ProdutoId = produto.Id,
                ClienteId = cliente?.Id
            };

            produto.StockAtual -= dto.Quantidade;

            _context.Vendas.Add(venda);
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            var resultado = new
            {
                Mensagem = "Venda registada e stock atualizado com sucesso.",
                VendaId = venda.Id,
                DataVenda = venda.DataVenda,
                Produto = produto.Nome,
                Referencia = produto.Referencia,
                Cliente = cliente?.Nome ?? "Consumidor Final",
                TipoVenda = venda.TipoVenda.ToString(),
                QuantidadeVendida = venda.Quantidade,
                PrecoUnitario = venda.PrecoUnitarioAplicado,
                ValorTotal = venda.ValorTotal,
                StockRestante = produto.StockAtual,
                AlertaStockMinimo = produto.StockAtual <= produto.StockMinimo
            };

            return CreatedAtAction(nameof(GetById), new { id = venda.Id }, resultado);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            return Conflict(new { mensagem = "O stock deste produto foi alterado em simultâneo. Tente registar novamente." });
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    /// <summary>
    /// Anula uma venda registada por engano e repõe automaticamente o stock do artigo (Exclusivo Admin).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var venda = await _context.Vendas
            .Include(v => v.Produto)
            .FirstOrDefaultAsync(v => v.Id == id, ct);

        if (venda is null)
            return NotFound(new { mensagem = $"Venda com ID {id} não encontrada." });

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        try
        {
            if (venda.Produto != null)
                venda.Produto.StockAtual += venda.Quantidade;

            _context.Vendas.Remove(venda);
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return NoContent();
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}