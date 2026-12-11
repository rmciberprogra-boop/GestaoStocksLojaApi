using GestaoStocksLojaApi.DTOs;
using GestaoStocksLojaApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Autentica um utilizador (Admin, Funcionária ou Cliente) e devolve o token JWT.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(typeof(RespostaLoginDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginDto dto, CancellationToken ct)
    {
        var resposta = await _authService.AutenticarAsync(dto, ct);
        if (resposta is null)
            return Unauthorized(new { mensagem = "E-mail ou palavra-passe inválidos." });

        return Ok(resposta);
    }

    /// <summary>
    /// Registo público de uma nova conta de cliente na loja online.
    /// </summary>
    [HttpPost("registar-cliente")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegistarCliente([FromBody] RegistarClienteDto dto, CancellationToken ct)
    {
        try
        {
            var utilizador = await _authService.RegistarClienteAsync(dto, ct);
            return Ok(new
            {
                mensagem = "Conta de cliente registada com sucesso.",
                utilizador.Id,
                utilizador.Nome,
                utilizador.Email
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensagem = ex.Message });
        }
    }

    /// <summary>
    /// Cria um utilizador interno da equipa ("Admin" ou "Funcionaria") — Exclusivo Admin.
    /// </summary>
    [HttpPost("registar-equipa")]
    [Authorize(Policy = "ApenasAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegistarEquipa([FromBody] RegistarUtilizadorDto dto, CancellationToken ct)
    {
        try
        {
            var utilizador = await _authService.RegistarUtilizadorAsync(dto, ct);
            return Ok(new
            {
                mensagem = "Utilizador da equipa criado com sucesso.",
                utilizador.Id,
                utilizador.Nome,
                utilizador.Email,
                utilizador.Perfil
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensagem = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensagem = ex.Message });
        }
    }
}