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
public class ReposicoesController : ControllerBase
{
    private readonly AppDbContext _context;

    public ReposicoesController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Consulta o histórico de reposições e custos de compra (Exclusivo Admin).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<object>>> GetAll(
        [FromQuery] DateTime? dataInicio = null,
        [FromQuery] DateTime? dataFim = null,
        [FromQuery] int? produtoId = null,
        [FromQuery] int? fornecedorId = null,
        CancellationToken ct = default)
    {
        var query = _context.Reposicoes
            .AsNoTracking()
            .Include(r => r.Produto)
            .Include(r => r.Fornecedor)
            .AsQueryable();

        if (produtoId.HasValue)
            query = query.Where(r => r.ProdutoId == produtoId.Value);

        if (fornecedorId.HasValue)
            query = query.Where(r => r.FornecedorId == fornecedorId.Value);

        if (dataInicio.HasValue)
            query = query.Where(r => r.DataReposicao >= DateTime.SpecifyKind(dataInicio.Value.Date, DateTimeKind.Utc));

        if (dataFim.HasValue)
            query = query.Where(r => r.DataReposicao <= DateTime.SpecifyKind(dataFim.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc));

        var reposicoes = await query
            .OrderByDescending(r => r.DataReposicao)
            .Select(r => new
            {
                r.Id,
                r.DataReposicao,
                Fornecedor = r.Fornecedor != null ? r.Fornecedor.Nome : string.Empty,
                Produto = r.Produto != null ? r.Produto.Nome : string.Empty,
                Referencia = r.Produto != null ? r.Produto.Referencia : string.Empty,
                r.Quantidade,
                r.CustoUnitario,
                CustoTotal = r.CustoUnitario * r.Quantidade
            })
            .ToListAsync(ct);

        return Ok(reposicoes);
    }

    /// <summary>
    /// Obtém os detalhes de uma reposição específica pelo seu ID (Exclusivo Admin).
    /// </summary>
    [HttpGet("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> GetById(int id, CancellationToken ct = default)
    {
        var reposicao = await _context.Reposicoes
            .AsNoTracking()
            .Include(r => r.Produto)
            .Include(r => r.Fornecedor)
            .Where(r => r.Id == id)
            .Select(r => new
            {
                r.Id,
                r.DataReposicao,
                Fornecedor = r.Fornecedor != null ? r.Fornecedor.Nome : string.Empty,
                Produto = r.Produto != null ? r.Produto.Nome : string.Empty,
                Referencia = r.Produto != null ? r.Produto.Referencia : string.Empty,
                r.Quantidade,
                r.CustoUnitario,
                CustoTotal = r.CustoUnitario * r.Quantidade
            })
            .FirstOrDefaultAsync(ct);

        return reposicao is null
            ? NotFound(new { mensagem = $"Reposição com ID {id} não encontrada." })
            : Ok(reposicao);
    }

    /// <summary>
    /// Regista uma entrada de stock (Admin e Funcionária).
    /// Apenas o Admin pode alterar o custo unitário de aquisição ou visualizar valores de custo.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "EquipaLoja")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> RegistarReposicao([FromBody] CriarReposicaoDto dto, CancellationToken ct = default)
    {
        bool isAdmin = User.IsInRole("Admin");

        var produto = await _context.Produtos.FindAsync(new object[] { dto.ProdutoId }, ct);
        if (produto is null)
            return NotFound(new { mensagem = $"Produto com ID {dto.ProdutoId} não encontrado." });

        int fornecedorIdAplicado = dto.FornecedorId ?? produto.FornecedorId;

        var fornecedor = await _context.Fornecedores.FindAsync(new object[] { fornecedorIdAplicado }, ct);
        if (fornecedor is null)
            return NotFound(new { mensagem = $"Fornecedor com ID {fornecedorIdAplicado} não encontrado." });

        // Funcionária não pode alterar o custo de aquisição base do produto
        decimal custoAplicado = (isAdmin && dto.CustoUnitario.HasValue)
            ? dto.CustoUnitario.Value
            : produto.PrecoAquisicao;

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        try
        {
            var reposicao = new Reposicao
            {
                DataReposicao = DateTime.UtcNow,
                Quantidade = dto.Quantidade,
                CustoUnitario = custoAplicado,
                ProdutoId = produto.Id,
                FornecedorId = fornecedor.Id
            };

            produto.StockAtual += dto.Quantidade;
            if (isAdmin && dto.CustoUnitario.HasValue)
                produto.PrecoAquisicao = dto.CustoUnitario.Value;

            _context.Reposicoes.Add(reposicao);
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            if (!isAdmin)
            {
                return Ok(new
                {
                    Mensagem = "Entrada de stock registada com sucesso.",
                    ReposicaoId = reposicao.Id,
                    DataReposicao = reposicao.DataReposicao,
                    Produto = produto.Nome,
                    Referencia = produto.Referencia,
                    Fornecedor = fornecedor.Nome,
                    QuantidadeAdicionada = reposicao.Quantidade,
                    StockAtualizado = produto.StockAtual
                });
            }

            return CreatedAtAction(nameof(GetById), new { id = reposicao.Id }, new
            {
                Mensagem = "Reposição registada e stock atualizado com sucesso.",
                ReposicaoId = reposicao.Id,
                DataReposicao = reposicao.DataReposicao,
                Produto = produto.Nome,
                Referencia = produto.Referencia,
                Fornecedor = fornecedor.Nome,
                QuantidadeAdicionada = reposicao.Quantidade,
                CustoUnitario = reposicao.CustoUnitario,
                CustoTotal = reposicao.CustoUnitario * reposicao.Quantidade,
                StockAtualizado = produto.StockAtual
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            return Conflict(new { mensagem = "O stock deste produto foi alterado em simultâneo. Tente novamente." });
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    /// <summary>
    /// Estorna uma reposição registada por engano e abate as unidades ao stock (Exclusivo Admin).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var reposicao = await _context.Reposicoes
            .Include(r => r.Produto)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (reposicao is null)
            return NotFound(new { mensagem = $"Reposição com ID {id} não encontrada." });

        if (reposicao.Produto != null && reposicao.Produto.StockAtual < reposicao.Quantidade)
            return BadRequest(new
            {
                mensagem = $"Não é possível estornar esta reposição porque parte das unidades já foi vendida (Stock atual: {reposicao.Produto.StockAtual}, Reposição: {reposicao.Quantidade})."
            });

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        try
        {
            if (reposicao.Produto != null)
                reposicao.Produto.StockAtual -= reposicao.Quantidade;

            _context.Reposicoes.Remove(reposicao);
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