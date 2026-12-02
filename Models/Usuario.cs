namespace ClinicaApi.Models;

public class Usuario
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Cargo { get; set; } = string.Empty;
    public string Rol { get; set; } = "Vendedora"; // "Administrador" | "Vendedora" | "Cliente"
    public bool Activo { get; set; } = true;
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
}

public record LoginRequest(string Email, string Password);

public record CreateUsuarioRequest(
    string Nombre,
    string? Cargo,
    string Email,
    string Password,
    string? Rol
);

public record UpdateUsuarioEstadoRequest(
    bool? Activo,
    string? Rol
);

public record AuthResponse(
    bool Exito,
    string Mensaje,
    string Token,
    string Rol,
    string Nombre,
    string Cargo,
    string Email
);
