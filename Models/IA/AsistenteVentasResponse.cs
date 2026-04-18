using ControlInventario.Models.IA.Comunes;

namespace ControlInventario.Models.IA
{
    public class AsistenteVentasResponse
    {
        public string Respuesta { get; set; } = string.Empty;
        public List<ProductoRecomendado> ProductosRecomendados { get; set; } = new();
    }
}