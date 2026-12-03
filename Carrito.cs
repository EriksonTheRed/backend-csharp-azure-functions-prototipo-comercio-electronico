using System.Text.Json.Serialization;

namespace Backend;

public class Carrito
{
    [JsonPropertyName("id_articulo")]
    public int? id_articulo { get; set; }

    [JsonPropertyName("cantidad")]
    public int? cantidad { get; set; }

    [JsonPropertyName("id_usuario")]
    public int? id_usuario { get; set; }

    [JsonPropertyName("token")]
    public string? token { get; set; }
}