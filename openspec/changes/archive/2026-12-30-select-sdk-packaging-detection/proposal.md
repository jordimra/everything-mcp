# Proposal

## Why

El servidor MCP necesita operar en máquinas donde **no existe el SDK de desarrollo instalado**: las DLL del SDK vendorado en `sdk/` están excluidas de control de versiones y la detección de Everything no puede asumir rutas fijas de instalación. Sin una estrategia documentada de empaquetado, detección y gestión de errores, la implementación arrancaría con decisiones implícitas que chocan con las restricciones ya aprobadas (stdio, x64 prioritario, sin operaciones destructivas).

## What Changes

- Se analiza la **distribución de la DLL** del SDK (incluir en el paquete vs separada; implicaciones de la licencia MIT; gestión de las DLL no versionadas en git).
- Se define la **detección de Everything** sin rutas fijas: instalación vs ejecución, disponibilidad del IPC y comportamiento ante ausencia.
- Se resuelve la **arquitectura** proceso/DLL (x64 principal; ARM64/x86 sin complejidad innecesaria).
- Se propone la **gestión de errores** accionables y sin fallos silenciosos (DLL ausente, arquitectura incompatible, IPC no disponible, versión incompatible).
- Se propone una **estructura de distribución** reproducible (qué archivos acompañan al servidor).
- Se formula una recomendación justificada y la lista de decisiones que requieren aprobación explícita del usuario.
- **Sin cambios de código ni de comportamiento**: cambio exclusivamente de análisis/documentación (`skip_specs: true`). Las specs del sistema se definirán en el change de implementación.

## Capabilities

### New Capabilities

Ninguna. Decisión tecnológica registrada en `design.md`; no hay comportamiento observable nuevo que spec-ificar.

### Modified Capabilities

Ninguna.

## Impact

- Change de implementación posterior: estructura de publish, capa de detección/errores de la integración con Everything, contenido del paquete distribuido.
- Documentación: tras la aprobación del usuario, actualizar `AGENTS.md` (pendientes → aprobadas) y el `context` de `openspec/config.yaml`.
- Decisiones aprobadas que se respetan sin modificación: runtime C#/.NET 10, SDK v2 oficial vía P/Invoke, transporte stdio, `Everything64.dll` como objetivo actual, `sdk/` no versionado, sin rutas fijas, sin operaciones destructivas.
- No afecta a código existente (no hay código todavía).
