# Proposal

## Why

El servidor MCP de Everything carece de base de lenguaje/runtime, y esa elección condiciona de forma irreversible la interoperabilidad con el SDK oficial v2 (API C, `__stdcall`, DLLs por arquitectura), el rendimiento, la facilidad de distribución y el ecosistema MCP disponible. El SDK ya está aprobado y vendorado en `sdk/`; antes de cualquier implementación debe decidirse sobre qué runtime construir la capa de integración y el servidor.

## What Changes

- Se documenta una comparativa técnica de alternativas razonables (C#/.NET, TypeScript/Node.js, Python, Java; Go y Rust solo si aportan ventajas relevantes) según los 7 criterios del encargo.
- Se formula una recomendación argumentada, la decisión propuesta y sus consecuencias.
- Se listan las alternativas descartadas con sus motivos y las validaciones pendientes.
- **Sin cambios de código ni de comportamiento**: cambio exclusivamente de decisión/documentación. Las specs del sistema se definirán en el change de implementación posterior, una vez aprobada la decisión.

## Capabilities

### New Capabilities

Ninguna. Este cambio no introduce ni modifica comportamiento observable del sistema: es una decisión tecnológica registrada en `design.md` (marcado `skip_specs: true` en `.openspec.yaml`). No se inventan requisitos solo para validar.

### Modified Capabilities

Ninguna.

## Impact

- Futuros cambios de implementación: estructura del proyecto, dependencias, estrategia de build y empaquetado dependerán de esta decisión.
- Dependencias: el runtime elegido y su SDK MCP serán la única dependencia nueva más allá del SDK vendorado en `sdk/`; su aprobación queda condicionada a este decision record.
- Documentación: tras la aprobación del usuario, actualizar la sección "Decisiones pendientes" de `AGENTS.md` y añadir la restricción al `context` de `openspec/config.yaml`.
- No afecta a código existente (no hay código todavía).
