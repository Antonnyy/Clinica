using System.Text.Json;
using ClinicaApi.Data;
using ClinicaApi.Models;
using ClinicaApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PedidosController : ControllerBase
{
    private readonly ClinicaDbContext _db;
    private readonly FirebaseService _firebaseService;
    private readonly ILogger<PedidosController> _logger;

    public PedidosController(ClinicaDbContext db, FirebaseService firebaseService, ILogger<PedidosController> logger)
    {
        _db = db;
        _firebaseService = firebaseService;
        _logger = logger;
    }

    /// <summary>
    /// Listado general de comprobantes y órdenes emitidas
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var pedidos = await _db.Pedidos
            .OrderByDescending(p => p.FechaCreacion)
            .ToListAsync();
        return Ok(pedidos);
    }

    /// <summary>
    /// Consulta de pedido por número de comprobante
    /// </summary>
    [HttpGet("{codigo}")]
    public async Task<IActionResult> GetByCodigo(string codigo)
    {
        var pedido = await _db.Pedidos.FirstOrDefaultAsync(p => p.Codigo.ToUpper() == codigo.Trim().ToUpper());
        if (pedido == null) return NotFound(new { mensaje = "Comprobante no encontrado." });
        return Ok(pedido);
    }

    /// <summary>
    /// Registro de nueva venta o comprobante electrónico
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] PedidoCreateDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Paciente) || string.IsNullOrWhiteSpace(dto.Dni))
        {
            return BadRequest(new { mensaje = "El nombre y DNI del paciente son obligatorios." });
        }

        var pedido = new Pedido
        {
            Codigo = string.IsNullOrWhiteSpace(dto.Codigo) ? $"B001-{new Random().Next(10000, 99999)}" : dto.Codigo,
            Paciente = dto.Paciente.Trim(),
            Dni = dto.Dni.Trim(),
            Telefono = dto.Telefono ?? "",
            Correo = dto.Correo ?? "",
            MetodoPago = dto.MetodoPago ?? "Pago en Caja de Clínica",
            Subtotal = dto.Subtotal,
            Igv = dto.Igv,
            Total = dto.Total,
            Estado = dto.Estado ?? "Pagado y Aprobado",
            ItemsJson = dto.ItemsJson ?? "[]",
            FechaCreacion = DateTime.UtcNow
        };

        _db.Pedidos.Add(pedido);

        // Descontar stock si los ítems corresponden a productos registrados en farmacia
        var productosModificados = new List<Producto>();
        try
        {
            using var doc = JsonDocument.Parse(pedido.ItemsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in doc.RootElement.EnumerateArray())
                {
                    if (el.TryGetProperty("productoId", out var idProp) && idProp.TryGetInt32(out int prodId))
                    {
                        int qty = el.TryGetProperty("cantidad", out var qtyProp) && qtyProp.TryGetInt32(out int q) && q > 0 ? q : 1;
                        var prod = await _db.Productos.FirstOrDefaultAsync(p => p.Id == prodId);
                        if (prod != null && prod.Stock > 0)
                        {
                            prod.Stock = Math.Max(0, prod.Stock - qty);
                            productosModificados.Add(prod);
                        }
                    }
                }
            }
        }
        catch (JsonException) { }

        await _db.SaveChangesAsync();

        if (_firebaseService.IsAvailable)
        {
            await _firebaseService.GuardarPedidoEnNubeAsync(pedido);
            foreach (var prod in productosModificados)
            {
                await _firebaseService.GuardarProductoEnNubeAsync(prod);
            }
        }

        _logger.LogInformation("Venta #{Codigo} registrada exitosamente por un total de S/ {Total}", pedido.Codigo, pedido.Total);

        return CreatedAtAction(nameof(GetByCodigo), new { codigo = pedido.Codigo }, pedido);
    }

    /// <summary>
    /// Cambio de estado del comprobante (Pendiente, Pagado, Entregado)
    /// </summary>
    [HttpPut("{codigo}/estado")]
    public async Task<IActionResult> UpdateEstado(string codigo, [FromBody] EstadoUpdateDto dto)
    {
        var pedido = await _db.Pedidos.FirstOrDefaultAsync(p => p.Codigo.ToUpper() == codigo.Trim().ToUpper());
        if (pedido == null) return NotFound(new { mensaje = "Comprobante no encontrado." });

        pedido.Estado = dto.NuevoEstado;
        await _db.SaveChangesAsync();

        if (_firebaseService.IsAvailable)
        {
            await _firebaseService.GuardarPedidoEnNubeAsync(pedido);
        }

        _logger.LogInformation("Estado del pedido #{Codigo} actualizado a: {Estado}", codigo, dto.NuevoEstado);

        return Ok(new { mensaje = "Estado actualizado exitosamente.", pedido });
    }
}
