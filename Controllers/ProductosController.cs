using ClinicaApi.Data;
using ClinicaApi.Models;
using ClinicaApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicaApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductosController : ControllerBase
{
    private readonly ClinicaDbContext _db;
    private readonly FirebaseService _firebaseService;

    public ProductosController(ClinicaDbContext db, FirebaseService firebaseService)
    {
        _db = db;
        _firebaseService = firebaseService;
    }

    // GET: api/productos
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Producto>>> GetAll()
    {
        var productos = await _db.Productos.OrderBy(p => p.Id).ToListAsync();
        if (!productos.Any())
        {
            return Ok(ClinicaData.Productos);
        }
        return Ok(productos);
    }

    // GET: api/productos/{id}
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Producto>> GetById(int id)
    {
        var producto = await _db.Productos.FirstOrDefaultAsync(x => x.Id == id);
        if (producto == null)
        {
            producto = ClinicaData.Productos.FirstOrDefault(x => x.Id == id);
        }

        if (producto == null)
        {
            return NotFound(new { mensaje = $"No existe un producto con ID {id}" });
        }
        return Ok(producto);
    }

    // POST: api/productos
    [HttpPost]
    public async Task<ActionResult<Producto>> Create([FromBody] Producto nuevoProducto)
    {
        if (string.IsNullOrWhiteSpace(nuevoProducto.Codigo))
            return BadRequest(new { mensaje = "El código del producto es obligatorio" });

        if (string.IsNullOrWhiteSpace(nuevoProducto.Nombre))
            return BadRequest(new { mensaje = "El nombre del producto es obligatorio" });

        if (nuevoProducto.Precio < 0)
            return BadRequest(new { mensaje = "El precio no puede ser negativo" });

        if (nuevoProducto.Stock < 0)
            return BadRequest(new { mensaje = "El stock no puede ser negativo" });

        var existeCodigo = await _db.Productos.AnyAsync(x => x.Codigo.ToUpper() == nuevoProducto.Codigo.ToUpper());
        if (existeCodigo)
            return Conflict(new { mensaje = $"Ya existe un producto con el código '{nuevoProducto.Codigo}'" });

        _db.Productos.Add(nuevoProducto);
        await _db.SaveChangesAsync();

        if (_firebaseService.IsAvailable)
        {
            await _firebaseService.GuardarProductoEnNubeAsync(nuevoProducto);
        }

        // Sincronizar también la lista en memoria como fallback
        if (!ClinicaData.Productos.Any(x => x.Codigo == nuevoProducto.Codigo))
        {
            nuevoProducto.Id = _db.Productos.Max(p => p.Id);
            ClinicaData.Productos.Add(nuevoProducto);
        }

        return CreatedAtAction(nameof(GetById), new { id = nuevoProducto.Id }, nuevoProducto);
    }

    // PUT: api/productos/{id}
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Producto productoActualizado)
    {
        var producto = await _db.Productos.FirstOrDefaultAsync(x => x.Id == id);
        if (producto == null)
        {
            return NotFound(new { mensaje = $"No existe un producto con ID {id}" });
        }

        if (string.IsNullOrWhiteSpace(productoActualizado.Codigo))
            return BadRequest(new { mensaje = "El código es obligatorio" });

        if (string.IsNullOrWhiteSpace(productoActualizado.Nombre))
            return BadRequest(new { mensaje = "El nombre es obligatorio" });

        if (productoActualizado.Precio < 0)
            return BadRequest(new { mensaje = "El precio no puede ser negativo" });

        if (productoActualizado.Stock < 0)
            return BadRequest(new { mensaje = "El stock no puede ser negativo" });

        var codigoDuplicado = await _db.Productos.AnyAsync(x => x.Codigo.ToUpper() == productoActualizado.Codigo.ToUpper() && x.Id != id);
        if (codigoDuplicado)
            return Conflict(new { mensaje = $"El código '{productoActualizado.Codigo}' ya pertenece a otro producto" });

        producto.Codigo = productoActualizado.Codigo;
        producto.Nombre = productoActualizado.Nombre;
        producto.CategoriaId = productoActualizado.CategoriaId;
        producto.Categoria = productoActualizado.Categoria;
        producto.Laboratorio = productoActualizado.Laboratorio;
        producto.Presentacion = productoActualizado.Presentacion;
        producto.Precio = productoActualizado.Precio;
        producto.Descuento = productoActualizado.Descuento;
        producto.Stock = productoActualizado.Stock;
        producto.RequiereReceta = productoActualizado.RequiereReceta;
        producto.Imagen = productoActualizado.Imagen;
        producto.Descripcion = productoActualizado.Descripcion;

        await _db.SaveChangesAsync();

        if (_firebaseService.IsAvailable)
        {
            await _firebaseService.GuardarProductoEnNubeAsync(producto);
        }

        // Actualizar en memoria
        var prodMem = ClinicaData.Productos.FirstOrDefault(x => x.Id == id);
        if (prodMem != null)
        {
            prodMem.Codigo = producto.Codigo;
            prodMem.Nombre = producto.Nombre;
            prodMem.Precio = producto.Precio;
            prodMem.Stock = producto.Stock;
            prodMem.Categoria = producto.Categoria;
        }

        return Ok(producto);
    }

    // DELETE: api/productos/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var producto = await _db.Productos.FirstOrDefaultAsync(x => x.Id == id);
        if (producto == null)
        {
            return NotFound(new { mensaje = $"No existe un producto con ID {id}" });
        }

        var codigoEliminado = producto.Codigo;
        _db.Productos.Remove(producto);
        await _db.SaveChangesAsync();

        if (_firebaseService.IsAvailable)
        {
            await _firebaseService.EliminarProductoEnNubeAsync(codigoEliminado);
        }

        var prodMem = ClinicaData.Productos.FirstOrDefault(x => x.Id == id);
        if (prodMem != null)
        {
            ClinicaData.Productos.Remove(prodMem);
        }

        return Ok(new { mensaje = "Producto eliminado correctamente", idEliminado = id });
    }
}
