namespace NexTalent.Identidad.Infrastructure.Persistence.Entities;

/// <summary>Foto de perfil (máx. 100 KB). Tabla aparte para no cargar la imagen en cada login.</summary>
public sealed class FotoUsuario
{
    public Guid UsuarioId { get; set; }
    public byte[] Contenido { get; set; } = null!;
    public string TipoContenido { get; set; } = null!;
    public DateTime ActualizadoEn { get; set; }
}
