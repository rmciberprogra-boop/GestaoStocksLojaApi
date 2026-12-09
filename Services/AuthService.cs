using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.DTOs;
using GestaoStocksLojaApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GestaoStocksLojaApi.Services;

public record RegistarClienteDto(
    [Required(ErrorMessage = "O nome é obrigatório.")] string Nome,
    [Required(ErrorMessage = "O email é obrigatório."), EmailAddress(ErrorMessage = "Email inválido.")] string Email,
    [Required(ErrorMessage = "O telemóvel é obrigatório.")] string Telefone,
    string? Nif,
    [Required(ErrorMessage = "A password é obrigatória."), MinLength(6, ErrorMessage = "A password deve ter pelo menos 6 caracteres.")] string Password
);

public class AuthService
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly PasswordHasher<UtilizadorLoja> _passwordHasher = new();

    public AuthService(AppDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<RespostaLoginDto?> AutenticarAsync(LoginDto dto, CancellationToken ct = default)
    {
        var emailNormalizado = dto.Email.Trim().ToLowerInvariant();
        var utilizador = await _context.UtilizadoresLoja
            .FirstOrDefaultAsync(u => u.Email.ToLower() == emailNormalizado && u.Ativo, ct);

        if (utilizador is null)
            return null;

        var resultado = _passwordHasher.VerifyHashedPassword(utilizador, utilizador.PasswordHash, dto.Password);
        if (resultado == PasswordVerificationResult.Failed)
            return null;

        return GerarTokenJwt(utilizador);
    }

    public async Task<UtilizadorLoja> RegistarUtilizadorAsync(RegistarUtilizadorDto dto, CancellationToken ct = default)
    {
        var perfilNormalizado = dto.Perfil.Trim();
        if (perfilNormalizado is not ("Admin" or "Funcionaria"))
            throw new ArgumentException("O perfil deve ser 'Admin' ou 'Funcionaria'.");

        var emailNormalizado = dto.Email.Trim().ToLowerInvariant();
        if (await _context.UtilizadoresLoja.AnyAsync(u => u.Email.ToLower() == emailNormalizado, ct))
            throw new InvalidOperationException("Já existe um utilizador registado com este e-mail.");

        var utilizador = new UtilizadorLoja
        {
            Nome = dto.Nome.Trim(),
            Email = emailNormalizado,
            Perfil = perfilNormalizado,
            Ativo = true,
            CriadoEmUtc = DateTime.UtcNow
        };

        utilizador.PasswordHash = _passwordHasher.HashPassword(utilizador, dto.Password);

        _context.UtilizadoresLoja.Add(utilizador);
        await _context.SaveChangesAsync(ct);

        return utilizador;
    }

    public async Task<UtilizadorLoja> RegistarClienteAsync(RegistarClienteDto dto, CancellationToken ct = default)
    {
        var emailNormalizado = dto.Email.Trim().ToLowerInvariant();

        if (await _context.UtilizadoresLoja.AnyAsync(u => u.Email.ToLower() == emailNormalizado, ct))
            throw new InvalidOperationException("Já existe uma conta registada com este e-mail.");

        var utilizador = new UtilizadorLoja
        {
            Nome = dto.Nome.Trim(),
            Email = emailNormalizado,
            Perfil = "Cliente",
            Ativo = true,
            CriadoEmUtc = DateTime.UtcNow
        };

        utilizador.PasswordHash = _passwordHasher.HashPassword(utilizador, dto.Password);
        _context.UtilizadoresLoja.Add(utilizador);

        var clienteExistente = await _context.Clientes
            .FirstOrDefaultAsync(c => c.Email != null && c.Email.ToLower() == emailNormalizado, ct);

        if (clienteExistente is null)
        {
            _context.Clientes.Add(new Cliente
            {
                Nome = dto.Nome.Trim(),
                Email = emailNormalizado,
                Telefone = dto.Telefone.Trim(),
                Nif = string.IsNullOrWhiteSpace(dto.Nif) ? null : dto.Nif.Trim(),
                Revendedor = false
            });
        }

        await _context.SaveChangesAsync(ct);
        return utilizador;
    }

    // Cria automaticamente o primeiro Admin se a tabela estiver vazia e houver variáveis configuradas
    public async Task GarantirAdminInicialAsync()
    {
        if (await _context.UtilizadoresLoja.AnyAsync())
            return;

        var adminEmail = _configuration["AdminInicial:Email"];
        var adminPassword = _configuration["AdminInicial:Password"];

        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            return;

        await RegistarUtilizadorAsync(new RegistarUtilizadorDto(
            "Administrador",
            adminEmail,
            adminPassword,
            "Admin"
        ));
    }

    private RespostaLoginDto GerarTokenJwt(UtilizadorLoja utilizador)
    {
        var jwtKey = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Chave 'Jwt:Key' não configurada.");

        var issuer = _configuration["Jwt:Issuer"] ?? "GestaoStocksLojaApi";
        var audience = _configuration["Jwt:Audience"] ?? "GestaoStocksLojaFrontend";

        var chaveSeguranca = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var credenciais = new SigningCredentials(chaveSeguranca, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, utilizador.Id.ToString()),
            new Claim(ClaimTypes.Name, utilizador.Nome),
            new Claim(ClaimTypes.Email, utilizador.Email),
            new Claim(ClaimTypes.Role, utilizador.Perfil)
        };

        var expiraEm = DateTime.UtcNow.AddHours(8);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiraEm,
            signingCredentials: credenciais
        );

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
        return new RespostaLoginDto(tokenString, expiraEm, utilizador.Nome, utilizador.Email, utilizador.Perfil);
    }
}