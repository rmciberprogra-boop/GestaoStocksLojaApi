using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.Models;
using GestaoStocksLojaApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GaleriaController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ImagemWatermarkService _watermarkService;

    public GaleriaController(AppDbContext context, ImagemWatermarkService watermarkService)
    {
        _context = context;
        _watermarkService = watermarkService;
    }

    // 1. Carregar / atualizar imagem de um Produto com marca d'água
    [HttpPost("produtos/{produtoId:int}/imagem")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UploadImagemProduto(int produtoId, IFormFile ficheiro, CancellationToken ct)
    {
        var produto = await _context.Produtos.FindAsync(new object[] { produtoId }, ct);
        if (produto is null) return NotFound(new { mensagem = "Produto não encontrado." });

        try
        {
            var url = await _watermarkService.GuardarComMarcaAguaAsync(ficheiro, "produtos", ct);
            produto.ImagemUrl = url;
            await _context.SaveChangesAsync(ct);
            return Ok(new { imagemUrl = url });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    // 2. Designs de Personalização à Escolha (Catálogo)
    [HttpGet("designs")]
    [AllowAnonymous]
    public async Task<IActionResult> ListarDesigns(CancellationToken ct)
    {
        var lista = await _context.DesignsPersonalizacao
            .Where(d => d.Ativo)
            .OrderByDescending(d => d.CriadoEmUtc)
            .ToListAsync(ct);
        return Ok(lista);
    }

    [HttpPost("designs")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CriarDesign([FromForm] string titulo, [FromForm] string? categoria, IFormFile ficheiro, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(titulo))
            return BadRequest(new { mensagem = "Indique o título do design." });

        try
        {
            var url = await _watermarkService.GuardarComMarcaAguaAsync(ficheiro, "designs", ct);
            var design = new DesignPersonalizacao
            {
                Titulo = titulo.Trim(),
                Categoria = string.IsNullOrWhiteSpace(categoria) ? null : categoria.Trim(),
                ImagemUrl = url,
                Ativo = true
            };
            _context.DesignsPersonalizacao.Add(design);
            await _context.SaveChangesAsync(ct);
            return Ok(design);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpDelete("designs/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> EliminarDesign(int id, CancellationToken ct)
    {
        var design = await _context.DesignsPersonalizacao.FindAsync(new object[] { id }, ct);
        if (design is null) return NotFound();

        _context.DesignsPersonalizacao.Remove(design);
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }

    // 3. Trabalhos Concluídos (Portfólio)
    [HttpGet("trabalhos")]
    [AllowAnonymous]
    public async Task<IActionResult> ListarTrabalhos(CancellationToken ct)
    {
        var lista = await _context.TrabalhosConcluidos
            .OrderByDescending(t => t.DataPublicacaoUtc)
            .ToListAsync(ct);
        return Ok(lista);
    }

    [HttpPost("trabalhos")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CriarTrabalho([FromForm] string titulo, [FromForm] string? descricao, IFormFile ficheiro, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(titulo))
            return BadRequest(new { mensagem = "Indique o título do trabalho." });

        try
        {
            var url = await _watermarkService.GuardarComMarcaAguaAsync(ficheiro, "trabalhos", ct);
            var trabalho = new TrabalhoConcluido
            {
                Titulo = titulo.Trim(),
                Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim(),
                ImagemUrl = url
            };
            _context.TrabalhosConcluidos.Add(trabalho);
            await _context.SaveChangesAsync(ct);
            return Ok(trabalho);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
    }

    [HttpDelete("trabalhos/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> EliminarTrabalho(int id, CancellationToken ct)
    {
        var trabalho = await _context.TrabalhosConcluidos.FindAsync(new object[] { id }, ct);
        if (trabalho is null) return NotFound();

        _context.TrabalhosConcluidos.Remove(trabalho);
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }
}