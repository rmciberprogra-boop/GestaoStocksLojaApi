using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GestaoStocksLojaApi.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarEncomendasLojaOnline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PermitePersonalizacao",
                table: "Produtos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PesoGramas",
                table: "Produtos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Produtos",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "Encomendas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NomeCliente = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    TelemovelMbWay = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EmailCliente = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    MoradaEnvio = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CodigoPostal = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    CanalOrigem = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SubtotalArtigos = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    AcrescimoPersonalizacao = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    PortesCtt = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TotalEncomenda = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    ValorSinal50 = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    Estado = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: false),
                    CriadaEmUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiraEmUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ValidadaEmUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ValidadaPorUtilizador = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Encomendas", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ItensEncomenda",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EncomendaId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProdutoId = table.Column<int>(type: "integer", nullable: false),
                    Quantidade = table.Column<int>(type: "integer", nullable: false),
                    ComDesignPersonalizado = table.Column<bool>(type: "boolean", nullable: false),
                    NotasPersonalizacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ChaveFicheiroArte = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    PrecoUnitarioAplicado = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    PesoUnitarioGramas = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItensEncomenda", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItensEncomenda_Encomendas_EncomendaId",
                        column: x => x.EncomendaId,
                        principalTable: "Encomendas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ItensEncomenda_Produtos_ProdutoId",
                        column: x => x.ProdutoId,
                        principalTable: "Produtos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ItensEncomenda_EncomendaId",
                table: "ItensEncomenda",
                column: "EncomendaId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensEncomenda_ProdutoId",
                table: "ItensEncomenda",
                column: "ProdutoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItensEncomenda");

            migrationBuilder.DropTable(
                name: "Encomendas");

            migrationBuilder.DropColumn(
                name: "PermitePersonalizacao",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "PesoGramas",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Produtos");
        }
    }
}
