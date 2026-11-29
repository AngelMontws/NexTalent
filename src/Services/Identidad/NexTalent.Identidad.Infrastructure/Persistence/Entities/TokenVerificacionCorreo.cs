namespace NexTalent.Identidad.Infrastructure.Persistence.Entities;

public sealed class TokenVerificacionCorreo
{
    public Guid Id { get; set; }
    public Guid UsuarioId { get; set; }
    public string TokenHash { get; set; } = null!;
    public DateTime ExpiraEn { get; set; }
    public DateTime? UsadoEn { get; set; }
    public DateTime CreadoEn { get; set; }

    public Usuario Usuario { get; set; } = null!;
}