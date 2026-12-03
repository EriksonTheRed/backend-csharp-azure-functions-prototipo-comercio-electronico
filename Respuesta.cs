using System.Text.Json.Serialization;

namespace Backend;

public class Respuesta
{
    [JsonPropertyName("mensaje")]
    public string? mensaje { get; set; }

    public Respuesta() { }

    public Respuesta(string mensaje)
    {
        this.mensaje = mensaje;
    }
}