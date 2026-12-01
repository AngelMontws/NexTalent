using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexTalent.Identidad.Infrastructure.Persistence.Entities;

namespace NexTalent.Identidad.Infrastructure.Persistence.Configurations;

public sealed class FotoUsuarioConfiguration : IEntityTypeConfiguration<FotoUsuario>
{
    public void Configure(EntityTypeBuilder<FotoUsuario> b)
    {
        b.ToTable("foto_usuario", t =>
        {
            t.HasCheckConstraint("CK_FotoUsuario_Tamano", "DATALENGTH([contenido]) BETWEEN 1 AND 102400");
            t.HasCheckConstraint("CK_FotoUsuario_Tipo", "[tipo_contenido] IN ('image/jpeg','image/png','image/webp')");
        });

        b.HasKey(x => x.UsuarioId);
        b.Property(x => x.UsuarioId).HasColumnName("usuario_id").ValueGeneratedNever();
        b.Property(x => x.Contenido).HasColumnName("contenido").HasColumnType("varbinary(max)").IsRequired();
        b.Property(x => x.TipoContenido).HasColumnName("tipo_contenido").HasColumnType("varchar(20)").IsRequired();
        b.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("datetime2(0)")
            .HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasOne<Usuario>().WithOne().HasForeignKey<FotoUsuario>(x => x.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_FotoUsuario_Usuario");
    }
}
