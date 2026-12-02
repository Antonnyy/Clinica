using Google.Cloud.Firestore;

namespace ClinicaApi.Models;

[FirestoreData]
public class CitaMedica
{
    public int Id { get; set; }

    [FirestoreDocumentId]
    public string FirestoreId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Codigo { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Paciente { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Dni { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Especialidad { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Medico { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Fecha { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Hora { get; set; } = string.Empty;

    [FirestoreProperty]
    public decimal Tarifa { get; set; }

    [FirestoreProperty]
    public string Estado { get; set; } = "Programada"; // "Programada" | "Atendida" | "Cancelada"

    [FirestoreProperty]
    public DateTime CreadoEnUtc { get; set; } = DateTime.UtcNow;
}

public record CitaCreateDto(
    string Paciente,
    string Dni,
    string Especialidad,
    string Medico,
    string Fecha,
    string Hora,
    decimal Tarifa
);
