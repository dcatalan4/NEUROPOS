using ControlInventario.Models.IA.Comunes;

namespace ControlInventario.Models.IA
{
    public class PrediccionInventarioResponse
    {
        public string ProductoNombre { get; set; } = string.Empty;
        public int StockActual { get; set; }
        public int StockPredicho { get; set; }
        public List<DiaPrediccion> Predicciones { get; set; } = new();
        public string Recomendacion { get; set; } = string.Empty;
        
        // Nuevas propiedades para métricas avanzadas
        public decimal ConsumoDiarioPromedio { get; set; }
        public decimal DiasDeInventario { get; set; }
        public decimal RotacionMensual { get; set; }
        public string NivelServicio { get; set; } = string.Empty;
    }
}