namespace ControlInventario.Models.IA.Comunes
{
    public class ProductoRecomendado
    {
        public int ProductoId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Motivo { get; set; } = string.Empty;
        public decimal Precio { get; set; }
        public int StockDisponible { get; set; }
    }
}