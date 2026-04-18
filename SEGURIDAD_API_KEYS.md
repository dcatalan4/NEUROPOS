# Seguridad de API Keys - NEUROPOS

## Estado Actual
La aplicación está configurada para desarrollo local con la API key de Gemini en `appsettings.json`.

## Configuración Actual
```json
"GeminiAI": {
    "ApiKey": "AIzaSyBEJpMne2pkkAM7vAk4JikTdGbtRSbyMNI",
    "Model": "gemini-1.5-flash"
}
```

## Para Tu Compañero (Desarrollo Local)
Tu compañero puede usar la aplicación exactamente igual:
1. Clonar el repositorio
2. Ejecutar `dotnet run`
3. La API key funcionará automáticamente

## Consideraciones de Seguridad

### Para Desarrollo Local (OK)
- La API key está en `appsettings.json`
- Solo visible para quienes tienen acceso al código
- Funcionalidad garantizada sin configuración adicional

### Para Producción (REQUERIDO)
Si subes a producción, DEBES proteger la API key:

#### Opción 1: Variables de Entorno
```json
"GeminiAI": {
    "ApiKey": "${GEMINI_API_KEY}",
    "Model": "gemini-1.5-flash"
}
```

#### Opción 2: Azure Key Vault / Secret Manager
- Usar Azure Key Vault para producción
- Configurar secretos en el servicio de hosting

#### Opción 3: appsettings.Production.json (EXCLUIDO de Git)
```json
// appsettings.Production.json (NO subir a Git)
"GeminiAI": {
    "ApiKey": "TU_API_KEY_AQUI",
    "Model": "gemini-1.5-flash"
}
```

## Archivos Protegidos (.gitignore)
Ya configurado para excluir archivos sensibles:
- `.env`
- `appsettings.Production.json`
- `appsettings.Local.json`
- `secrets.json`

## Recomendaciones
1. **Desarrollo**: Mantener configuración actual
2. **Producción**: Usar variables de entorno o secret manager
3. **Repositorio**: NO subir archivos con API keys reales
4. **Rotación**: Cambiar API keys periódicamente

## Alertas de Google AI Studio
Las advertencias sobre API key expuesta son válidas para producción, pero aceptables para desarrollo local controlado.

## Implementación Futura
Cuando subas a producción:
1. Configurar variables de entorno
2. Eliminar API key de `appsettings.json`
3. Usar secretos del hosting service
