namespace ControlInventario.Models.IA
{
    public class AsistenteVentasRequest
    {
        public string Consulta { get; set; } = string.Empty;
        public int? ClienteId { get; set; }
    }
}