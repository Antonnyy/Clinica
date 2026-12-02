using Google.Apis.Auth.OAuth2;
using Google.Cloud.Firestore;
using ClinicaApi.Models;

namespace ClinicaApi.Services;

public class FirebaseService
{
    private readonly FirestoreDb? _firestoreDb;
    private readonly ILogger<FirebaseService> _logger;
    public bool IsAvailable => _firestoreDb != null;
    public string ProjectId { get; }

    public FirebaseService(IConfiguration configuration, ILogger<FirebaseService> logger)
    {
        _logger = logger;
        ProjectId = Environment.GetEnvironmentVariable("FIREBASE_PROJECT_ID")
            ?? configuration["Firebase:ProjectId"]
            ?? "clinicadevforence";

        try
        {
            // 1. Verificar si viene en variable de entorno con el JSON en texto
            var serviceAccountJson = Environment.GetEnvironmentVariable("FIREBASE_SERVICE_ACCOUNT_JSON");
            if (!string.IsNullOrWhiteSpace(serviceAccountJson))
            {
                var credential = GoogleCredential.FromJson(serviceAccountJson);
                _firestoreDb = new FirestoreDbBuilder
                {
                    ProjectId = ProjectId,
                    Credential = credential
                }.Build();
                _logger.LogInformation("[Firebase] Conectado exitosamente a Cloud Firestore (Proyecto: {ProjectId}).", ProjectId);
                return;
            }

            // 2. Detección automática del archivo JSON de credenciales
            string? credentialPath = Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");

            if (string.IsNullOrWhiteSpace(credentialPath) || !File.Exists(credentialPath))
            {
                var candidateLocations = new List<string>
                {
                    Path.Combine(Directory.GetCurrentDirectory(), "firebase-key.json"),
                    Path.Combine(AppContext.BaseDirectory, "firebase-key.json"),
                    "/home/gilmer/Escritorio/Desarrollo De Aplicaciones Web/Clinica/Backend/firebase-key.json"
                };

                try
                {
                    // Buscar en el directorio Clinica y Backend
                    var clinicaDir = "/home/gilmer/Escritorio/Desarrollo De Aplicaciones Web/Clinica";
                    if (Directory.Exists(clinicaDir))
                    {
                        var rootJsonFiles = Directory.GetFiles(clinicaDir, "*clinicadevforence*.json")
                            .Concat(Directory.GetFiles(clinicaDir, "*firebase*.json"));
                        candidateLocations.AddRange(rootJsonFiles);
                    }

                    var backendDir = "/home/gilmer/Escritorio/Desarrollo De Aplicaciones Web/Clinica/Backend";
                    if (Directory.Exists(backendDir))
                    {
                        var jsonFiles = Directory.GetFiles(backendDir, "*firebase*.json")
                            .Concat(Directory.GetFiles(backendDir, "*clinicadevforence*.json"));
                        candidateLocations.AddRange(jsonFiles);
                    }

                    // Buscar en la carpeta Descargas del usuario
                    var downloadsDir = "/home/gilmer/Descargas";
                    if (Directory.Exists(downloadsDir))
                    {
                        var downloadedKeys = Directory.GetFiles(downloadsDir, "*clinicadevforence*.json")
                            .Concat(Directory.GetFiles(downloadsDir, "*firebase-adminsdk*.json"));
                        candidateLocations.AddRange(downloadedKeys);
                    }
                }
                catch { }

                credentialPath = candidateLocations.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f) && File.Exists(f));
            }

            if (!string.IsNullOrWhiteSpace(credentialPath) && File.Exists(credentialPath))
            {
                var credential = GoogleCredential.FromFile(credentialPath);
                _firestoreDb = new FirestoreDbBuilder
                {
                    ProjectId = ProjectId,
                    Credential = credential
                }.Build();
                _logger.LogInformation("[Firebase] Conectado exitosamente a Cloud Firestore vía: {Path}", credentialPath);
                return;
            }

