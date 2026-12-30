# Tasks

## Decisión de empaquetado y detección del SDK (sin implementación)

- [x] 1. El usuario revisa la comparativa, la recomendación (DLL incluida en el paquete con fallback de descarga en build; detección por sonda IPC del SDK; publish win-x64) y las alternativas descartadas en `design.md`.
- [x] 2. El usuario aprueba explícitamente cada decisión listada en "Decisiones que requieren aprobación explícita", o sustituye alguna. **Ninguna alternativa queda adoptada sin aprobación expresa; no marcar esta tarea ni ninguna posterior sin ella.**
- [x] 3. Registrar las decisiones aprobadas: actualizar `AGENTS.md` (secciones "Decisiones pendientes"/"Decisiones aprobadas") y el `context` de `openspec/config.yaml`.
- [x] 4. Dejar constancia para el change de implementación de las validaciones pendientes listadas en `design.md` (P1 bitness mixta x64↔x86, P2 DLL nativa en .NET 10 según publish strategy, P3 URL oficial del SDK, P4 detección de instalación, P5 Everything 1.5 alpha).
