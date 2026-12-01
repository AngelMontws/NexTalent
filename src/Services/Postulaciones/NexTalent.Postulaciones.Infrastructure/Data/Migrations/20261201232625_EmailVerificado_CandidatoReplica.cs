using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexTalent.Postulaciones.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EmailVerificado_CandidatoReplica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "email_verificado",
                schema: "postulaciones",
                table: "candidato_replica",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "email_verificado",
                schema: "postulaciones",
                table: "candidato_replica");
        }
    }
}
