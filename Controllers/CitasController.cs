using ClinicaApi.Data;
using ClinicaApi.Models;
using ClinicaApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CitasController : ControllerBase
{
    private readonly ClinicaDbContext _db;
    private readonly FirebaseService _firebaseService;
    private readonly ILogger<CitasController> _logger;

    public CitasController(ClinicaDbContext db, FirebaseService firebaseService, ILogger<CitasController> logger)
    {
        _db = db;
        _firebaseService = firebaseService;
        _logger = logger;
    }

    /// <summary>
    /// Listado de citas médicas programadas
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var citas = await _db.CitasMedicas
            .OrderByDescending(c => c.CreadoEnUtc)
            .ToListAsync();

        return Ok(new
        {
            total = citas.Count,
            firebaseConectado = _firebaseService.IsAvailable,
            firebaseProyecto = _firebaseService.ProjectId,
            citas
        });
    }

    /// <summary>
    /// Registro de nueva cita médica con sincronización a Firebase Firestore
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CitaCreateDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Paciente) || string.IsNullOrWhiteSpace(dto.Dni))
        {
            return BadRequest(new { mensaje = "El paciente y DNI son obligatorios para agendar cita." });
        }

        var codigoCita = $"CITA-{DateTime.UtcNow:yyyyMMdd}-{new Random().Next(100, 999)}";

        var cita = new CitaMedica
        {
            Codigo = codigoCita,
            Paciente = dto.Paciente.Trim(),
            Dni = dto.Dni.Trim(),
            Especialidad = dto.Especialidad ?? "Medicina General",
            Medico = dto.Medico ?? "Médico de Turno",
            Fecha = dto.Fecha ?? DateTime.UtcNow.ToString("dd/MM/yyyy"),
            Hora = dto.Hora ?? "10:00 AM",
            Tarifa = dto.Tarifa,
            Estado = "Programada",
            CreadoEnUtc = DateTime.UtcNow
        };

        // 1. Guardar en Base de Datos Local SQLite
        _db.CitasMedicas.Add(cita);
        await _db.SaveChangesAsync();

        // 2. Sincronizar en Firebase Cloud Firestore (si las credenciales están configuradas)
        if (_firebaseService.IsAvailable)
        {
            var firestoreId = await _firebaseService.GuardarCitaEnNubeAsync(cita);
            cita.FirestoreId = firestoreId ?? "";
            await _db.SaveChangesAsync();
        }

        return Ok(new
        {
            mensaje = "Cita médica agendada correctamente.",
            sincronizadaEnFirebase = _firebaseService.IsAvailable,
            cita
        });
    }

    /// <summary>
    /// Cambio de estado de una cita médica (Programada, Atendida, Cancelada)
    /// </summary>
    [HttpPut("{codigo}/estado")]
    public async Task<IActionResult> UpdateEstado(string codigo, [FromBody] EstadoUpdateDto dto)
    {
        var cita = await _db.CitasMedicas.FirstOrDefaultAsync(c => c.Codigo.ToUpper() == codigo.Trim().ToUpper());
        if (cita == null) return NotFound(new { mensaje = "Cita médica no encontrada." });

        cita.Estado = dto.NuevoEstado;
        await _db.SaveChangesAsync();

        if (_firebaseService.IsAvailable)
        {
            await _firebaseService.ActualizarEstadoCitaEnNubeAsync(cita.FirestoreId, cita.Codigo, dto.NuevoEstado);
        }

        _logger.LogInformation("Estado de la cita #{Codigo} actualizado a: {Estado}", codigo, dto.NuevoEstado);
        return Ok(new { mensaje = "Estado de cita actualizado exitosamente.", cita });
    }
}
