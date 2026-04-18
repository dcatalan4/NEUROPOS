namespace ControlInventario.Models.IA
{
    public class PrediccionInventarioRequest
    {
        public int ProductoId { get; set; }
        public int DiasPrediccion { get; set; } = 30;
    }
}