using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexTalent.Identidad.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregaTokenVerificacionCorreo_Identidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "token_verificacion_correo",
                schema: "identidad",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    usuario_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    token_hash = table.Column<string>(type: "varchar(128)", nullable: false),
                    expira_en = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    usado_en = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    creado_en = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_token_verificacion_correo", x => x.id);
                    table.ForeignKey(
                        name: "FK_token_verificacion_correo_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "identidad",
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TokenVerificacionCorreo_Usuario_Expira",
                schema: "identidad",
                table: "token_verificacion_correo",
                columns: new[] { "usuario_id", "expira_en" });

            migrationBuilder.CreateIndex(
                name: "UQ_TokenVerificacionCorreo_Hash",
                schema: "identidad",
                table: "token_verificacion_correo",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "token_verificacion_correo",
                schema: "identidad");
        }
    }
}
