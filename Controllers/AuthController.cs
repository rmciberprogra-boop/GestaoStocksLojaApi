using GestaoStocksLojaApi.DTOs;
using GestaoStocksLojaApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GestaoStocksLojaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Autentica um utilizador (Cliente, Funcionaria ou Admin) e devolve um token JWT válido por 8 horas.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto, CancellationToken ct)
    {
        var resposta = await _authService.AutenticarAsync(dto, ct);
        if (resposta is null)
            return Unauthorized(new { mensagem = "Credenciais inválidas ou utilizador inativo." });

        return Ok(resposta);
    }

    /// <summary>
    /// Regista uma nova conta pública de Cliente e cria a ficha correspondente na loja.
    /// </summary>
    [HttpPost("registar-cliente")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    public async Task<IActionResult> RegistarCliente([FromBody] RegistarClienteDto dto, CancellationToken ct)
    {
        try
        {
            var criado = await _authService.RegistarClienteAsync(dto, ct);
            return Created(string.Empty, new
            {
                criado.Id,
                criado.Nome,
                criado.Email,
                criado.Perfil,
                mensagem = "Conta de cliente criada com sucesso."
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

    /// <summary>
    /// Cria um novo utilizador da equipa (apenas acessível por perfil Admin).
    /// </summary>
    [HttpPost("registar")]
    [Authorize(Policy = "ApenasAdmin")]
    public async Task<IActionResult> Registar([FromBody] RegistarUtilizadorDto dto, CancellationToken ct)
    {
        try
        {
            var criado = await _authService.RegistarUtilizadorAsync(dto, ct);
            return Created(string.Empty, new
            {
                criado.Id,
                criado.Nome,
                criado.Email,
                criado.Perfil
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