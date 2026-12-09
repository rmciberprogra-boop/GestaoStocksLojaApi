using System.Security.Claims;
using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.DTOs;
using GestaoStocksLojaApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EncomendasController : ControllerBase
{
    private readonly EncomendaService _encomendaService;
    private readonly AppDbContext _context;

    public EncomendasController(EncomendaService encomendaService, AppDbContext context)
    {
        _encomendaService = encomendaService;
        _context = context;
    }

    /// <summary>
    /// Lista todas as encomendas da loja online (restrito à equipa: Admin ou Funcionaria).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "EquipaLoja")]
    public async Task<IActionResult> Listar(CancellationToken ct)
    {
        var encomendas = await _context.Encomendas
            .AsNoTracking()
            .Include(e => e.Itens)
            .OrderByDescending(e => e.CriadaEmUtc)
            .ToListAsync(ct);

        return Ok(encomendas);
    }

    /// <summary>
    /// Consulta o estado público de uma encomenda pelo seu identificador (sem expor morada ou telefone).
    /// </summary>
    [HttpGet("{id:guid}/estado")]
    [AllowAnonymous]
    public async Task<IActionResult> ObterEstadoPublico(Guid id, CancellationToken ct)
    {
        var encomenda = await _context.Encomendas
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new
            {
                e.Id,
                e.Estado,
                e.TotalEncomenda,
                e.ValorSinal50,
                e.CriadaEmUtc,
                e.ExpiraEmUtc,
                e.ValidadaEmUtc
            })
            .FirstOrDefaultAsync(ct);

        if (encomenda is null)
            return NotFound(new { mensagem = "Encomenda não encontrada." });

        return Ok(encomenda);
    }

    /// <summary>
    /// Cria uma encomenda online, reserva stock, calcula +20% de personalização, portes CTT e sinal MB WAY de 50%.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting("EncomendasLoja")]
    public async Task<IActionResult> Criar([FromBody] CriarEncomendaLojaDto dto, CancellationToken ct)
    {
        try
        {
            var resposta = await _encomendaService.CriarEncomendaAsync(dto, ct);
            return CreatedAtAction(nameof(ObterEstadoPublico), new { id = resposta.EncomendaId }, resposta);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensagem = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensagem = ex.Message });
        }
    }

    /// <summary>
    /// Marca que o cliente indicou ter pago o sinal MB WAY e aguarda confirmação da equipa.
    /// </summary>
    [HttpPost("{id:guid}/sinal-pago")]
    [AllowAnonymous]
    [EnableRateLimiting("EncomendasLoja")]
    public async Task<IActionResult> MarcarSinalPago(Guid id, CancellationToken ct)
    {
        try
        {
            await _encomendaService.MarcarSinalPagoParaValidacaoAsync(id, ct);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensagem = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensagem = ex.Message });
        }
    }

    /// <summary>
    /// Valida o pagamento do sinal MB WAY pela equipa e avança a encomenda para produção.
    /// </summary>
    [HttpPost("{id:guid}/validar")]
    [Authorize(Policy = "EquipaLoja")]
    public async Task<IActionResult> ValidarPelaEquipa(Guid id, [FromQuery] string? utilizador, CancellationToken ct)
    {
        try
        {
            var nomeUtilizador = User.FindFirstValue(ClaimTypes.Name)
                ?? User.Identity?.Name
                ?? utilizador
                ?? "Equipa";

            await _encomendaService.ValidarEncomendaPelaEquipaAsync(id, nomeUtilizador, ct);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensagem = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensagem = ex.Message });
        }
    }
}