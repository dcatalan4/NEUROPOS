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
        Task<string> AnalizarMargenGananciaAsync(string datosVentas);
        Task<string> PredecirVentasAsync(string datosVentas);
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

        public async Task<string> AnalizarMargenGananciaAsync(string datosVentas)
        {
            var prompt = $@"
Eres un experto en análisis financiero y negocios. Analiza los siguientes datos de ventas y proporciona insights detallados sobre márgenes de ganancia:

{datosVentas}

Analiza estos datos y proporciona:
1. Evaluación general del margen de ganancia
2. Identificación de productos más rentables
3. Detección de productos con baja rentabilidad
4. Recomendaciones estratégicas específicas
5. Insights accionables para mejorar la rentabilidad

Responde en formato JSON con esta estructura:
{{
  ""margenGeneral"": number,
  ""evaluacion"": ""string"",
  ""productosTop"": [
    {{
      ""nombre"": ""string"",
      ""ganancia"": number,
      ""margen"": number,
      ""cantidad"": number,
      ""analisis"": ""string""
    }}
  ],
  ""productosBajaGanancia"": [
    {{
      ""nombre"": ""string"",
      ""margen"": number,
      ""recomendacion"": ""string""
    }}
  ],
  ""insights"": [
    ""string"",
    ""string""
  ],
  ""recomendacionesEstrategicas"": [
    ""string"",
    ""string"",
    ""string""
  ],
  ""confianza"": ""string""
}}";

            // Llamar a Gemini API
            return await CallGeminiAsync(prompt);
        }

        public async Task<string> PredecirVentasAsync(string datosVentas)
        {
            var prompt = $@"
Eres un experto en análisis de ventas y predicciones comerciales. Analiza los siguientes datos históricos de ventas y proporciona predicciones precisas:

{datosVentas}

Analiza estos datos y proporciona:
1. Predicción de ventas para mañana
2. Predicción de ventas para la próxima semana
3. Identificación de productos con mayor potencial de ventas
4. Tendencias y patrones de comportamiento
5. Recomendaciones estratégicas para maximizar ventas

Responde en formato JSON con esta estructura:
{{
  ""ventasManana"": number,
  ""ventasSemana"": number,
  ""tendencia"": ""string"",
  ""productosTop"": [
    {{
      ""nombre"": ""string"",
      ""prediccion"": number,
      ""razon"": ""string""
    }}
  ],
  ""insights"": [
    ""string"",
    ""string"",
    ""string"",
    ""string""
  ],
  ""recomendaciones"": [
    ""string"",
    ""string"",
    ""string""
  ],
  ""confianza"": ""string""
}}";

            // Llamar a Gemini API
            return await CallGeminiAsync(prompt);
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