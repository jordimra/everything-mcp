# Proposal

## Why

Es la última decisión pendiente antes de implementar: la estrategia de publicación determina los requisitos de instalación en la máquina del usuario, el tamaño y el arranque del servidor (que se lanza **un proceso por cliente MCP**), la complejidad del build y la estructura de distribución. Las decisiones ya aprobadas (C#/.NET 10 LTS, SDK MCP oficial, stdio, C1 con descarga del SDK oficial en build, publish win-x64 único, sin dependencias innecesarias) la acotan, pero no la resuelven: framework-dependent, self-contained y NativeAOT tienen compromisos distintos que solo el usuario puede arbitrar.

## What Changes

- Se comparan las estrategias **framework-dependent**, **self-contained (single-file, con y sin trimming)** y **NativeAOT** según los 6 aspectos del encargo (requisitos de instalación, tamaño, mantenimiento del runtime, compatibilidad con el SDK MCP y P/Invoke, arranque/consumo, build).
- Se elabora una **matriz de compatibilidad técnica** con los hechos verificados (entorno local, cobertura AOT del SDK MCP oficial, benchmarks de terceros marcados como tales).
- Se formula una **recomendación** con spike de verificación previo y plan B documentado.
- Se definen las **arquitecturas objetivo**, la **estructura de distribución** y la **gestión de versiones/actualizaciones**.
- Se listan las **validaciones pendientes** y las decisiones que requieren aprobación explícita.
- **Sin cambios de código ni de comportamiento**: decisión documental (`skip_specs: true`). Las specs del sistema se definirán en el change de implementación.

## Capabilities

### New Capabilities

Ninguna. Decisión tecnológica registrada en `design.md`; el comportamiento observable (arranque, requisitos, distribución) se spec-ificará en el change de implementación.

### Modified Capabilities

Ninguna.

## Impact

- Change de implementación posterior: archivo de proyecto (`PublishAot`/`SelfContained`/`RuntimeIdentifier`, generators), script de publish/build (C1), estructura del paquete y documentación de instalación para clientes MCP.
- Documentación: tras la aprobación del usuario, actualizar `AGENTS.md` (la sección "Decisiones pendientes" quedará vacía) y el `context` de `openspec/config.yaml`.
- Decisiones aprobadas que se respetan sin modificación: runtime .NET 10 LTS (no se deriva a .NET 11 STS), `ModelContextProtocol` de NuGet, P/Invoke SDK v2, stdio, win-x64 único, C1, sin rutas fijas de Everything, sin operaciones destructivas.
- No afecta a código existente (no hay código todavía).
