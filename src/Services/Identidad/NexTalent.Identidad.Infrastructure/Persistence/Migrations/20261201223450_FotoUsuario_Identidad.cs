using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexTalent.Identidad.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FotoUsuario_Identidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "foto_usuario",
                schema: "identidad",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    contenido = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    tipo_contenido = table.Column<string>(type: "varchar(20)", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_foto_usuario", x => x.usuario_id);
                    table.CheckConstraint("CK_FotoUsuario_Tamano", "DATALENGTH([contenido]) BETWEEN 1 AND 102400");
                    table.CheckConstraint("CK_FotoUsuario_Tipo", "[tipo_contenido] IN ('image/jpeg','image/png','image/webp')");
                    table.ForeignKey(
                        name: "FK_FotoUsuario_Usuario",
                        column: x => x.usuario_id,
                        principalSchema: "identidad",
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "foto_usuario",
                schema: "identidad");
        }
    }
}
