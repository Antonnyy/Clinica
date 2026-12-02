namespace ClinicaApi.Models;

public class Pedido
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Paciente { get; set; } = string.Empty;
    public string Dni { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string MetodoPago { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal Igv { get; set; }
    public decimal Total { get; set; }
    public string Estado { get; set; } = "Pagado y Aprobado";
    public string ItemsJson { get; set; } = "[]";
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}

public record PedidoCreateDto(
    string Codigo,
    string Paciente,
    string Dni,
    string Telefono,
    string Correo,
    string MetodoPago,
    decimal Subtotal,
    decimal Igv,
    decimal Total,
    string Estado,
    string ItemsJson
);

public record EstadoUpdateDto(string NuevoEstado);
