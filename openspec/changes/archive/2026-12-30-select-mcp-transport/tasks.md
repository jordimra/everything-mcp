# Tasks

## Decisión de transporte MCP (sin implementación)

- [x] 1. El usuario revisa la comparativa, la recomendación (stdio, con Streamable HTTP descartado salvo requisito futuro de acceso remoto) y las configuraciones esperadas en `design.md`.
- [x] 2. El usuario aprueba, rechaza o sustituye explícitamente el transporte propuesto. **No marcar esta tarea ni ninguna posterior sin aprobación expresa.**
- [x] 3. Registrar la decisión aprobada: actualizar las secciones "Decisiones pendientes"/"Decisiones aprobadas" de `AGENTS.md` y añadir la restricción al `context` de `openspec/config.yaml`.
- [x] 4. Dejar constancia para el change de implementación de las validaciones pendientes listadas en `design.md` (V1 concurrencia multi-proceso, V2 concurrencia in-process/lock de la capa Everything, V3 arranque vs timeout de cliente, V4 compatibilidad Everything 1.5).
