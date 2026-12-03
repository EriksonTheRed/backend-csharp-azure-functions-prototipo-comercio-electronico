using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MySqlConnector;

namespace Backend;

public class Servicio
{
    private static readonly string Caracteres =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ILogger _logger;

    public Servicio(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<Servicio>();
    }

    private static string ObtenerCadenaConexion(FunctionContext context)
    {
        var config = context.InstanceServices.GetService<IConfiguration>();
        return config?.GetConnectionString("NpgsqlConnectionString")
            ?? Environment.GetEnvironmentVariable("NpgsqlConnectionString");
    }

    private static string GenerarToken(int longitud)
    {
        var sb = new StringBuilder(longitud);
        for (int i = 0; i < longitud; i++)
        {
            byte[] b = RandomNumberGenerator.GetBytes(1);
            sb.Append(Caracteres[b[0] % Caracteres.Length]);
        }
        return sb.ToString();
    }

    private static bool VerificaAcceso(MySqlConnection conexion, int id_usuario, string token)
    {
        using var cmd = new MySqlCommand(
            "SELECT 1 FROM usuarios WHERE id_usuario=@u AND token=@t", conexion);
        cmd.Parameters.AddWithValue("@u", id_usuario);
        cmd.Parameters.AddWithValue("@t", token ?? string.Empty);
        using var r = cmd.ExecuteReader();
        return r.Read();
    }

    private static HttpResponseData Respuesta(HttpRequestData req, int codigo, object cuerpo)
    {
        var res = req.CreateResponse((HttpStatusCode)codigo);
        res.Headers.Add("Content-Type", "application/json");
        res.WriteString(JsonSerializer.Serialize(cuerpo, OpcionesJson));
        return res;
    }

