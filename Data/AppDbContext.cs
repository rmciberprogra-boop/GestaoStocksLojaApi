using GestaoStocksLojaApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GestaoStocksLojaApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Venda> Vendas => Set<Venda>();
    public DbSet<Reposicao> Reposicoes => Set<Reposicao>();
    public DbSet<Encomenda> Encomendas => Set<Encomenda>();
    public DbSet<ItemEncomenda> ItensEncomenda => Set<ItemEncomenda>();
    public DbSet<UtilizadorLoja> UtilizadoresLoja => Set<UtilizadorLoja>();

    public DbSet<DesignPersonalizacao> DesignsPersonalizacao => Set<DesignPersonalizacao>();
    public DbSet<TrabalhoConcluido> TrabalhosConcluidos => Set<TrabalhoConcluido>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);


        modelBuilder.Entity<UtilizadorLoja>()
            .HasIndex(u => u.Email)
            .IsUnique();

        // Chave Única (UK) na Referência do Produto
        modelBuilder.Entity<Produto>()
            .HasIndex(p => p.Referencia)
            .IsUnique();

        // Concorrência otimista no PostgreSQL (xmin) para evitar venda dupla do último artigo
        modelBuilder.Entity<Produto>()
            .Property(p => p.Version)
            .IsRowVersion();

        // Guardar TipoVenda como texto legível no PostgreSQL ("Retalho" / "Grosso")
        modelBuilder.Entity<Venda>()
            .Property(v => v.TipoVenda)
            .HasConversion<string>()
            .HasMaxLength(20);

        // Guardar Estado da Encomenda como texto legível no PostgreSQL
        modelBuilder.Entity<Encomenda>()
            .Property(e => e.Estado)
            .HasConversion<string>()
            .HasMaxLength(35);

        // Proteger integridade referencial (impedir apagar registos com histórico)
        modelBuilder.Entity<Produto>()
            .HasOne(p => p.Categoria)
            .WithMany(c => c.Produtos)
            .HasForeignKey(p => p.CategoriaId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Produto>()
            .HasOne(p => p.Fornecedor)
            .WithMany(f => f.Produtos)
            .HasForeignKey(p => p.FornecedorId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Venda>()
            .HasOne(v => v.Produto)
            .WithMany(p => p.Vendas)
            .HasForeignKey(v => v.ProdutoId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Venda>()
            .HasOne(v => v.Cliente)
            .WithMany(c => c.Vendas)
            .HasForeignKey(v => v.ClienteId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Reposicao>()
            .HasOne(r => r.Produto)
            .WithMany(p => p.Reposicoes)
            .HasForeignKey(r => r.ProdutoId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Reposicao>()
            .HasOne(r => r.Fornecedor)
            .WithMany(f => f.Reposicoes)
            .HasForeignKey(r => r.FornecedorId)
            .OnDelete(DeleteBehavior.Restrict);

        // Relação Encomenda (1) -> ItensEncomenda (N): apagar encomenda apaga os seus itens
        modelBuilder.Entity<ItemEncomenda>()
            .HasOne(i => i.Encomenda)
            .WithMany(e => e.Itens)
            .HasForeignKey(i => i.EncomendaId)
            .OnDelete(DeleteBehavior.Cascade);

        // Impedir apagar um Produto que já consta em itens de encomenda
        modelBuilder.Entity<ItemEncomenda>()
            .HasOne(i => i.Produto)
            .WithMany()
            .HasForeignKey(i => i.ProdutoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}