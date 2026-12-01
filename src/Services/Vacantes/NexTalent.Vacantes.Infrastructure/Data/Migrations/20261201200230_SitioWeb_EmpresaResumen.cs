using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexTalent.Vacantes.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SitioWeb_EmpresaResumen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "sitio_web",
                schema: "vacantes",
                table: "empresa_resumen",
                type: "nvarchar(300)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sitio_web",
                schema: "vacantes",
                table: "empresa_resumen");
        }
    }
}
