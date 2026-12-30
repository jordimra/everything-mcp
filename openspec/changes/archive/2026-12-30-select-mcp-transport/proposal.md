# Proposal

## Why

El runtime ya está decidido (C# / .NET 10, decision record archivado en `openspec/changes/archive/2026-12-30-select-mcp-server-runtime/`), pero el servidor MCP todavía no tiene transporte elegido. La elección condiciona la integración con clientes (OpenCode y otros), la superficie de seguridad, la gestión del ciclo de vida y la concurrencia frente al estado global que el SDK de Everything mantiene por proceso.

## What Changes

- Se documenta una comparativa de transportes MCP vigentes (stdio y Streamable HTTP; HTTP+SSE queda formalmente deprecated en la spec 2026-07-28) según los 8 criterios del encargo.
- Se formula una recomendación argumentada, la configuración esperada en clientes MCP y las consecuencias arquitectónicas.
- Se lista la decisión propuesta, pendiente de aprobación explícita del usuario.
- **Sin cambios de código ni de comportamiento**: cambio exclusivamente de decisión/documentación. Las specs del sistema se definirán en el change de implementación posterior.

## Capabilities

### New Capabilities

Ninguna. Este cambio no introduce ni modifica comportamiento observable del sistema: es una decisión tecnológica registrada en `design.md` (marcado `skip_specs: true` en `.openspec.yaml`).

### Modified Capabilities

Ninguna.

## Impact

- Change de implementación posterior: arquitectura de hosting, concurrencia sobre el estado global del SDK, gestión de stdout/stderr y ciclo de vida del proceso.
- Documentación: tras la aprobación del usuario, actualizar `AGENTS.md` (sección "Decisiones pendientes" → "Decisiones aprobadas") y el `context` de `openspec/config.yaml`.
- No afecta a código existente (no hay código todavía).
