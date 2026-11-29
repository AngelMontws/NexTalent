using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexTalent.Identidad.Infrastructure.Persistence.Entities;

namespace NexTalent.Identidad.Infrastructure.Persistence.Configurations;

public sealed class TokenVerificacionCorreoConfiguration : IEntityTypeConfiguration<TokenVerificacionCorreo>
{
    public void Configure(EntityTypeBuilder<TokenVerificacionCorreo> b)
    {
        b.ToTable("token_verificacion_correo");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("NEWSEQUENTIALID()");
        b.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        b.Property(x => x.TokenHash).HasColumnName("token_hash").HasColumnType("varchar(128)").IsRequired();
        b.Property(x => x.ExpiraEn).HasColumnName("expira_en").HasColumnType("datetime2(0)");
        b.Property(x => x.UsadoEn).HasColumnName("usado_en").HasColumnType("datetime2(0)");
        b.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("datetime2(0)")
            .HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UQ_TokenVerificacionCorreo_Hash");
        b.HasIndex(x => new { x.UsuarioId, x.ExpiraEn }).HasDatabaseName("IX_TokenVerificacionCorreo_Usuario_Expira");

        b.HasOne(x => x.Usuario)
            .WithMany(u => u.TokensVerificacionCorreo)
            .HasForeignKey(x => x.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}