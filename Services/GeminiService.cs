using ControlInventario.Models;
using ControlInventario.Models.IA;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.Json;

namespace ControlInventario.Services
{
    public interface IGeminiService
    {
        Task<PrediccionInventarioResponse> PredecirInventarioAsync(PrediccionInventarioRequest request);
        Task<AsistenteVentasResponse> AsistenteVentasAsync(AsistenteVentasRequest request);
    }

    public class GeminiService : IGeminiService
    {
        private readonly IConfiguration _configuration;
        private readonly ControlNeuroPosContext _context;
        private readonly string _apiKey;
        private readonly string _model;

        public GeminiService(IConfiguration configuration, ControlNeuroPosContext context)
        {
            _configuration = configuration;
            _context = context;
            _apiKey = _configuration["GeminiAI:ApiKey"];
            _model = _configuration["GeminiAI:Model"];
        }

        public async Task<PrediccionInventarioResponse> PredecirInventarioAsync(PrediccionInventarioRequest request)
        {
            // Obtener datos del producto
            var producto = await _context.Productos.FindAsync(request.ProductoId);
            if (producto == null) throw new Exception("Producto no encontrado");

            // Obtener historial de ventas
            var ventas = await _context.DetalleVenta
                .Include(dv => dv.IdVentaNavigation)
                .Where(dv => dv.IdProducto == request.ProductoId)
                .Where(dv => dv.IdVentaNavigation.Fecha >= DateTime.Now.AddDays(-90))
                .ToListAsync();

            // Construir prompt para Gemini
            var prompt = $@"
Analiza los siguientes datos de ventas y predice el inventario:

Producto: {producto.Nombre}
Stock Actual: {producto.StockActual}
Precio Venta: Q{producto.PrecioVenta}

Historial de ventas últimos 90 días:
{string.Join("\n", ventas.Select(v => $"Fecha: {v.IdVentaNavigation.Fecha:dd/MM}, Cantidad: {v.Cantidad}"))}

Predice el stock para los próximos {request.DiasPrediccion} días y da recomendaciones.
Responde en formato JSON con:
{{
  ""stockPredicho"": number,
  ""recomendacion"": ""string"",
  ""predicciones"": [
    {{
      ""fecha"": ""YYYY-MM-DD"",
      ""stockEstimado"": number,
      ""ventasEstimadas"": number
    }}
  ]
}}";

            // Llamar a Gemini API
            var response = await CallGeminiAsync(prompt);
            
            // Parsear respuesta y retornar
            return JsonSerializer.Deserialize<PrediccionInventarioResponse>(response);
        }

        public async Task<AsistenteVentasResponse> AsistenteVentasAsync(AsistenteVentasRequest request)
        {
            // Construir prompt para el asistente
            var prompt = $@"
Eres un asistente de ventas experto. Responde a la siguiente consulta de manera profesional y útil:

Consulta: {request.Consulta}

Proporciona recomendaciones de productos si es relevante.
Responde en formato JSON con:
{{
  ""respuesta"": ""string"",
  ""productosRecomendados"": [
    {{
      ""productoId"": number,
      ""nombre"": ""string"",
      ""motivo"": ""string"",
      ""precio"": number,
      ""stockDisponible"": number
    }}
  ]
}}";

            // Llamar a Gemini API
            var response = await CallGeminiAsync(prompt);
            
            // Parsear respuesta y retornar
            return JsonSerializer.Deserialize<AsistenteVentasResponse>(response);
        }

        private async Task<string> CallGeminiAsync(string prompt)
        {
            using var httpClient = new HttpClient();
            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = prompt }
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync(
                $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent?key={_apiKey}",
                content);

            response.EnsureSuccessStatusCode();
            var responseString = await response.Content.ReadAsStringAsync();
            
            // Extraer texto de respuesta Gemini
            using var doc = JsonDocument.Parse(responseString);
            return doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();
        }
    }
}