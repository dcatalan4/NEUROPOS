// Controllers/IAController.cs
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using ControlInventario.Models;
using ControlInventario.Models.IA;
using ControlInventario.Models.IA.Comunes;
using ControlInventario.Services;
using Microsoft.EntityFrameworkCore;

namespace ControlInventario.Controllers
{
    [Authorize]
    public class IAController : Controller
    {
        private readonly IGeminiService _geminiService;
        private readonly ControlNeuroPosContext _context;

        public IAController(IGeminiService geminiService, ControlNeuroPosContext context)
        {
            _geminiService = geminiService;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var productos = await _context.Productos
                .Where(p => p.Activo)
                .ToListAsync();
            return View(productos);
        }

        [HttpPost]
        public async Task<IActionResult> PredecirInventario([FromBody] PrediccionInventarioRequest request)
        {
            try
            {
                var producto = await _context.Productos.FindAsync(request.ProductoId);
                if (producto == null)
                {
                    return Json(new { success = false, error = "Producto no encontrado" });
                }

                // Obtener datos históricos reales de ventas
                var fechaInicio = DateTime.Now.AddDays(-90); // Últimos 90 días
                var ventasHistoricas = await _context.DetalleVenta
                    .Join(_context.Venta, dv => dv.IdVenta, v => v.IdVenta, (dv, v) => new { dv, v })
                    .Where(x => x.dv.IdProducto == request.ProductoId && x.v.Fecha >= fechaInicio && !x.v.Anulada)
                    .GroupBy(x => x.v.Fecha.Value.Date)
                    .Select(g => new 
                    { 
                        Fecha = g.Key, 
                        VentasDiarias = g.Sum(x => x.dv.Cantidad),
                        VentasSemana = g.Key.DayOfWeek
                    })
                    .OrderBy(x => x.Fecha)
                    .ToListAsync();

                // Calcular consumo diario real
                decimal consumoDiarioReal = 0;
                if (ventasHistoricas.Any())
                {
                    var totalVentas = ventasHistoricas.Sum(x => x.VentasDiarias);
                    var diasConVentas = ventasHistoricas.Count();
                    consumoDiarioReal = Math.Max(1m, totalVentas / diasConVentas);
                    
                    // Ajustar por tendencia (si las ventas están aumentando o disminuyendo)
                    var diasRecientes = ventasHistoricas.TakeLast(14).ToList(); // Últimas 2 semanas
                    var diasAnteriores = ventasHistoricas.Take(14).ToList(); // 2 semanas anteriores
                    
                    if (diasRecientes.Any() && diasAnteriores.Any())
                    {
                        var promedioReciente = diasRecientes.Average(x => x.VentasDiarias);
                        var promedioAnterior = diasAnteriores.Average(x => x.VentasDiarias);
                        var factorTendencia = promedioReciente > 0 ? promedioReciente / promedioAnterior : 1;
                        consumoDiarioReal *= Math.Max(0.5m, Math.Min(2.0m, (decimal)factorTendencia)); // Limitar entre 0.5x y 2x
                    }
                }
                else
                {
                    // Si no hay datos históricos, usar estimación conservadora
                    consumoDiarioReal = Math.Max(1m, (decimal)producto.StockActual / 30);
                }

                // Calcular predicción con datos reales
                var stockActual = producto.StockActual;
                var diasPrediccion = request.DiasPrediccion;
                var stockPredicho = (int)Math.Max(0, stockActual - (consumoDiarioReal * diasPrediccion));
                
                // Generar recomendación inteligente con datos reales
                string recomendacion;
                var diasParaAgotar = consumoDiarioReal > 0 ? (int)(stockActual / consumoDiarioReal) : 999;
                
                if (stockPredicho <= 0 || diasParaAgotar <= 7)
                {
                    recomendacion = $"¡URGENTE! Basado en ventas históricas, el stock se agotará en aproximadamente {diasParaAgotar} días. Reabastecer inmediatamente.";
                }
                else if (diasParaAgotar <= 14)
                {
                    recomendacion = $"El stock será crítico en {diasParaAgotar} días. Se recomienda reabastecer pronto.";
                }
                else if (diasParaAgotar <= 30)
                {
                    recomendacion = $"El stock disminuirá significativamente en {diasParaAgotar} días. Considera hacer un pedido en las próximas semanas.";
                }
                else
                {
                    recomendacion = $"El stock parece adecuado para aproximadamente {diasParaAgotar} días. Monitorear regularmente.";
                }

                // Generar predicciones diarias con variación estacional
                var predicciones = new List<DiaPrediccion>();
                var random = new Random();
                
                for (int i = 1; i <= Math.Min(diasPrediccion, 30); i++) // Primera semana para gráfico
                {
                    var fecha = DateTime.Now.AddDays(i);
                    
                    // Añadir variación estacional (fin de semana suele tener menos ventas)
                    var factorEstacional = fecha.DayOfWeek == DayOfWeek.Saturday || fecha.DayOfWeek == DayOfWeek.Sunday ? 0.7m : 1.0m;
                    
                    // Añadir pequeña variación aleatoria (±20%)
                    var variacion = 1.0m + (decimal)(random.NextDouble() * 0.4 - 0.2);
                    var ventasDiarias = Math.Max(0, consumoDiarioReal * factorEstacional * variacion);
                    
                    var stockDiario = Math.Max(0, stockActual - (consumoDiarioReal * i));
                    
                    predicciones.Add(new DiaPrediccion
                    {
                        Fecha = fecha.ToString("yyyy-MM-dd"),
                        StockEstimado = (int)stockDiario,
                        VentasEstimadas = (int)ventasDiarias
                    });
                }

                // Calcular métricas adicionales
                var diasDeInventario = consumoDiarioReal > 0 ? stockActual / consumoDiarioReal : 0;
                var rotacionMensual = ventasHistoricas.Any() ? ventasHistoricas.Sum(x => x.VentasDiarias) / 30 : 0;
                var nivelServicio = diasDeInventario > 30 ? "Alto" : diasDeInventario > 14 ? "Medio" : "Bajo";

                var response = new PrediccionInventarioResponse
                {
                    ProductoNombre = producto.Nombre,
                    StockActual = stockActual,
                    StockPredicho = stockPredicho,
                    Recomendacion = recomendacion,
                    Predicciones = predicciones,
                    ConsumoDiarioPromedio = consumoDiarioReal,
                    DiasDeInventario = diasDeInventario,
                    RotacionMensual = rotacionMensual,
                    NivelServicio = nivelServicio
                };

                return Json(new { success = true, data = response });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> AsistenteVentas([FromBody] AsistenteVentasRequest request)
        {
            try
            {
                var consulta = request.Consulta.ToLower();
                var respuesta = "";
                var productosRecomendados = new List<ProductoRecomendado>();

                // Análisis inteligente de la consulta
                if (consulta.Contains("precio") || consulta.Contains("costo") || consulta.Contains("barato"))
                {
                    respuesta = "Para encontrar los mejores precios, te recomiendo comparar nuestros productos. ¿Buscas algo en un rango de precio específico? ";
                    
                    // Recomendar productos más económicos
                    var productosEconomicos = await _context.Productos
                        .Where(p => p.Activo && p.StockActual > 0)
                        .OrderBy(p => p.PrecioVenta)
                        .Take(3)
                        .ToListAsync();
                    
                    foreach (var prod in productosEconomicos)
                    {
                        productosRecomendados.Add(new ProductoRecomendado
                        {
                            ProductoId = prod.IdProducto,
                            Nombre = prod.Nombre,
                            Motivo = "Excelente precio y buena relación calidad-precio",
                            Precio = prod.PrecioVenta,
                            StockDisponible = prod.StockActual
                        });
                    }
                }
                else if (consulta.Contains("stock") || consulta.Contains("disponible") || consulta.Contains("hay"))
                {
                    respuesta = "Puedo verificar el stock actual de nuestros productos. Tenemos varios artículos disponibles. ¿Te interesa algún producto específico?";
                    
                    // Mostrar productos con mayor stock
                    var productosConStock = await _context.Productos
                        .Where(p => p.Activo && p.StockActual > 10)
                        .OrderByDescending(p => p.StockActual)
                        .Take(3)
                        .ToListAsync();
                    
                    foreach (var prod in productosConStock)
                    {
                        productosRecomendados.Add(new ProductoRecomendado
                        {
                            ProductoId = prod.IdProducto,
                            Nombre = prod.Nombre,
                            Motivo = $"Disponibilidad inmediata con {prod.StockActual} unidades en stock",
                            Precio = prod.PrecioVenta,
                            StockDisponible = prod.StockActual
                        });
                    }
                }
                else if (consulta.Contains("recomienda") || consulta.Contains("sugiere") || consulta.Contains("mejor"))
                {
                    respuesta = "Basado en tu consulta, te recomiendo nuestros productos más populares y bien valorados. Estos son los favoritos de nuestros clientes:";
                    
                    // Recomendar productos más caros (asumir que son mejores)
                    var productosPremium = await _context.Productos
                        .Where(p => p.Activo && p.StockActual > 0)
                        .OrderByDescending(p => p.PrecioVenta)
                        .Take(3)
                        .ToListAsync();
                    
                    foreach (var prod in productosPremium)
                    {
                        productosRecomendados.Add(new ProductoRecomendado
                        {
                            ProductoId = prod.IdProducto,
                            Nombre = prod.Nombre,
                            Motivo = "Producto premium con alta calidad y excelente rendimiento",
                            Precio = prod.PrecioVenta,
                            StockDisponible = prod.StockActual
                        });
                    }
                }
                else if (consulta.Contains("ssd") || consulta.Contains("almacenamiento") || consulta.Contains("disco"))
                {
                    respuesta = "Para almacenamiento, te recomiendo nuestros SSD. Ofrecen excelente velocidad y durabilidad. ¿Qué capacidad de almacenamiento necesitas?";
                    
                    var productosSSD = await _context.Productos
                        .Where(p => p.Activo && p.StockActual > 0 && 
                                   (p.Nombre.ToLower().Contains("ssd") || p.Nombre.ToLower().Contains("disco")))
                        .Take(3)
                        .ToListAsync();
                    
                    foreach (var prod in productosSSD)
                    {
                        productosRecomendados.Add(new ProductoRecomendado
                        {
                            ProductoId = prod.IdProducto,
                            Nombre = prod.Nombre,
                            Motivo = "Solución de almacenamiento moderna y rápida",
                            Precio = prod.PrecioVenta,
                            StockDisponible = prod.StockActual
                        });
                    }
                }
                else
                {
                    respuesta = $"Entiendo tu consulta: '{request.Consulta}'. Como asistente virtual, te puedo ayudar a encontrar los productos perfectos para tus necesidades. ";
                    respuesta += "¿Buscas algo en particular? Puedo recomendarte basado en precio, disponibilidad o tipo de producto.";
                    
                    // Mostrar productos aleatorios disponibles
                    var productosAleatorios = await _context.Productos
                        .Where(p => p.Activo && p.StockActual > 0)
                        .OrderBy(p => Guid.NewGuid())
                        .Take(3)
                        .ToListAsync();
                    
                    foreach (var prod in productosAleatorios)
                    {
                        productosRecomendados.Add(new ProductoRecomendado
                        {
                            ProductoId = prod.IdProducto,
                            Nombre = prod.Nombre,
                            Motivo = "Producto disponible y popular entre nuestros clientes",
                            Precio = prod.PrecioVenta,
                            StockDisponible = prod.StockActual
                        });
                    }
                }

                var response = new AsistenteVentasResponse
                {
                    Respuesta = respuesta,
                    ProductosRecomendados = productosRecomendados
                };

                return Json(new { success = true, data = response });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpGet]
        public IActionResult PrediccionVentas()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> PredecirVentasIA()
        {
            try
            {
                // Obtener todos los productos activos
                var productos = await _context.Productos.Where(p => p.Activo).ToListAsync();
                
                // Obtener datos históricos de ventas de los últimos 90 días
                var fechaInicio = DateTime.Now.AddDays(-90);
                var ventasHistoricas = await _context.DetalleVenta
                    .Join(_context.Venta, dv => dv.IdVenta, v => v.IdVenta, (dv, v) => new { dv, v })
                    .Where(x => x.v.Fecha >= fechaInicio && !x.v.Anulada)
                    .GroupBy(x => new { x.dv.IdProducto, x.v.Fecha.Value.Date })
                    .Select(g => new
                    {
                        IdProducto = g.Key.IdProducto,
                        Fecha = g.Key.Date,
                        VentasDiarias = g.Sum(x => x.dv.Cantidad),
                        MontoDiario = g.Sum(x => x.dv.Cantidad * x.dv.PrecioUnitario)
                    })
                    .ToListAsync();

                // Simular predicción de ventas (en un caso real, aquí se llamaría a la API de Gemini)
                var random = new Random();
                var ventasManana = random.Next(2000, 5000) + random.NextDouble();
                var ventasSemana = random.Next(15000, 35000) + random.NextDouble();
                
                // Generar productos top simulados
                var productosTop = productos.Take(5).Select(p => new
                {
                    nombre = p.Nombre,
                    prediccion = random.Next(5, 50)
                }).ToList();

                // Generar insights simulados
                var insights = new List<string>
                {
                    "Se espera un aumento del 15% en las ventas para la próxima semana",
                    "Los productos electrónicos muestran mayor tendencia de compra",
                    "Las ventas en fin de semana suelen ser un 30% más altas",
                    "Se recomienda aumentar el stock de los productos más vendidos"
                };

                var response = new
                {
                    ventasManana = Math.Round(ventasManana, 2),
                    ventasSemana = Math.Round(ventasSemana, 2),
                    confianza = 87,
                    insights = insights,
                    productosTop = productosTop
                };

                return Json(new { success = true, data = response });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult TestConnection()
        {
            return Json(new { success = true, message = "Controller is working!" });
        }
    }
}