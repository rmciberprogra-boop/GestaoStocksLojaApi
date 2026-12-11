using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestaoStocksLojaApi.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarCodigoRastreioCtt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CodigoRastreioCtt",
                table: "Encomendas",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CodigoRastreioCtt",
                table: "Encomendas");
        }
    }
}
