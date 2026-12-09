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
[Authorize(Policy = "EquipaLoja")]
public class ReposicoesController : ControllerBase
{
    private readonly AppDbContext _context;

    public ReposicoesController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Consulta o histórico de reposições de stock, com filtros opcionais por datas, produto ou fornecedor (R09, R11).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<object>>> GetAll(
        [FromQuery] DateTime? dataInicio = null,
        [FromQuery] DateTime? dataFim = null,
        [FromQuery] int? produtoId = null,
        [FromQuery] int? fornecedorId = null)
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
            .ToListAsync();

        return Ok(reposicoes);
    }

    /// <summary>
    /// Obtém os detalhes de uma reposição específica pelo seu ID.
    /// </summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> GetById(int id)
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
            .FirstOrDefaultAsync();

        return reposicao is null
            ? NotFound(new { mensagem = $"Reposição com ID {id} não encontrada." })
            : Ok(reposicao);
    }

    /// <summary>
    /// Regista uma entrada/reposição de stock e soma automaticamente a quantidade ao produto (R06, R07).
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> RegistarReposicao([FromBody] CriarReposicaoDto dto)
    {
        var produto = await _context.Produtos.FindAsync(dto.ProdutoId);
        if (produto is null)
            return NotFound(new { mensagem = $"Produto com ID {dto.ProdutoId} não encontrado." });

        int fornecedorIdAplicado = dto.FornecedorId ?? produto.FornecedorId;

        var fornecedor = await _context.Fornecedores.FindAsync(fornecedorIdAplicado);
        if (fornecedor is null)
            return NotFound(new { mensagem = $"Fornecedor com ID {fornecedorIdAplicado} não encontrado." });

        decimal custoAplicado = dto.CustoUnitario ?? produto.PrecoAquisicao;

        await using var transaction = await _context.Database.BeginTransactionAsync();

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
            if (dto.CustoUnitario.HasValue)
                produto.PrecoAquisicao = dto.CustoUnitario.Value;

            _context.Reposicoes.Add(reposicao);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            var resultado = new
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
            };

            return CreatedAtAction(nameof(GetById), new { id = reposicao.Id }, resultado);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}