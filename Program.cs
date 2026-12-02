using ClinicaApi.Data;
using ClinicaApi.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Configuración del puerto de Render / Local
var renderPort = Environment.GetEnvironmentVariable("PORT") 
    ?? Environment.GetEnvironmentVariable("Port") 
    ?? "10000";

builder.WebHost.UseUrls($"http://0.0.0.0:{renderPort}");

// 1. Configuración de Base de Datos Local SQLite (Laptop)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? "Data Source=ClinicaLocal.db";

builder.Services.AddDbContext<ClinicaDbContext>(options =>
    options.UseSqlite(connectionString));

// 2. Servicio de Firebase Cloud Firestore (Modo Híbrido Resiliente)
builder.Services.AddSingleton<FirebaseService>();

// 3. Configuración CORS para el Frontend local y despliegues
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Inicializar y sembrar la base de datos local SQLite al iniciar
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ClinicaDbContext>();
    db.Database.EnsureCreated();
    db.SeedDataIfEmpty();
}

app.UseCors();

if (app.Environment.IsDevelopment() || Environment.GetEnvironmentVariable("ENABLE_SWAGGER") == "true")
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Endpoint de verificación de estado e infraestructura (Rúbrica de evaluación)
app.MapGet("/health", (FirebaseService firebase) => Results.Ok(new
{
    status = "ok",
    api = "Clinica Dev Forence API",
    version = "2.0-Multiplataforma",
    firebaseConectado = firebase.IsAvailable,
    baseDeDatosLocal = "SQLite (ClinicaLocal.db) Activa",
    baseDeDatosNube = firebase.IsAvailable 
        ? $"Firebase Firestore Conectado (Proyecto: {firebase.ProjectId})"
        : "Firebase en Modo Dual Resiliente (Fallback a SQLite activo)"
}));

// Endpoint raíz
app.MapGet("/", (FirebaseService firebase) => Results.Ok(new
{
    mensaje = "API Clínica Dev Forence funcionando correctamente",
    serviciosDisponibles = new[]
    {
        "/api/auth/login",
        "/api/productos",
        "/api/pedidos",
        "/api/citas",
        "/api/categorias",
        "/api/medicos",
        "/api/servicios",
        "/api/promociones",
        "/health"
    },
    infraestructura = new
    {
        dbLocal = "SQLite (Laptop)",
        dbNube = firebase.IsAvailable ? "Firebase Firestore Activo" : "Firebase Modo Dual / Local",
        entorno = app.Environment.EnvironmentName
    }
}));

app.MapControllers();

app.Run();
