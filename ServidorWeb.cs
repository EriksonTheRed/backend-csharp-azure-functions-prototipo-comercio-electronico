using System;
using System.IO;
using System.Net;
using System.Net.Mime;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace Backend;

public class ServidorWeb
{
    private readonly ILogger _logger;

    public ServidorWeb(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<ServidorWeb>();
    }

    [Function("ServerWeb")]
    public HttpResponseData Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "ServerWeb")] HttpRequestData req,
        FunctionContext context)
    {
        try
        {
            string path = req.Query["path"];
            if (string.IsNullOrEmpty(path)) path = "index.html";

            string root = Environment.GetEnvironmentVariable("ROOT");
            if (string.IsNullOrEmpty(root)) root = "/t8pm2021630081";

            string filePath = Path.Combine(root, path);
            filePath = Path.GetFullPath(filePath);

            if (!filePath.StartsWith(Path.GetFullPath(root)))
                return Respuesta(req, 403, "Acceso denegado");

            if (!File.Exists(filePath))
                return Respuesta(req, 404, "Archivo no encontrado: " + path);

            string contentType = ObtenerContentType(Path.GetExtension(filePath));
            byte[] contenido = File.ReadAllBytes(filePath);

            var res = req.CreateResponse(HttpStatusCode.OK);
            res.Headers.Add("Content-Type", contentType);
            res.WriteBytes(contenido);
            return res;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "ServerWeb");
            return Respuesta(req, 500, e.Message);
        }
    }

    private static string ObtenerContentType(string extension)
    {
        return extension.ToLower() switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "application/javascript; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".svg" => "image/svg+xml",
            ".ico" => "image/x-icon",
            _ => "application/octet-stream"
        };
    }

    private static HttpResponseData Respuesta(HttpRequestData req, int codigo, string cuerpo)
    {
        var res = req.CreateResponse((HttpStatusCode)codigo);
        res.Headers.Add("Content-Type", "text/plain; charset=utf-8");
        res.WriteString(cuerpo);
        return res;
    }
}
