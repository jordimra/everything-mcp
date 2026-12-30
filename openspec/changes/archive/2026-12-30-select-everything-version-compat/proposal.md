# Proposal

## Why

Queda por decidir la política de versiones de Everything que soportará `everything-mcp`: la documentación del SDK v2 exige **Everything 1.4.1** para buena parte de la API que el proyecto necesita (orden, flags de petición, metadatos), y la compatibilidad con **Everything 1.5** no está verificada — la documentación oficial de voidtools sitúa el SDK de 1.5 en un mecanismo totalmente distinto (named pipes, API `Everything3_*`), no cubierto por el SDK v2 aprobado. Sin esta decisión, la implementación no puede definir la sonda de versión, los mensajes de error ni el alcance prometido a los agentes.

## What Changes

- Se identifica la **versión mínima** realmente soportada y las diferencias relevantes entre builds 1.4.x.
- Se analiza la compatibilidad del SDK v2 con **Everything 1.5 alpha**, distinguiendo compatibilidad documentada / probable / pendiente de pruebas.
- Se define la **detección de versión** en ejecución (`GetMajorVersion`/`GetMinorVersion`/`GetRevision`/`GetBuildNumber`, verificado: son comandos IPC) y el tratamiento de versiones desconocidas.
- Se propone la **estrategia de compatibilidad** (versión mínima, recomendada, implementación única o dual) y el **comportamiento ante incompatibilidades** (sin bloquear el arranque, sin tratar lo no verificado como compatible).
- Se listan las **pruebas necesarias** y las decisiones pendientes de aprobación explícita.
- **Sin cambios de código ni de comportamiento**: decisión documental (`skip_specs: true`). Las specs del sistema se definirán en el change de implementación.

## Capabilities

### New Capabilities

Ninguna. Decisión tecnológica registrada en `design.md`; el comportamiento observable del servidor (sonda de versión, errores) se spec-ificará en el change de implementación.

### Modified Capabilities

Ninguna.

## Impact

- Change de implementación posterior: sonda de versión/compatibilidad de la capa de detección (decisión de empaquetado ya aprobada), mensajes de error de las herramientas, alcance documentado del servidor.
- Documentación: tras la aprobación del usuario, actualizar `AGENTS.md` y el `context` de `openspec/config.yaml` (esta era la última decisión de versiones pendiente).
- Decisiones aprobadas que se respetan sin modificación: C#/.NET 10, P/Invoke, SDK v2 oficial, transporte stdio, C1 (descarga del SDK oficial en build), win-x64.
- No afecta a código existente (no hay código todavía).