    [Function("login")]
    public HttpResponseData login(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "login")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            var email = req.Query["email"];
            var password = req.Query["password"];
            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            int id_usuario = 0;
            using (var cmd = new MySqlCommand(
                "SELECT id_usuario FROM usuarios WHERE email=@e AND password=@p", con))
            {
                cmd.Parameters.AddWithValue("@e", email);
                cmd.Parameters.AddWithValue("@p", password);
                using var r = cmd.ExecuteReader();
                if (r.Read()) id_usuario = r.GetInt32(0);
            }
            if (id_usuario > 0)
            {
                string token = GenerarToken(20);
                using var cmd2 = new MySqlCommand(
                    "UPDATE usuarios SET token=@t WHERE id_usuario=@u", con);
                cmd2.Parameters.AddWithValue("@t", token);
                cmd2.Parameters.AddWithValue("@u", id_usuario);
                cmd2.ExecuteNonQuery();
                return Respuesta(req, 200, new Dictionary<string, object>
                {
                    ["id_usuario"] = id_usuario,
                    ["token"] = token
                });
            }
            return Respuesta(req, 400, new Dictionary<string, object>
            { ["mensaje"] = "Acceso denegado" });
        }
        catch (Exception e)
        {
            _logger.LogError(e, "login");
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("alta_usuario")]
    public HttpResponseData alta_usuario(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "alta_usuario")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            using var reader = new StreamReader(req.Body);
            var body = reader.ReadToEnd();
            using var doc = JsonDocument.Parse(body);
            var r = doc.RootElement;

            string GetStr(string k) => r.TryGetProperty(k, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetString() : null;
            long? GetLong(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : (long?)null;
            byte[] GetBytes(string k)
            {
                if (r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String)
                    return Convert.FromBase64String(v.GetString());
                return null;
            }

            var email = GetStr("email");
            var password = GetStr("password");
            var nombre = GetStr("nombre");
            var ap = GetStr("apellido_paterno");
            var am = GetStr("apellido_materno");
            var fn = GetStr("fecha_nacimiento");
            var tel = GetLong("telefono");
            var gen = GetStr("genero");
            var foto = GetBytes("foto");

            if (string.IsNullOrEmpty(email)) throw new Exception("Se debe ingresar el email");
            if (string.IsNullOrEmpty(password)) throw new Exception("Se debe ingresar la contraseña");
            if (string.IsNullOrEmpty(nombre)) throw new Exception("Se debe ingresar el nombre");
            if (string.IsNullOrEmpty(ap)) throw new Exception("Se debe ingresar el apellido paterno");
            if (string.IsNullOrEmpty(fn)) throw new Exception("Se debe ingresar la fecha de nacimiento");

            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            using var tx = con.BeginTransaction();
            try
            {
                int id_usuario;
                using (var cmd = new MySqlCommand(
                    "INSERT INTO usuarios(email,password,nombre,apellido_paterno,apellido_materno,fecha_nacimiento,telefono,genero) VALUES(@e,@p,@n,@ap,@am,@fn,@tel,@g); SELECT LAST_INSERT_ID();", con, tx))
                {
                    cmd.Parameters.AddWithValue("@e", email);
                    cmd.Parameters.AddWithValue("@p", password);
                    cmd.Parameters.AddWithValue("@n", nombre);
                    cmd.Parameters.AddWithValue("@ap", ap);
                    cmd.Parameters.AddWithValue("@am", (object)am ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@fn", DateTime.Parse(fn));
                    cmd.Parameters.AddWithValue("@tel", (object)tel ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@g", (object)gen ?? DBNull.Value);
                    id_usuario = Convert.ToInt32(cmd.ExecuteScalar());
                }
                if (id_usuario == 0) throw new Exception("No se pudo obtener el ID del usuario");
                if (foto != null)
                {
                    using var cmd2 = new MySqlCommand(
                        "INSERT INTO fotos_usuarios(foto,id_usuario) VALUES(@f,@u)", con, tx);
                    cmd2.Parameters.AddWithValue("@f", foto);
                    cmd2.Parameters.AddWithValue("@u", id_usuario);
                    cmd2.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }

            return Respuesta(req, 200, new Dictionary<string, object> { ["mensaje"] = "Se dio de alta el usuario" });
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("consulta_usuario")]
    public HttpResponseData consulta_usuario(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "consulta_usuario")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            int id_usuario = int.Parse(req.Query["id_usuario"]);
            string token = req.Query["token"];
            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, id_usuario, token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            using var cmd = new MySqlCommand(
                "SELECT a.email,a.password,a.nombre,a.apellido_paterno,a.apellido_materno,a.fecha_nacimiento,a.telefono,a.genero,b.foto FROM usuarios a LEFT OUTER JOIN fotos_usuarios b ON a.id_usuario=b.id_usuario WHERE a.id_usuario=@u", con);
            cmd.Parameters.AddWithValue("@u", id_usuario);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                return Respuesta(req, 200, new Dictionary<string, object>
                {
                    ["email"] = r.GetString(0),
                    ["password"] = r.GetString(1),
                    ["nombre"] = r.GetString(2),
                    ["apellido_paterno"] = r.GetString(3),
                    ["apellido_materno"] = r.IsDBNull(4) ? null : r.GetString(4),
                    ["fecha_nacimiento"] = r.GetDateTime(5),
                    ["telefono"] = r.IsDBNull(6) ? null : r.GetInt64(6),
                    ["genero"] = r.IsDBNull(7) ? null : r.GetString(7),
                    ["foto"] = r.IsDBNull(8) ? null : r.GetFieldValue<byte[]>(8)
                });
            }
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("modifica_usuario")]
    public HttpResponseData modifica_usuario(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "modifica_usuario")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            int id_usuario = int.Parse(req.Query["id_usuario"]);
            string token = req.Query["token"];
            using var reader = new StreamReader(req.Body);
            var body = reader.ReadToEnd();
            using var doc = JsonDocument.Parse(body);
            var r = doc.RootElement;

            string GetStr(string k) => r.TryGetProperty(k, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetString() : null;
            long? GetLong(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : (long?)null;
            byte[] GetBytes(string k)
            {
                if (r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String)
                    return Convert.FromBase64String(v.GetString());
                return null;
            }

            var email = GetStr("email");
            var nombre = GetStr("nombre");
            var ap = GetStr("apellido_paterno");
            var am = GetStr("apellido_materno");
            var fn = GetStr("fecha_nacimiento");
            var tel = GetLong("telefono");
            var gen = GetStr("genero");
            var password = GetStr("password");
            var foto = GetBytes("foto");

            if (string.IsNullOrEmpty(email)) throw new Exception("Se debe ingresar el email");
            if (string.IsNullOrEmpty(nombre)) throw new Exception("Se debe ingresar el nombre");
 if (string.IsNullOrEmpty(ap)) throw new Exception("Se debe ingresar el apellido paterno");
            if (string.IsNullOrEmpty(fn)) throw new Exception("Se debe ingresar la fecha de nacimiento");

            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, id_usuario, token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            using var tx = con.BeginTransaction();
            try
            {
                using (var cmd = new MySqlCommand(
                    "UPDATE usuarios SET email=@e,nombre=@n,apellido_paterno=@ap,apellido_materno=@am,fecha_nacimiento=@fn,telefono=@tel,genero=@g WHERE id_usuario=@u", con, tx))
                {
                    cmd.Parameters.AddWithValue("@e", email);
                    cmd.Parameters.AddWithValue("@n", nombre);
                    cmd.Parameters.AddWithValue("@ap", ap);
                    cmd.Parameters.AddWithValue("@am", (object)am ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@fn", DateTime.Parse(fn));
                    cmd.Parameters.AddWithValue("@tel", (object)tel ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@g", (object)gen ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@u", id_usuario);
                    cmd.ExecuteNonQuery();
                }
                if (!string.IsNullOrEmpty(password))
                {
                    using var cmd2 = new MySqlCommand(
                        "UPDATE usuarios SET password=@p WHERE id_usuario=@u", con, tx);
                    cmd2.Parameters.AddWithValue("@p", password);
                    cmd2.Parameters.AddWithValue("@u", id_usuario);
                    cmd2.ExecuteNonQuery();
                }
                using (var cmd3 = new MySqlCommand(
                    "DELETE FROM fotos_usuarios WHERE id_usuario=@u", con, tx))
                {
                    cmd3.Parameters.AddWithValue("@u", id_usuario);
                    cmd3.ExecuteNonQuery();
                }
                if (foto != null)
                {
                    using var cmd4 = new MySqlCommand(
                        "INSERT INTO fotos_usuarios(foto,id_usuario) VALUES(@f,@u)", con, tx);
                    cmd4.Parameters.AddWithValue("@f", foto);
                    cmd4.Parameters.AddWithValue("@u", id_usuario);
                    cmd4.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }

            return Respuesta(req, 200, new Dictionary<string, object> { ["mensaje"] = "Se modificó el usuario" });
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("borra_usuario")]
    public HttpResponseData borra_usuario(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "borra_usuario")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            int id_usuario = int.Parse(req.Query["id_usuario"]);
            string token = req.Query["token"];
            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, id_usuario, token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            using var tx = con.BeginTransaction();
            try
            {
                using (var cmd = new MySqlCommand(
                    "DELETE FROM fotos_usuarios WHERE id_usuario=@u", con, tx))
                { cmd.Parameters.AddWithValue("@u", id_usuario); cmd.ExecuteNonQuery(); }
                using (var cmd = new MySqlCommand(
                    "DELETE FROM usuarios WHERE id_usuario=@u", con, tx))
                { cmd.Parameters.AddWithValue("@u", id_usuario); cmd.ExecuteNonQuery(); }
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }

            return Respuesta(req, 200, new Dictionary<string, object> { ["mensaje"] = "Se borró el usuario" });
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("alta_articulo")]
    public HttpResponseData alta_articulo(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "alta_articulo")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            using var reader = new StreamReader(req.Body);
            var art = JsonSerializer.Deserialize<Articulo>(reader.ReadToEnd(), OpcionesJson);

            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, art.id_usuario ?? 0, art.token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            if (string.IsNullOrEmpty(art.nombre)) throw new Exception("Se debe ingresar el nombre");
            if (art.precio == null) throw new Exception("Se debe ingresar el precio");
            if (art.cantidad == null) throw new Exception("Se debe ingresar la cantidad");

            using var tx = con.BeginTransaction();
            try
            {
                int id_articulo;
                using (var cmd = new MySqlCommand(
                    "INSERT INTO stock(nombre,descripcion,precio,cantidad) VALUES(@n,@d,@p,@c); SELECT LAST_INSERT_ID();", con, tx))
                {
                    cmd.Parameters.AddWithValue("@n", art.nombre);
                    cmd.Parameters.AddWithValue("@d", (object)art.descripcion ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@p", art.precio);
                    cmd.Parameters.AddWithValue("@c", art.cantidad);
                    id_articulo = Convert.ToInt32(cmd.ExecuteScalar());
                }
                if (id_articulo == 0) throw new Exception("No se pudo obtener el ID del artículo");
                if (art.fotografia != null)
                {
                    using var cmd2 = new MySqlCommand(
                        "INSERT INTO fotos_articulos(id_articulo,fotografia) VALUES(@i,@f)", con, tx);
                    cmd2.Parameters.AddWithValue("@i", id_articulo);
                    cmd2.Parameters.AddWithValue("@f", art.fotografia);
                    cmd2.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }

            return Respuesta(req, 200, new Dictionary<string, object> { ["mensaje"] = "OK" });
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("consulta_articulos")]
    public HttpResponseData consulta_articulos(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "consulta_articulos")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            string clave = req.Query["clave"];
            int id_usuario = int.Parse(req.Query["id_usuario"]);
            string token = req.Query["token"];
            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, id_usuario, token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            using var cmd = new MySqlCommand(
                "SELECT a.id_articulo,a.nombre,a.descripcion,a.precio,a.cantidad,b.fotografia FROM stock a LEFT OUTER JOIN fotos_articulos b ON a.id_articulo=b.id_articulo WHERE a.nombre LIKE @k OR a.descripcion LIKE @k", con);
            cmd.Parameters.AddWithValue("@k", "%" + (clave ?? "") + "%");
            using var r = cmd.ExecuteReader();
            var lista = new List<Dictionary<string, object>>();
            while (r.Read())
            {
                lista.Add(new Dictionary<string, object>
                {
                    ["id_articulo"] = r.GetInt32(0),
                    ["nombre"] = r.GetString(1),
                    ["descripcion"] = r.IsDBNull(2) ? null : r.GetString(2),
                    ["precio"] = r.GetDecimal(3),
                    ["cantidad"] = r.GetInt32(4), ["id_usuario"] = r.GetInt32(0),
                    ["fotografia"] = r.IsDBNull(5) ? null : r.GetFieldValue<byte[]>(5)
                });
            }
            return Respuesta(req, 200, lista);
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("compra_articulo")]
    public HttpResponseData compra_articulo(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "compra_articulo")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            using var reader = new StreamReader(req.Body);
            var car = JsonSerializer.Deserialize<Carrito>(reader.ReadToEnd(), OpcionesJson);

            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, car.id_usuario ?? 0, car.token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            int cantidad_stock = 0;
            bool existe_articulo = false;
            using (var cmd = new MySqlCommand(
                "SELECT cantidad FROM stock WHERE id_articulo=@i", con))
            {
                cmd.Parameters.AddWithValue("@i", car.id_articulo);
                using var r = cmd.ExecuteReader();
                if (r.Read()) { cantidad_stock = r.GetInt32(0); existe_articulo = true; }
            }
            if (!existe_articulo) throw new Exception("El artículo no existe");
            if (car.cantidad > cantidad_stock)
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "No hay suficientes artículos en el stock" });

            int cantidad_carrito = 0;
            bool existe_en_carrito = false;
            using (var cmd = new MySqlCommand(
                "SELECT cantidad FROM carrito_compra WHERE id_usuario=@u AND id_articulo=@i", con))
            {
                cmd.Parameters.AddWithValue("@u", car.id_usuario);
                cmd.Parameters.AddWithValue("@i", car.id_articulo);
                using var r = cmd.ExecuteReader();
                if (r.Read()) { cantidad_carrito = r.GetInt32(0); existe_en_carrito = true; }
            }

            using var tx = con.BeginTransaction();
            try
            {
                if (!existe_en_carrito)
                {
                    using var cmd = new MySqlCommand(
                        "INSERT INTO carrito_compra(id_usuario,id_articulo,cantidad) VALUES(@u,@i,@c)", con, tx);
                    cmd.Parameters.AddWithValue("@u", car.id_usuario);
                    cmd.Parameters.AddWithValue("@i", car.id_articulo);
                    cmd.Parameters.AddWithValue("@c", car.cantidad);
                    cmd.ExecuteNonQuery();
                }
                else
                {
                    using var cmd = new MySqlCommand(
                        "UPDATE carrito_compra SET cantidad=@c WHERE id_usuario=@u AND id_articulo=@i", con, tx);
                    cmd.Parameters.AddWithValue("@c", cantidad_carrito + car.cantidad);
                    cmd.Parameters.AddWithValue("@u", car.id_usuario);
                    cmd.Parameters.AddWithValue("@i", car.id_articulo);
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new MySqlCommand(
                    "UPDATE stock SET cantidad=@c WHERE id_articulo=@i", con, tx))
                {
                    cmd.Parameters.AddWithValue("@c", cantidad_stock - car.cantidad);
                    cmd.Parameters.AddWithValue("@i", car.id_articulo);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }

            return Respuesta(req, 200, new Dictionary<string, object> { ["mensaje"] = "OK" });
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("elimina_articulo_carrito_compra")]
    public HttpResponseData elimina_articulo_carrito_compra(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "elimina_articulo_carrito_compra")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            int id_usuario = int.Parse(req.Query["id_usuario"]);
            int id_articulo = int.Parse(req.Query["id_articulo"]);
            string token = req.Query["token"];
            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, id_usuario, token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            int cantidad_carrito = 0;
            using (var cmd = new MySqlCommand(
                "SELECT cantidad FROM carrito_compra WHERE id_usuario=@u AND id_articulo=@i", con))
            {
                cmd.Parameters.AddWithValue("@u", id_usuario);
                cmd.Parameters.AddWithValue("@i", id_articulo);
                using var r = cmd.ExecuteReader();
                if (r.Read()) cantidad_carrito = r.GetInt32(0);
            }
            int cantidad_stock = 0;
            using (var cmd = new MySqlCommand(
                "SELECT cantidad FROM stock WHERE id_articulo=@i", con))
            {
                cmd.Parameters.AddWithValue("@i", id_articulo);
                using var r = cmd.ExecuteReader();
                if (r.Read()) cantidad_stock = r.GetInt32(0);
            }

            using var tx = con.BeginTransaction();
            try
            {
                using (var cmd = new MySqlCommand(
                    "UPDATE stock SET cantidad=@c WHERE id_articulo=@i", con, tx))
                {
                    cmd.Parameters.AddWithValue("@c", cantidad_stock + cantidad_carrito);
                    cmd.Parameters.AddWithValue("@i", id_articulo);
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new MySqlCommand(
                    "DELETE FROM carrito_compra WHERE id_usuario=@u AND id_articulo=@i", con, tx))
                {
                    cmd.Parameters.AddWithValue("@u", id_usuario);
                    cmd.Parameters.AddWithValue("@i", id_articulo);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }

            return Respuesta(req, 200, new Dictionary<string, object> { ["mensaje"] = "OK" });
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("elimina_carrito_compra")]
    public HttpResponseData elimina_carrito_compra(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "elimina_carrito_compra")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            int id_usuario = int.Parse(req.Query["id_usuario"]);
            string token = req.Query["token"];
            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, id_usuario, token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            var pares = new List<(int id_articulo, int cantidad)>();
            using (var cmd = new MySqlCommand(
                "SELECT id_articulo,cantidad FROM carrito_compra WHERE id_usuario=@u", con))
            {
                cmd.Parameters.AddWithValue("@u", id_usuario);
                using var r = cmd.ExecuteReader();
                while (r.Read()) pares.Add((r.GetInt32(0), r.GetInt32(1)));
            }

            using var tx = con.BeginTransaction();
            try
            {
                foreach (var (id_articulo, cantidad_carrito) in pares)
                {
                    int cantidad_stock = 0;
                    using (var cmd = new MySqlCommand(
                        "SELECT cantidad FROM stock WHERE id_articulo=@i", con, tx))
                    {
                        cmd.Parameters.AddWithValue("@i", id_articulo);
                        using var r = cmd.ExecuteReader();
                        if (r.Read()) cantidad_stock = r.GetInt32(0);
                    }
                    using (var cmd = new MySqlCommand(
                        "UPDATE stock SET cantidad=@c WHERE id_articulo=@i", con, tx))
                    {
                        cmd.Parameters.AddWithValue("@c", cantidad_stock + cantidad_carrito);
                        cmd.Parameters.AddWithValue("@i", id_articulo);
                        cmd.ExecuteNonQuery();
                    }
                }
                using (var cmd = new MySqlCommand(
                    "DELETE FROM carrito_compra WHERE id_usuario=@u", con, tx))
                {
                    cmd.Parameters.AddWithValue("@u", id_usuario);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }

            return Respuesta(req, 200, new Dictionary<string, object> { ["mensaje"] = "OK" });
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }

    [Function("consulta_carrito")]
    public HttpResponseData consulta_carrito(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "consulta_carrito")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            int id_usuario = int.Parse(req.Query["id_usuario"]);
            string token = req.Query["token"];
            using var con = new MySqlConnection(ObtenerCadenaConexion(context));
            con.Open();
            if (!VerificaAcceso(con, id_usuario, token))
                return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = "Acceso denegado" });

            using var cmd = new MySqlCommand(
                "SELECT a.id_articulo,a.nombre,a.precio,b.cantidad,c.fotografia FROM stock a INNER JOIN carrito_compra b ON a.id_articulo=b.id_articulo LEFT OUTER JOIN fotos_articulos c ON a.id_articulo=c.id_articulo WHERE b.id_usuario=@u", con);
            cmd.Parameters.AddWithValue("@u", id_usuario);
            using var r = cmd.ExecuteReader();
            var lista = new List<Dictionary<string, object>>();
            while (r.Read())
            {
                lista.Add(new Dictionary<string, object>
                {
                    ["id_articulo"] = r.GetInt32(0),
                    ["nombre"] = r.GetString(1),
                    ["precio"] = r.GetDecimal(2),
                    ["cantidad"] = r.GetInt32(3),
                    ["fotografia"] = r.IsDBNull(4) ? null : r.GetFieldValue<byte[]>(4)
                });
            }
            return Respuesta(req, 200, lista);
        }
        catch (Exception e)
        {
            return Respuesta(req, 400, new Dictionary<string, object> { ["mensaje"] = e.Message });
        }
    }
}

