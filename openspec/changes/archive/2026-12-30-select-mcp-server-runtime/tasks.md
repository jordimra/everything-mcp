# Tasks

## Decisión de lenguaje/runtime (sin implementación)

- [x] 1. El usuario revisa la comparativa, la recomendación (C#/.NET 10, con Go como alternativa) y las alternativas descartadas en `design.md`.
- [x] 2. El usuario aprueba, rechaza o sustituye explícitamente el runtime propuesto. **No marcar esta tarea ni ninguna posterior sin aprobación expresa.**
- [x] 3. Registrar la decisión aprobada: actualizar la sección "Decisiones pendientes" de `AGENTS.md` y añadir la restricción al `context` de `openspec/config.yaml`.
- [x] 4. Dejar constancia en el change de implementación posterior de las validaciones pendientes listadas en `design.md` (emparejamiento de arquitectura proceso/DLL, manejo de `EVERYTHING_ERROR_IPC`, compatibilidad Everything 1.4 vs 1.5, empaquetado de las DLL no versionadas, publish strategy).
