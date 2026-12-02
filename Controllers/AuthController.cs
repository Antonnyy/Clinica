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
            .OrderBy(u => u.Id)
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

    private static string NormalizarRol(string? rol) =>
        !string.IsNullOrWhiteSpace(rol) && rol.Trim().ToLower().Contains("admin")
            ? "Administrador"
            : "Vendedora";

    /// <summary>
    /// Crea un nuevo usuario interno con rol Administrador o Vendedora
    /// </summary>
    [HttpPost("usuarios")]
    public async Task<IActionResult> CreateUsuario([FromBody] CreateUsuarioRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Nombre) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { mensaje = "Nombre, correo electrónico y contraseña inicial son obligatorios." });
        }

        if (request.Password.Trim().Length < 6)
        {
            return BadRequest(new { mensaje = "La contraseña inicial debe tener al menos 6 caracteres." });
        }

        var emailNormalizado = request.Email.Trim().ToLower();
        var existe = await _db.Usuarios.AnyAsync(u => u.Email.ToLower() == emailNormalizado);
        if (existe)
        {
            return Conflict(new { mensaje = $"El correo '{emailNormalizado}' ya está registrado." });
        }

        var rolNormalizado = NormalizarRol(request.Rol);
        var nuevo = new Usuario
        {
            Nombre = request.Nombre.Trim(),
            Cargo = string.IsNullOrWhiteSpace(request.Cargo)
                ? (rolNormalizado == "Administrador" ? "Dirección Médica" : "Recepción & Despacho")
                : request.Cargo.Trim(),
            Email = emailNormalizado,
            PasswordHash = ClinicaDbContext.HashPassword(request.Password.Trim()),
            Rol = rolNormalizado,
            Activo = true,
            CreadoEn = DateTime.UtcNow
        };

        _db.Usuarios.Add(nuevo);
        await _db.SaveChangesAsync();

        return StatusCode(201, new
        {
            nuevo.Id,
            nuevo.Nombre,
            nuevo.Cargo,
            nuevo.Email,
            nuevo.Rol,
            nuevo.Activo,
            nuevo.CreadoEn
        });
    }

    /// <summary>
    /// Actualiza estado (Activo/Inactivo) o Rol de un usuario interno
    /// </summary>
    [HttpPut("usuarios/{id:int}/estado")]
    public async Task<IActionResult> UpdateUsuarioEstado(int id, [FromBody] UpdateUsuarioEstadoRequest request)
    {
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Id == id);
        if (usuario == null)
        {
            return NotFound(new { mensaje = $"No existe un usuario con ID {id}." });
        }

        var nuevoActivo = request.Activo ?? usuario.Activo;
        var nuevoRol = string.IsNullOrWhiteSpace(request.Rol) ? usuario.Rol : NormalizarRol(request.Rol);

        // Proteger continuidad operativa de la Dirección Médica principal
        var dejaDeSerAdminActivo = usuario.Activo && usuario.Rol == "Administrador" &&
                                   (!nuevoActivo || nuevoRol != "Administrador");

        if (dejaDeSerAdminActivo)
        {
            if (usuario.Email.Equals("admin@devforence.pe", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { mensaje = "La cuenta administrativa principal no puede desactivarse ni perder privilegios." });
            }

            var otrosAdminsActivos = await _db.Usuarios.CountAsync(u =>
                u.Id != id && u.Activo && u.Rol == "Administrador");

            if (otrosAdminsActivos == 0)
            {
                return BadRequest(new { mensaje = "Debe permanecer al menos un administrador activo en el sistema." });
            }
        }

        usuario.Activo = nuevoActivo;
        usuario.Rol = nuevoRol;
        await _db.SaveChangesAsync();

        return Ok(new
        {
            usuario.Id,
            usuario.Nombre,
            usuario.Cargo,
            usuario.Email,
            usuario.Rol,
            usuario.Activo,
            usuario.CreadoEn
        });
    }
}
