using System.ComponentModel.DataAnnotations;

namespace GestaoStocksLojaApi.DTOs;

public record LoginDto(
    [Required, EmailAddress] string Email,
    [Required] string Password
);

public record RegistarUtilizadorDto(
    [Required, MaxLength(100)] string Nome,
    [Required, EmailAddress, MaxLength(150)] string Email,
    [Required, MinLength(8, ErrorMessage = "A password deve ter pelo menos 8 caracteres.")] string Password,
    [Required] string Perfil
);

public record RespostaLoginDto(
    string Token,
    DateTime ExpiraEmUtc,
    string Nome,
    string Email,
    string Perfil
);