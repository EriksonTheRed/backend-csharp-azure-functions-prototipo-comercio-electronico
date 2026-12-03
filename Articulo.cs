using System.Text.Json.Serialization;

namespace Backend;

public class Articulo
{
    [JsonPropertyName("id_articulo")]
    public int? id_articulo { get; set; }

    [JsonPropertyName("nombre")]
    public string? nombre { get; set; }

    [JsonPropertyName("descripcion")]
    public string? descripcion { get; set; }

    [JsonPropertyName("precio")]
    public decimal? precio { get; set; }

    [JsonPropertyName("cantidad")]
    public int? cantidad { get; set; }

    [JsonPropertyName("fotografia")]
    public byte[]? fotografia { get; set; }

    [JsonPropertyName("id_usuario")]
    public int? id_usuario { get; set; }

    [JsonPropertyName("token")]
    public string? token { get; set; }
}