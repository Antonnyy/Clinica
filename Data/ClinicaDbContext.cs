using System.Security.Cryptography;
using System.Text;
using ClinicaApi.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicaApi.Data;

public class ClinicaDbContext : DbContext
{
    public ClinicaDbContext(DbContextOptions<ClinicaDbContext> options) : base(options) { }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<CitaMedica> CitasMedicas => Set<CitaMedica>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<Producto>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.Codigo).IsUnique();
        });

        modelBuilder.Entity<Pedido>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.Codigo).IsUnique();
        });

        modelBuilder.Entity<CitaMedica>(entity =>
        {
            entity.HasKey(c => c.Id);
        });
    }

    public static string HashPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(password + "_devforence_salt");
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToBase64String(hash);
    }

    public static bool VerifyPassword(string password, string storedHash)
    {
        return HashPassword(password) == storedHash;
    }

    public void SeedDataIfEmpty()
    {
        // 1. Sembrado de Usuarios Administrativos y de Recepción
        if (!Usuarios.Any())
        {
            Usuarios.AddRange(
                new Usuario
                {
                    Email = "admin@devforence.pe",
                    PasswordHash = HashPassword("admin123"),
                    Nombre = "Dr. Alejandro Fernández",
                    Cargo = "Director Médico & Administrador General",
                    Rol = "Administrador",
                    Activo = true
                },
                new Usuario
                {
                    Email = "vendedora@devforence.pe",
                    PasswordHash = HashPassword("ventas123"),
                    Nombre = "Lic. Claudia Mendoza",
                    Cargo = "Recepción & Despacho de Farmacia",
                    Rol = "Vendedora",
                    Activo = true
                }
            );
            SaveChanges();
        }

        // 2. Sembrado de Productos de Farmacia si la base de datos está vacía
        if (!Productos.Any() && ClinicaData.Productos.Any())
        {
            foreach (var prod in ClinicaData.Productos)
            {
                Productos.Add(new Producto
                {
                    Codigo = prod.Codigo,
                    Nombre = prod.Nombre,
                    CategoriaId = prod.CategoriaId,
                    Categoria = prod.Categoria,
                    Laboratorio = prod.Laboratorio,
                    Presentacion = prod.Presentacion,
                    Precio = prod.Precio,
                    Descuento = prod.Descuento,
                    Stock = prod.Stock,
                    RequiereReceta = prod.RequiereReceta,
                    Imagen = prod.Imagen,
                    Descripcion = prod.Descripcion
                });
            }
            SaveChanges();
        }

        // 3. Sembrado de Citas y Pedidos Iniciales
        if (!Pedidos.Any())
        {
            Pedidos.AddRange(
                new Pedido
                {
                    Codigo = "B001-0004910",
                    Paciente = "Lucía Fernández Torres",
                    Dni = "45892104",
                    Telefono = "987654321",
                    Correo = "lucia.fernandez@correo.com",
                    MetodoPago = "Tarjeta Débito Visa",
                    Subtotal = 125.85m,
                    Igv = 22.65m,
                    Total = 148.50m,
                    Estado = "Entregado",
                    ItemsJson = "[{\"nombre\":\"Tensiómetro Digital de Brazo\",\"precio\":120},{\"nombre\":\"Alcohol en Gel 500ml\",\"precio\":28.5}]"
                },
                new Pedido
                {
                    Codigo = "B001-0004911",
                    Paciente = "Carlos Gómez Rivas",
                    Dni = "71245890",
                    Telefono = "945123980",
                    Correo = "carlos.gomez@correo.com",
                    MetodoPago = "Billetera Digital Yape",
                    Subtotal = 72.03m,
                    Igv = 12.97m,
                    Total = 85.00m,
                    Estado = "Pagado y Aprobado",
                    ItemsJson = "[{\"nombre\":\"Consulta Médica General\",\"precio\":70},{\"nombre\":\"Paracetamol 500mg (Caja x 100)\",\"precio\":15}]"
                }
            );
            SaveChanges();
        }
    }
}
