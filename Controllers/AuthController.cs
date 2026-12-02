using ClinicaApi.Data;
using ClinicaApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly ClinicaDbContext _db;
    private readonly ILogger<AuthController> _logger;

    public AuthController(ClinicaDbContext db, ILogger<AuthController> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// Autenticación de personal médico, recepcionistas y administradores
    /// </summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new AuthResponse(
                false,
                "El correo y la contraseña son obligatorios.",
                "", "", "", "", ""
            ));
        }

        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.Trim().ToLower());

        if (usuario == null || !ClinicaDbContext.VerifyPassword(request.Password, usuario.PasswordHash))
        {
            _logger.LogWarning("Intento de acceso fallido para: {Email}", request.Email);
            return Unauthorized(new AuthResponse(
                false,
                "Credenciales incorrectas. Verifica tu correo y contraseña.",
                "", "", "", "", ""
            ));
        }

        if (!usuario.Activo)
        {
            return StatusCode(403, new AuthResponse(
                false,
                "Este usuario ha sido deshabilitado por la dirección médica.",
                "", "", "", "", ""
            ));
        }

        // Token de sesión representativo (compatible con el formato JWT de la aplicación)
        var token = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + "." +
                    Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{usuario.Email}:{usuario.Rol}"));

        _logger.LogInformation("Usuario {Email} autenticado exitosamente como {Rol}", usuario.Email, usuario.Rol);

        return Ok(new AuthResponse(
            true,
            "Inicio de sesión exitoso.",
            token,
            usuario.Rol,
            usuario.Nombre,
            usuario.Cargo,
            usuario.Email
        ));
    }

    /// <summary>
    /// Listado de usuarios del sistema (solo para panel administrativo)
    /// </summary>
    [HttpGet("usuarios")]
    public async Task<IActionResult> GetUsuarios()
    {
        var usuarios = await _db.Usuarios
            .Select(u => new
            {
                u.Id,
                u.Nombre,
                u.Cargo,
                u.Email,
                u.Rol,
                u.Activo,
                u.CreadoEn
            })
            .ToListAsync();

        return Ok(usuarios);
    }
}
