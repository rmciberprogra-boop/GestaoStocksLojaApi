using GestaoStocksLojaApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Data;

public static class DbSeeder
{
    public static async Task InicializarDadosAsync(AppDbContext context)
    {
        // 1. Categorias iniciais
        if (!await context.Categorias.AnyAsync())
        {
            var categorias = new List<Categoria>
            {
                new()
                {
                    Nome = "Sublimação",
                    Descricao = "Canecas, garrafas, placas e artigos com revestimento polímero para sublimação.",
                    Ativa = true
                },
                new()
                {
                    Nome = "Laser MDF",
                    Descricao = "Peças cortadas e gravadas a laser em MDF, madeira e acrílico.",
                    Ativa = true
                },
                new()
                {
                    Nome = "DTF Têxtil",
                    Descricao = "T-shirts, sweatshirts, sacos e vestuário estampado por transferência DTF.",
                    Ativa = true
                }
            };

            context.Categorias.AddRange(categorias);
            await context.SaveChangesAsync();
        }

        // 2. Fornecedor inicial
        if (!await context.Fornecedores.AnyAsync())
        {
            var fornecedor = new Fornecedor
            {
                Nome = "Atelier Consumíveis & Brancos Lda.",
                Nif = "509123456",
                Telefone = "220111222",
                Email = "encomendas@atelierconsumiveis.pt"
            };

            context.Fornecedores.Add(fornecedor);
            await context.SaveChangesAsync();
        }

        // 3. Produtos de exemplo (apenas se ainda não existirem artigos)
        if (!await context.Produtos.AnyAsync())
        {
            var catSublimacao = await context.Categorias.FirstAsync(c => c.Nome == "Sublimação");
            var catLaser = await context.Categorias.FirstAsync(c => c.Nome == "Laser MDF");
            var catDtf = await context.Categorias.FirstAsync(c => c.Nome == "DTF Têxtil");
            var fornecedorPadrao = await context.Fornecedores.FirstAsync();

            var produtos = new List<Produto>
            {
                new()
                {
                    Referencia = "SUB-CAN-001",
                    Nome = "Caneca Cerâmica Branca 11oz Sublimação",
                    PrecoAquisicao = 1.65m,
                    PrecoGrosso = 4.50m,
                    PrecoRetalho = 7.90m,
                    PesoGramas = 340,
                    PermitePersonalizacao = true,
                    StockAtual = 36,
                    StockMinimo = 10,
                    CategoriaId = catSublimacao.Id,
                    FornecedorId = fornecedorPadrao.Id
                },
                new()
                {
                    Referencia = "LAS-MDF-001",
                    Nome = "Árvore da Vida em MDF 3mm com Corações",
                    PrecoAquisicao = 2.40m,
                    PrecoGrosso = 9.50m,
                    PrecoRetalho = 16.90m,
                    PesoGramas = 420,
                    PermitePersonalizacao = true,
                    StockAtual = 15,
                    StockMinimo = 5,
                    CategoriaId = catLaser.Id,
                    FornecedorId = fornecedorPadrao.Id
                },
                new()
                {
                    Referencia = "DTF-TSH-001",
                    Nome = "T-Shirt Algodão 180g Estampagem DTF",
                    PrecoAquisicao = 3.20m,
                    PrecoGrosso = 8.90m,
                    PrecoRetalho = 14.90m,
                    PesoGramas = 210,
                    PermitePersonalizacao = true,
                    StockAtual = 25,
                    StockMinimo = 8,
                    CategoriaId = catDtf.Id,
                    FornecedorId = fornecedorPadrao.Id
                }
            };

            context.Produtos.AddRange(produtos);
            await context.SaveChangesAsync();
        }
    }
}