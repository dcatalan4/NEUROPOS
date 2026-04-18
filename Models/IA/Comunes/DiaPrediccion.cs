namespace ControlInventario.Models.IA.Comunes
{
    public class DiaPrediccion
    {
        public string Fecha { get; set; } = string.Empty;
        public int StockEstimado { get; set; }
        public int VentasEstimadas { get; set; }
    }
}