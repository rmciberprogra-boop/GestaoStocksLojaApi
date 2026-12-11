using System.Security.Claims;
using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.DTOs;
using GestaoStocksLojaApi.Models;
using GestaoStocksLojaApi.Models.Enums;
using GestaoStocksLojaApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class EncomendasController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly EncomendaService _encomendaService;
    private readonly IWebHostEnvironment _env;

    public EncomendasController(
        AppDbContext context,
        EncomendaService encomendaService,
        IWebHostEnvironment env)
    {
        _context = context;
        _encomendaService = encomendaService;
        _env = env;
    }

    /// <summary>
    /// Carrega a imagem ou ficheiro de arte para personalização (máx. 10 MB) e devolve a chave/URL.
    /// </summary>
    [HttpPost("upload-arte")]
    [AllowAnonymous]
    [EnableRateLimiting("EncomendasLoja")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadArte(IFormFile ficheiro, CancellationToken ct)
    {
        if (ficheiro is null || ficheiro.Length == 0)
            return BadRequest(new { mensagem = "Selecione um ficheiro válido para personalização." });

        const long tamanhoMaximoBytes = 10 * 1024 * 1024; // 10 MB
        if (ficheiro.Length > tamanhoMaximoBytes)
            return BadRequest(new { mensagem = "O ficheiro não pode exceder 10 MB." });

        var extensoesPermitidas = new[] { ".jpg", ".jpeg", ".png", ".webp", ".svg", ".pdf" };
        var extensao = Path.GetExtension(ficheiro.FileName).ToLowerInvariant();
        if (!extensoesPermitidas.Contains(extensao))
            return BadRequest(new { mensagem = "Formato inválido. Utilize JPG, PNG, WEBP, SVG ou PDF." });

        var pastaDestino = Path.Combine(
            _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"),
            "artes-clientes");

        Directory.CreateDirectory(pastaDestino);

        var nomeFicheiroSeguro = $"{Guid.NewGuid():N}{extensao}";
        var caminhoCompleto = Path.Combine(pastaDestino, nomeFicheiroSeguro);

        await using var stream = new FileStream(caminhoCompleto, FileMode.Create);
        await ficheiro.CopyToAsync(stream, ct);

        return Ok(new
        {
            chaveFicheiroArte = $"/artes-clientes/{nomeFicheiroSeguro}",
            nomeOriginal = ficheiro.FileName
        });
    }

    /// <summary>
    /// Lista todas as encomendas online (Admin e Funcionária), com filtro opcional por estado.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "EquipaLoja")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] EstadoEncomenda? estado = null,
        CancellationToken ct = default)
    {
        var query = _context.Encomendas
            .AsNoTracking()
            .Include(e => e.Itens).ThenInclude(i => i.Produto)
            .AsQueryable();

        if (estado.HasValue)
            query = query.Where(e => e.Estado == estado.Value);

        var encomendas = await query
            .OrderByDescending(e => e.CriadaEmUtc)
            .Select(e => new
            {
                e.Id,
                e.NomeCliente,
                e.TelemovelMbWay,
                e.EmailCliente,
                e.MoradaEnvio,
                e.CodigoPostal,
                e.CanalOrigem,
                e.SubtotalArtigos,
                e.AcrescimoPersonalizacao,
                e.PortesCtt,
                e.TotalEncomenda,
                e.ValorSinal50,
                e.Estado,
                e.CriadaEmUtc,
                e.ExpiraEmUtc,
                e.ValidadaEmUtc,
                e.ValidadaPorUtilizador,
                e.CodigoRastreioCtt,
                Itens = e.Itens.Select(i => new
                {
                    Produto = i.Produto != null ? i.Produto.Nome : string.Empty,
                    Referencia = i.Produto != null ? i.Produto.Referencia : string.Empty,
                    i.Quantidade,
                    i.ComDesignPersonalizado,
                    i.NotasPersonalizacao,
                    i.ChaveFicheiroArte,
                    i.PrecoUnitarioAplicado
                })
            })
            .ToListAsync(ct);

        return Ok(encomendas);
    }

    /// <summary>
    /// Permite ao cliente consultar o estado, código de rastreio CTT e valores da encomenda pelo seu GUID.
    /// </summary>
    [HttpGet("{id:guid}/estado")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConsultarEstado(Guid id, CancellationToken ct)
    {
        var enc = await _context.Encomendas
            .AsNoTracking()
            .Include(e => e.Itens).ThenInclude(i => i.Produto)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

        if (enc is null)
            return NotFound(new { mensagem = "Encomenda não encontrada." });

        return Ok(new
        {
            enc.Id,
            enc.NomeCliente,
            enc.Estado,
            enc.CodigoRastreioCtt,
            enc.SubtotalArtigos,
            enc.AcrescimoPersonalizacao,
            enc.PortesCtt,
            enc.TotalEncomenda,
            enc.ValorSinal50,
            enc.CriadaEmUtc,
            enc.ExpiraEmUtc,
            Itens = enc.Itens.Select(i => new
            {
                Produto = i.Produto != null ? i.Produto.Nome : string.Empty,
                i.Quantidade,
                i.ComDesignPersonalizado,
                i.NotasPersonalizacao,
                i.PrecoUnitarioAplicado
            })
        });
    }

    /// <summary>
    /// Regista uma nova encomenda online, aplica +20% na personalização, calcula portes CTT e reserva stock por 48h.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting("EncomendasLoja")]
    [ProducesResponseType(typeof(RespostaEncomendaCriadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Criar([FromBody] CriarEncomendaLojaDto dto, CancellationToken ct)
    {
        try
        {
            var resposta = await _encomendaService.CriarEncomendaAsync(dto, ct);
            return CreatedAtAction(nameof(ConsultarEstado), new { id = resposta.EncomendaId }, resposta);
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
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    /// <summary>
    /// Cliente assinala que já efetuou a transferência MB WAY dos 50%.
    /// </summary>
    [HttpPost("{id:guid}/sinal-pago")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SinalPago(Guid id, CancellationToken ct)
    {
        try
        {
            await _encomendaService.MarcarSinalPagoParaValidacaoAsync(id, ct);
            return Ok(new { mensagem = "Pagamento do sinal assinalado. A aguardar confirmação da equipa." });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensagem = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    /// <summary>
    /// Equipa (Admin ou Funcionária) valida o recebimento do sinal MB WAY e envia para produção.
    /// </summary>
    [HttpPost("{id:guid}/validar")]
    [Authorize(Policy = "EquipaLoja")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Validar(Guid id, CancellationToken ct)
    {
        try
        {
            var utilizador = User.FindFirst(ClaimTypes.Name)?.Value ?? "Equipa";
            await _encomendaService.ValidarEncomendaPelaEquipaAsync(id, utilizador, ct);
            return Ok(new { mensagem = "Encomenda validada e encaminhada para produção." });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensagem = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    /// <summary>
    /// Conclui uma encomenda em produção (enviada), guarda o código CTT opcional e regista automaticamente os itens na tabela Vendas.
    /// </summary>
    [HttpPost("{id:guid}/concluir")]
    [Authorize(Policy = "EquipaLoja")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConcluirEnvio(
        Guid id,
        [FromQuery] string? codigoRastreioCtt = null,
        CancellationToken ct = default)
    {
        var encomenda = await _context.Encomendas
            .Include(e => e.Itens)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

        if (encomenda is null)
            return NotFound(new { mensagem = "Encomenda não encontrada." });

        if (encomenda.Estado != EstadoEncomenda.ValidadaEmProducao)
            return BadRequest(new
            {
                mensagem = $"Apenas encomendas validadas em produção podem ser concluídas (estado atual: {encomenda.Estado})."
            });

        var emailNorm = encomenda.EmailCliente.Trim().ToLowerInvariant();
        var cliente = await _context.Clientes
            .FirstOrDefaultAsync(c => c.Email != null && c.Email.ToLower() == emailNorm, ct);

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        try
        {
            foreach (var item in encomenda.Itens)
            {
                decimal precoFinalUnitario = item.ComDesignPersonalizado
                    ? Math.Round(item.PrecoUnitarioAplicado * 1.20m, 2, MidpointRounding.AwayFromZero)
                    : item.PrecoUnitarioAplicado;

                _context.Vendas.Add(new Venda
                {
                    DataVenda = DateTime.UtcNow,
                    TipoVenda = cliente?.Revendedor == true ? TipoVenda.Grosso : TipoVenda.Retalho,
                    Quantidade = item.Quantidade,
                    PrecoUnitarioAplicado = precoFinalUnitario,
                    ValorTotal = precoFinalUnitario * item.Quantidade,
                    ProdutoId = item.ProdutoId,
                    ClienteId = cliente?.Id
                });
            }

            if (!string.IsNullOrWhiteSpace(codigoRastreioCtt))
                encomenda.CodigoRastreioCtt = codigoRastreioCtt.Trim().ToUpperInvariant();

            encomenda.Estado = EstadoEncomenda.EnviadaConcluida;
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Ok(new { mensagem = "Encomenda concluída/enviada e registada no histórico de vendas." });
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// Anula manualmente uma encomenda ainda não concluída e devolve as unidades reservadas ao stock.
    /// </summary>
    [HttpPost("{id:guid}/cancelar")]
    [Authorize(Policy = "EquipaLoja")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancelar(Guid id, CancellationToken ct)
    {
        var encomenda = await _context.Encomendas
            .Include(e => e.Itens).ThenInclude(i => i.Produto)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

        if (encomenda is null)
            return NotFound(new { mensagem = "Encomenda não encontrada." });

        bool jaFinalizada = encomenda.Estado is EstadoEncomenda.EnviadaConcluida
            or EstadoEncomenda.ExpiradaStockReposto
            or EstadoEncomenda.CanceladaManualmente;

        if (jaFinalizada)
            return BadRequest(new { mensagem = $"Não é possível cancelar uma encomenda no estado '{encomenda.Estado}'." });

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        try
        {
            foreach (var item in encomenda.Itens)
            {
                if (item.Produto != null)
                    item.Produto.StockAtual += item.Quantidade;
            }

            encomenda.Estado = EstadoEncomenda.CanceladaManualmente;
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Ok(new { mensagem = "Encomenda cancelada manualmente e stock devolvido ao inventário." });
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}