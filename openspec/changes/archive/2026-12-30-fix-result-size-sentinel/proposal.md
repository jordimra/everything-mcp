# Proposal

## Why

La verificación end-to-end del servidor desplegado (vía OpenCode) detectó que las carpetas y volúmenes devuelven `size: -1` — el centinela de Everything para "sin tamaño" — en lugar de representarse como no disponible. Esto contradice el requisito principal de la spec `result-metadata` ("representarlo explícitamente como no disponible, sin confundirlo con un valor cero o vacío real") y deja además una inconsistencia semántica entre spec ("el campo aparece como no disponible (nulo)"), README ("los valores no disponibles se omiten") e implementación (serialización con omisión de nulos + centinela sin mapear).

## What Changes

- **Fix de implementación**: mapear los tamaños negativos del SDK (centinela "sin tamaño") a no disponible en la lectura de resultados (`EverythingClient.ReadItems`).
- **Spec `result-metadata` (MODIFIED)**: precisar el requisito "Representación de valores no disponibles" — un campo solicitado que Everything no provee (incluido el centinela de tamaño negativo) se representa como no disponible **omitiendo el campo** de la respuesta; nunca se devuelve el centinela, un cero ni un valor engañoso. Se armoniza la redacción con el README y la serialización reales.
- **Pruebas**: pruebas unitarias del mapeo (centinela → no disponible; cero real y tamaños positivos se conservan).
- **Documentación**: comprobación de coherencia del README (ya documenta la omisión).
- **Rebuild y re-despliegue** del paquete con el destino parameterizado (`-DeployTo` / variable de entorno; la ruta nunca se guarda en ficheros del repo).
- **Sin cambios de comportamiento más allá del fix**: búsqueda, metadatos solicitados, stats y errores quedan intactos.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `result-metadata`: el requisito "Representación de valores no disponibles" se modifica para definir la representación exacta (omisión del campo como forma de "no disponible"), cubrir el centinela de tamaño negativo del SDK y añadir un escenario de carpetas/volúmenes sin tamaño.

## Impact

- Código: `src/EverythingMcp.Integration/EverythingClient.cs` (mapeo de centinela) + pruebas en `tests/EverythingMcp.Tests/`.
- Specs: delta MODIFIED de `result-metadata` (se sincronizará con la spec principal al archivar).
- Paquete distribuido: requiere rebuild y re-despliegue (destino parameterizado).
- Versionado: corrección → al archivar, subida de **patch** (`0.1.0` → `0.1.1`) y regeneración de `build` (directiva padre).
- No afecta a decisiones arquitectónicas aprobadas (runtime, transporte, empaquetado, compatibilidad y publicación siguen vigentes).
