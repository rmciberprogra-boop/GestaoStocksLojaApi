using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace GestaoStocksLojaApi.Controllers;

public record RegistoClienteDto(
    [Required(ErrorMessage = "O nome é obrigatório.")] string Nome,
    [Required(ErrorMessage = "O email é obrigatório."), EmailAddress] string Email,
    [Required(ErrorMessage = "O telemóvel é obrigatório.")] string Telefone,
    string? Nif,
    [Required(ErrorMessage = "A password é obrigatória."), MinLength(6)] string Password
);