# Tasks

## Decisión de estrategia de publicación y distribución (sin implementación)

- [x] 1. El usuario revisa la matriz de compatibilidad, la recomendación (NativeAOT win-x64 condicionada a spike de verificación, plan B self-contained single-file, framework-dependent excluida de distribución) y las estimaciones de rendimiento en `design.md`.
- [x] 2. El usuario aprueba explícitamente cada decisión listada en "Decisiones pendientes de aprobación explícita", o sustituye alguna. **Ninguna decisión queda adoptada sin aprobación expresa; no marcar esta tarea ni ninguna posterior sin ella.**
- [x] 3. Registrar las decisiones aprobadas: actualizar `AGENTS.md` (secciones "Decisiones pendientes"/"Decisiones aprobadas"; la de pendientes quedará vacía) y el `context` de `openspec/config.yaml`.
- [x] 4. Dejar constancia para el change de implementación de las validaciones pendientes (V-P1 spike AOT bloqueante, V-P2 medición real, V-P3 resolución de DLL bajo AOT, V-P4 plan B, V-P5 SDK de build) y de las heredadas vigentes (P1 bitness mixta, P3 URL oficial C1, P4 detección de instalación) listadas en `design.md`.
