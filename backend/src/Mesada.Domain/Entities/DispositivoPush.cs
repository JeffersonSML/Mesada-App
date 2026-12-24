namespace Mesada.Domain.Entities;

/// <summary>Instalação do app (token FCM) de um Master ou de um Comum. `Papel` é "master" ou "comum".</summary>
public class DispositivoPush
{
    public Guid Id { get; set; }
    public Guid FamiliaId { get; set; }
    public string Papel { get; set; } = default!;
    public Guid UsuarioId { get; set; }
    public string Token { get; set; } = default!;
    public string Plataforma { get; set; } = default!;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