            _logger.LogWarning("[Firebase] Modo dual activo: Operando con base de datos local SQLite (ClinicaLocal.db). Firebase se activará automáticamente al detectar la clave JSON.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning("[Firebase] No se pudo inicializar Firestore: {Message}. La API operará con la base de datos SQLite local.", ex.Message);
            _firestoreDb = null;
        }
    }

    // ==========================================
    // CITAS MÉDICAS
    // ==========================================
    public async Task<string?> GuardarCitaEnNubeAsync(CitaMedica cita, CancellationToken ct = default)
    {
        if (_firestoreDb == null) return null;

        try
        {
            var collection = _firestoreDb.Collection("citas_medicas");
            var docRef = collection.Document();
            cita.FirestoreId = docRef.Id;
            var datos = new Dictionary<string, object>
            {
                { "codigo", cita.Codigo },
                { "paciente", cita.Paciente },
                { "dni", cita.Dni },
                { "especialidad", cita.Especialidad },
                { "medico", cita.Medico },
                { "fecha", cita.Fecha },
                { "hora", cita.Hora },
                { "tarifa", (double)cita.Tarifa },
                { "estado", cita.Estado },
                { "creadoEnUtc", cita.CreadoEnUtc.ToString("o") }
            };

            await docRef.SetAsync(datos, cancellationToken: ct);
            _logger.LogInformation("[Firebase] Cita médica #{Codigo} sincronizada en Firestore con ID: {Id}", cita.Codigo, docRef.Id);
            return docRef.Id;
        }
        catch (Exception ex)
        {
            _logger.LogError("[Firebase] Error al sincronizar cita con Firestore: {Message}", ex.Message);
            return null;
        }
    }

    public async Task<IReadOnlyList<CitaMedica>> ObtenerCitasDeNubeAsync(CancellationToken ct = default)
    {
        if (_firestoreDb == null) return Array.Empty<CitaMedica>();

        try
        {
            var snapshot = await _firestoreDb.Collection("citas_medicas").GetSnapshotAsync(ct);
            return snapshot.Documents
                .Select(d =>
                {
                    var data = d.ToDictionary();
                    return new CitaMedica
                    {
                        FirestoreId = d.Id,
                        Codigo = data.TryGetValue("codigo", out var c) ? c?.ToString() ?? "" : "",
                        Paciente = data.TryGetValue("paciente", out var p) ? p?.ToString() ?? "" : "",
                        Dni = data.TryGetValue("dni", out var dni) ? dni?.ToString() ?? "" : "",
                        Especialidad = data.TryGetValue("especialidad", out var esp) ? esp?.ToString() ?? "" : "",
                        Medico = data.TryGetValue("medico", out var med) ? med?.ToString() ?? "" : "",
                        Fecha = data.TryGetValue("fecha", out var fec) ? fec?.ToString() ?? "" : "",
                        Hora = data.TryGetValue("hora", out var h) ? h?.ToString() ?? "" : "",
                        Tarifa = data.TryGetValue("tarifa", out var tar) && double.TryParse(tar?.ToString(), out var td) ? (decimal)td : 0m,
                        Estado = data.TryGetValue("estado", out var est) ? est?.ToString() ?? "" : "",
                        CreadoEnUtc = data.TryGetValue("creadoEnUtc", out var cr) && DateTime.TryParse(cr?.ToString(), out var dt) ? dt : DateTime.UtcNow
                    };
                })
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError("[Firebase] Error al consultar citas en Firestore: {Message}", ex.Message);
            return Array.Empty<CitaMedica>();
        }
    }

    // ==========================================
    // PEDIDOS Y VENTAS ELECTRÓNICAS
    // ==========================================
    public async Task<string?> GuardarPedidoEnNubeAsync(Pedido pedido, CancellationToken ct = default)
    {
        if (_firestoreDb == null) return null;

        try
        {
            var collection = _firestoreDb.Collection("pedidos_ventas");
            var docRef = collection.Document(pedido.Codigo);
            var datos = new Dictionary<string, object>
            {
                { "codigo", pedido.Codigo },
                { "paciente", pedido.Paciente },
                { "dni", pedido.Dni },
                { "telefono", pedido.Telefono },
                { "correo", pedido.Correo },
                { "metodoPago", pedido.MetodoPago },
                { "subtotal", (double)pedido.Subtotal },
                { "igv", (double)pedido.Igv },
                { "total", (double)pedido.Total },
                { "estado", pedido.Estado },
                { "itemsJson", pedido.ItemsJson },
                { "fechaCreacionUtc", pedido.FechaCreacion.ToString("o") }
            };

            await docRef.SetAsync(datos, cancellationToken: ct);
            _logger.LogInformation("[Firebase] Pedido #{Codigo} sincronizado en Firestore.", pedido.Codigo);
            return docRef.Id;
        }
        catch (Exception ex)
        {
            _logger.LogError("[Firebase] Error al sincronizar pedido #{Codigo} con Firestore: {Message}", pedido.Codigo, ex.Message);
            return null;
        }
    }

    // ==========================================
    // CATÁLOGO DE PRODUCTOS / FARMACIA
    // ==========================================
    public async Task<string?> GuardarProductoEnNubeAsync(Producto prod, CancellationToken ct = default)
    {
        if (_firestoreDb == null) return null;

        try
        {
            var collection = _firestoreDb.Collection("productos_farmacia");
            var docRef = collection.Document(prod.Codigo);
            var datos = new Dictionary<string, object>
            {
                { "codigo", prod.Codigo },
                { "nombre", prod.Nombre },
                { "categoria", prod.Categoria },
                { "laboratorio", prod.Laboratorio },
                { "presentacion", prod.Presentacion },
                { "precio", (double)prod.Precio },
                { "descuento", prod.Descuento },
                { "stock", prod.Stock },
                { "requiereReceta", prod.RequiereReceta },
                { "imagen", prod.Imagen },
                { "descripcion", prod.Descripcion }
            };

            await docRef.SetAsync(datos, cancellationToken: ct);
            _logger.LogInformation("[Firebase] Producto {Nombre} sincronizado en Firestore.", prod.Nombre);
            return docRef.Id;
        }
        catch (Exception ex)
        {
            _logger.LogError("[Firebase] Error al sincronizar producto en Firestore: {Message}", ex.Message);
            return null;
        }
    }

    public async Task ActualizarEstadoCitaEnNubeAsync(string firestoreId, string codigo, string nuevoEstado, CancellationToken ct = default)
    {
        if (_firestoreDb == null) return;

        try
        {
            var collection = _firestoreDb.Collection("citas_medicas");
            if (!string.IsNullOrWhiteSpace(firestoreId))
            {
                await collection.Document(firestoreId).UpdateAsync("estado", nuevoEstado, cancellationToken: ct);
                _logger.LogInformation("[Firebase] Estado de cita #{Codigo} actualizado en Firestore a: {Estado}", codigo, nuevoEstado);
                return;
            }

            var query = await collection.WhereEqualTo("codigo", codigo).GetSnapshotAsync(ct);
            foreach (var doc in query.Documents)
            {
                await doc.Reference.UpdateAsync("estado", nuevoEstado, cancellationToken: ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError("[Firebase] Error al actualizar estado de cita #{Codigo}: {Message}", codigo, ex.Message);
        }
    }

    public async Task EliminarProductoEnNubeAsync(string codigo, CancellationToken ct = default)
    {
        if (_firestoreDb == null || string.IsNullOrWhiteSpace(codigo)) return;

        try
        {
            await _firestoreDb.Collection("productos_farmacia").Document(codigo).DeleteAsync(cancellationToken: ct);
            _logger.LogInformation("[Firebase] Producto {Codigo} eliminado de Firestore.", codigo);
        }
        catch (Exception ex)
        {
            _logger.LogError("[Firebase] Error al eliminar producto {Codigo} en Firestore: {Message}", codigo, ex.Message);
        }
    }
}


