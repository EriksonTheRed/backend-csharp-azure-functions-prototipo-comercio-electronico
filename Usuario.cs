using System;
using System.Text.Json.Serialization;

namespace Backend;

public class Usuario
{
    [JsonPropertyName("email")]
    public string? email { get; set; }

    [JsonPropertyName("password")]
    public string? password { get; set; }

    [JsonPropertyName("nombre")]
    public string? nombre { get; set; }

    [JsonPropertyName("apellido_paterno")]
    public string? apellido_paterno { get; set; }

    [JsonPropertyName("apellido_materno")]
    public string? apellido_materno { get; set; }

    [JsonPropertyName("fecha_nacimiento")]
    public DateTime? fecha_nacimiento { get; set; }

    [JsonPropertyName("telefono")]
    public long? telefono { get; set; }

    [JsonPropertyName("genero")]
    public string? genero { get; set; }

    [JsonPropertyName("foto")]
    public byte[]? foto { get; set; }
}