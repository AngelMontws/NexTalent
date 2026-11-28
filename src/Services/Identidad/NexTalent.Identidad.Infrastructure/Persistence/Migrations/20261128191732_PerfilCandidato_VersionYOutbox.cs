using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexTalent.Identidad.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PerfilCandidato_VersionYOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "version_perfil",
                schema: "identidad",
                table: "candidato",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "version_perfil",
                schema: "identidad",
                table: "candidato");
        }
    }
}
