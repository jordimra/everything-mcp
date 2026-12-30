# Proposal

## Why

Las cinco decisiones arquitectónicas están adoptadas y archivadas (runtime C#/.NET 10, transporte stdio, empaquetado C1+win-x64, compatibilidad mínimo 1.4.1/objetivo 1.4.1.1032 x64, publicación NativeAOT condicionada a spike), pero el repositorio aún no contiene especificación alguna del sistema ni código: falta convertir esas decisiones y los requisitos del proyecto en una especificación de implementación completa, verificable y dividida en tareas con dependencias explícitas, de modo que la codificación posterior no requiera decisiones arquitectónicas fundamentales.

## What Changes

- Creación de la solución .NET (target `net10.0`, build con SDK 11 local) con separación explícita entre la capa de integración con Everything (P/Invoke sobre SDK v2) y la capa de protocolo MCP (`ModelContextProtocol`, stdio).
- Herramientas MCP de **solo consulta**: búsqueda de archivos/directorios (sintaxis y filtros del SDK, ordenación, paginación), metadatos de resultados y estadísticas/estado del índice.
- Detección de dependencias y compatibilidad: DLL del SDK, Everything instalado (best-effort)/en ejecución (sonda IPC), compuerta de versión (mínimo 1.4.1, rechazo informativo de >= 1.5), `GetTargetMachine` best-effort.
- Gestión de errores accionable y no bloqueante (DLL ausente, arquitectura incompatible, IPC no disponible, versión no soportada, error de consulta, timeout, parámetros inválidos, resultados vacíos), serialización interna de las llamadas al SDK, stdout reservado al protocolo y logs por stderr.
- Estrategia de pruebas (unitarias sin Everything, integración con Everything real 1.4.1.x, validaciones heredadas de los decision records: V1-V4, P1-P5, T1-T5, V-P1..V-P5) y empaquetado final conforme a lo aprobado (exe + `Everything64.dll` + `LICENSES.txt`, NativeAOT win-x64 condicionada a spike V-P1).
- Documentación: README de instalación/configuración/clientes MCP/herramientas/diagnóstico/limitaciones.
- **Nueva dependencia de desarrollo propuesta (requiere aprobación explícita)**: xUnit para las pruebas automatizadas. Las demás dependencias son las ya aprobadas (`ModelContextProtocol`; SDK de Everything vía C1).

## Capabilities

### New Capabilities

- `file-search`: búsqueda de archivos, directorios y volúmenes mediante el SDK de Everything: consultas de texto con la sintaxis y los flags del SDK (ruta, mayúsculas, palabra completa, regex), ordenación, paginación (offset/máximo), tipos de resultado y resultados vacíos.
- `result-metadata`: información detallada por resultado (nombre, ruta, ruta completa, extensión, tamaño, fechas, atributos) y semántica de valores opcionales/no disponibles.
- `index-info`: estadísticas del índice (resultados, totales, archivos, directorios), estado de carga de la base de datos y versión de Everything.
- `server-runtime`: comportamiento del servidor como proceso MCP stdio: arranque y ciclo de vida, stdout exclusivo del protocolo, stderr para diagnóstico, detección de dependencias y compuerta de versión, taxonomía de errores accionables sin bloqueo indefinido, serialización y cancelación del acceso al SDK, y garantía de solo-consulta (sin operaciones administrativas/destructivas).

### Modified Capabilities

Ninguna (no existen specs previas; inventario confirmado con `openspec list --specs`).

## Impact

- Código nuevo: solución con proyecto de integración (`EverythingMcp.Integration`), servidor MCP (`EverythingMcp.Server`) y pruebas (`EverythingMcp.Tests`); ningún código existente se modifica (greenfield).
- Dependencias: `ModelContextProtocol` (aprobada) y **xUnit (propuesta, requiere aprobación explícita del usuario)**; SDK de Everything obtenido en build vía C1 (decisión aprobada).
- Documentación: nuevo `README.md` y `LICENSES.txt` en el paquete; `AGENTS.md` y `openspec/config.yaml` se actualizarán al aprobar/aplicar las decisiones de esta proposal.
- Validaciones: las pendientes de los cinco decision records (V1-V4, P1-P5, T1-T5, V-P1..V-P5) se recogen como pruebas/validaciones explícitas en `tasks.md`; ninguna se da por superada.
- Versionado y commits conforme a las directivas padre (sin subida de versión por documentación; commit obligatorio al terminar apply/archive).
