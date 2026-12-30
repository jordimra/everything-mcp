# Design: implementación del servidor MCP para Everything

## Context

Repositorio greenfield: sin código, sin specs previas. Las cinco decisiones arquitectónicas están adoptadas y archivadas (ver `proposal.md` — Why y los decision records en `openspec/changes/archive/`). Los requisitos observables se formalizan en las cuatro specs delta de este change (`file-search`, `result-metadata`, `index-info`, `server-runtime`). Restricciones inmutables heredadas: C#/.NET 10 LTS, `ModelContextProtocol` (NuGet), P/Invoke sobre SDK Everything v2, stdio con proceso por cliente, stdout exclusivo del protocolo, serialización interna del acceso al SDK, separación integración/protocolo MCP, sin operaciones administrativas/destructivas, C1 (descarga del SDK oficial en build), win-x64 único, NativeAOT condicionada a spike V-P1, mínimo Everything 1.4.1 con rechazo informativo de >= 1.5, build con SDK 11 local.

## Goals / Non-Goals

**Goals**: especificación de implementación completa y verificable; separación clara de capas; estrategia de pruebas que recoja todas las validaciones pendientes de los decision records; estructura de paquete reproducible; documentación mínima necesaria.

**Non-Goals**: soporte de Everything 1.5 (proposal futura con `everything_sdk3`); transporte HTTP/red; instalador o auto-actualización; modo asíncrono del SDK (`SetReplyWindow`) en el MVP; herramienta dedicada `file_info` (derivable de `search`; candidata futura); conteos de toda la base de datos (el SDK v2 no los provee — limitación documentada).

## Decisions

### D1. Estructura de la solución

Tres proyectos en una solución (`EverythingMcp.sln`):

- `src/EverythingMcp.Integration/` — clase de librería `net10.0`: P/Invoke del SDK v2, fachada serializada, detección/sonda, compuerta de versión, modelos de dominio. **Sin dependencia del SDK MCP.**
- `src/EverythingMcp.Server/` — consola `net10.0`: host MCP stdio, herramientas, validación de parámetros, mapeo de errores a resultados MCP, logging stderr, ensamblado del paquete.
- `tests/EverythingMcp.Tests/` — xUnit (**pendiente de aprobación explícita**, ver banderas).

Alternativa descartada: proyecto único con separación por carpetas — debilita la separación ya aprobada entre protocolo e integración y dificulta probar la capa de integración sin MCP. Namespaces espejo de proyectos (`EverythingMcp.Integration.*`, `EverythingMcp.Server.*`). Código fuente en inglés (directiva padre).

### D2. Capa de integración (P/Invoke y serialización)

- Firma P/Invoke única: `DllImport("Everything64.dll", CallingConvention = CallingConvention.StdCall, ...)` — la DLL se resuelve desde el directorio de la aplicación; el mapeo de arquitectura proceso→DLL (x64→`Everything64.dll`) queda fijado por la decisión aprobada de win-x64.
- Fachada `EverythingClient` (interfaz fina `IEverythingClient` para pruebas unitarias sin Everything — abstracción con valor de testabilidad, no patrón decorativo): **un único `lock` serializa la secuencia completa `Set*` → `Query` → lectura de resultados** (decisión aprobada de serialización; el `CRITICAL_SECTION` del SDK protege memoria, no la secuencia lógica).
- Marshaling: `LPCWSTR`→`string` (BStr); `GetResultFullPathNameW` con búfer de dos pasadas (tamaño primero); `LARGE_INTEGER`→`long`; `FILETIME`→`DateTime` (UTC); `DWORD` de atributos→banderas con nombre. Las cadenas de resultados se copian bajo el lock (los punteros del SDK son válidos solo hasta la siguiente consulta).
- AOT-safe: sin reflección en la capa de integración.

### D3. Detección, sonda y compuerta de versión

`EverythingDiagnostics` en Integration:

1. **DLL**: verificar carga (el primer P/Invoke falla con `DllNotFoundException`/`BadImageFormatException` → errores de empaquetado/arquitectura accionables).
2. **Sonda IPC + versión**: `Everything_GetMajorVersion/GetMinorVersion/GetRevision/GetBuildNumber` (verificados: comandos IPC, requieren app en ejecución). Compuerta aprobada: `< 1.4.1` → no soportada; `>= 1.5` → rechazo informativo; ilegible → no compatible por defecto. Sonda perezosa (primera herramienta) y reintentable, con caché del resultado hasta el siguiente error.
3. **Instalado (best-effort)**: enumeración de procesos (`Everything`, `Everything64`; nombres a confirmar en P4) — solo mejora mensajes; ante duda prevalece "no en ejecución" (decisión de empaquetado aprobada).
4. **GetTargetMachine (best-effort)**: diagnóstico de arquitectura del proceso de Everything; fallo tolerado (decisión de compatibilidad aprobada).

### D4. Capa MCP y herramientas

- Host stdio con `ModelContextProtocol` (`WithStdioServerTransport`); registro de herramientas por **source generator** (`McpServerToolType`/`McpServerTool` + registration generada) — patrón AOT-safe exigido por la estrategia de publicación aprobada; `WithToolsFromAssembly` (reflexión) queda excluido.
- **Dos herramientas en el MVP**:
  - `search`: parámetros `query` (sintaxis Everything), flags del SDK (`matchPath`, `matchCase`, `matchWholeWord`, `regex`), `sort` (conjunto: name|path|size|extension|created|modified|accessed) + `sortDirection` (asc|desc; defecto determinista documentado), `offset` (>= 0), `maxResults` (defecto 100, límite duro 1000 — valores propuestos, ajustables), `fields` (subset: extension|size|created|modified|accessed|attributes|runCount). Respuesta: items base (nombre, ruta, ruta completa, tipo) + campos solicitados + totales (`totalMatches` por consulta, disponibles en lista) + aviso de más resultados.
  - `indexInfo`: sin parámetros; devuelve versión, estado de BD, máquina destino (best-effort) y estadísticas de la última consulta de la sesión (totales y disponibles; cero/ausente si no hubo consulta).
- `file_info` dedicado: fuera del MVP (derivable de `search` con `matchPath` + nombre exacto); candidata futura.
- Serialización JSON con `JsonSerializerContext` de source generation (AOT-safe); fechas ISO 8601 UTC; atributos como lista de banderas.
- stdout exclusivo del protocolo; logger mínimo propio a stderr (sin librería externa: evita dependencias).

### D5. Concurrencia, cancelación y timeouts

- El lock de D2 acota la espera del **llamante** (timeout por operación, propuesto 30 s — ajustable); la llamada SDK en curso no puede abortarse a mitad de IPC: si el timeout/cancelación expira, el llamante devuelve error y **la secuencia in-flight completa su ejecución bajo el lock** (el siguiente operador encola detrás), garantizando estado consistente. `Everything_Reset` entre operaciones como salvaguarda de estado.
- Cancelación cooperativa: `CancellationToken` del MCP SDK; operación cancelada descarta resultados; la siguiente parte limpia (spec `server-runtime`).
- Riesgo residual documentado: un Everything no respondiente puede retener el lock hasta su propio timeout de IPC (espejo de la limitación del transporte; mitigación: timeouts acotados + documentación).

### D6. Build, publicación y paquete

- Target `net10.0`, build con **SDK 11 local** (decisión D5 del change de publicación), `PublishAot=true`, `RuntimeIdentifier=win-x64` — **todo bloqueado por el spike V-P1** como primera tarea de implementación; si el spike falla, plan B self-contained single-file sin trimming (mismos ficheros de paquete).
- Paso de build **C1**: script que descarga el SDK oficial de voidtools (URL fijada y verificada en P3), extrae `Everything64.dll` y publica; `sdk/dll/` local solo como referencia de desarrollo.
- Paquete: `everything-mcp-server-<version>-win-x64/` con exe + `Everything64.dll` + `LICENSES.txt` (aviso MIT del wrapper —extraído de las cabeceras fuente del SDK, que no traen LICENSE standalone— y licencias NuGet incluidos). Versión del ensamblado alineada con `openspec/config.yaml` (0.0.1) + build interno.
- Actualización manual por sustitución de directorio (decisión aprobada).

### D7. Estrategia de pruebas

| Nivel | Alcance | Dependencia de Everything real |
|---|---|---|
| Unitarias (xUnit) | Validación de parámetros, mapeos (sort/fields/atributos/fechas), taxonomía de errores con fake de `IEverythingClient`, serialización/concurrencia de la fachada (locks, cancelación) | No |
| Integración | Búsqueda, paginación, ordenación, metadatos, estadísticas contra Everything 1.4.1.x local (1.4.1.1032 x86+x64); sonda de versión (T1); rechazo de versiones con mocks de la sonda (T4); concurrencia in-process (V2) y multi-proceso (V1) | Sí (auto-detect; skip si falta) |
| MCP stdio | Lanzar el ejecutable publicado, handshake `initialize`, `tools/list`, `callTool` con cliente MCP en el test; higiene de stdout | Sí (binario + DLL) |
| Publicación | Spike V-P1 (bloqueante), humo del paquete (exe+DLL+LICENSES.txt en directorio limpio), medición V-P2 (tamaño/arranque/memoria vs timeout de cliente), V-P3 resolución de DLL bajo AOT, V-P5 build net10.0 con SDK 11 | Sí |
| Manuales documentadas | Everything parado (error IPC accionable), bitness mixta x64↔x86 (P1), modo servicio (P4), build 1.4.1 < 859 (T3), 1.5 (T5/P5, opcional) | Sí (entorno del usuario) |

Ninguna validación heredada (V1-V4, P1-P5, T1-T5, V-P1..V-P5) se da por superada: cada una se mapea a una tarea explícita en `tasks.md`.

### D8. Documentación

- `README.md` (raíz): requisitos previos (Windows x64, Everything >= 1.4.1 en ejecución), instalación (sustitución de directorio), configuración de clientes MCP (OpenCode `mcp.servers` + patrón Claude Desktop), referencia de herramientas con parámetros y ejemplos de uso, diagnóstico de problemas habituales (mapeo de errores accionables), limitaciones conocidas (1.5 no soportado, estadísticas por consulta, bitness mixta sin confirmar).
- `LICENSES.txt` en el paquete (D6).
- No se duplica: `AGENTS.md` (guía del agente) y decision records (historial) ya cumplen sus roles.

## Banderas: decisiones nuevas que requieren aprobación explícita

1. **xUnit** como dependencia de desarrollo para las pruebas (no cubierta por decisiones aprobadas). Se solicita aprobación dentro de esta proposal; si se prefiere tramitarla como propuesta independiente (`@openspec-propose`), se scinda. Alternativas descartadas: NUnit (equivalente, menos adopción en el ecosistema .NET moderno), sin pruebas automatizadas (incompatible con los criterios de aceptación).
2. **Valores por defecto propuestos** (ajustables sin cambiar specs): `maxResults` defecto 100 / límite duro 1000; timeout de operación 30 s.

## Requisitos ambiguos identificados (resueltos o diferidos)

- **Resueltos en este diseño**: número de herramientas MVP (2: `search`, `indexInfo`); representación de valores no disponibles (nulos explícitos, spec `result-metadata`); campos `highlighted` (no expuestos: markup irrelevante para el agente); `runCount` expuesto como campo opcional (lectura, no destructivo).
- **Diferibles sin cambiar specs/approach**: valores exactos de defectos/límites/timeout (D-Banderas 2); extensión `.sln` vs `.slnx` (detalle de implementación); herramienta `file_info` futura; nombres de proceso/ejecutable para detección best-effort (P4).
- **Riesgo detectado y no resuelto por diseño**: el usuario ejecuta **simultáneamente** Everything x86 y x64 (verificado): `FindWindow` por clase devuelve la primera ventana coincidente — a qué instancia se conecta el servidor en ese escenario es parte de P1 y debe validarse en pruebas, no asumirse.

## Risks / Trade-offs

- [Compatibilidad AOT de nuestro uso concreta falla] → Spike V-P1 como primera tarea bloqueante; plan B self-contained single-file sin rediseño.
- [Todo el proyecto bloqueado por P3 (URL oficial del SDK inestable)] → fijar versión/URL verificada en la primera tarea de build; fallback manual documentado (descarga asistida del SDK v2).
- [Everything no respondiente retiene el lock de serialización] → timeouts acotados del llamante + `Everything_Reset` + limitación documentada (D5).
- [Bitness mixta x64↔x86 no funciona (CopyData entre amplitudes)] → P1 prioritario con las dos instalaciones locales; si falla, requisito documentado "Everything x64" (el usuario tiene ambos).
- [SDK 11 compilando net10.0 introduce desviaciones] → V-P5; fallback: instalar SDK 10 (instalación nueva requeriría aprobación).
- [xUnit no aprobado] → las tareas de pruebas quedan bloqueadas hasta la aprobación; el resto de la implementación progresa.

## Migration Plan

Greenfield: no hay despliegue ni rollback de cambios existentes. "Rollout" = fases de `tasks.md` (cada fase valida progresivamente: spike AOT → integración → herramientas → pruebas → paquete → documentación). El primer uso real es la configuración del cliente MCP con la ruta del paquete.

## Open Questions (resueltas 2026-12-30 con la aprobación del usuario)

- Defectos/límites/timeout propuestos (100/1000/30 s): **aprobados** para el MVP (ajustables después sin cambiar specs).
- xUnit: **aprobado** dentro de esta proposal como dependencia de desarrollo.
- `file_info` dedicado: **fuera del MVP** (mejora futura), según recomendación.

## Notas del spike V-P1 (ejecutado 2026-12-30, entorno temporal `D:\TEMP\Windows\opencode\everything-mcp-spike`)

**Resultado: ÉXITO — estrategia NativeAOT win-x64 confirmada; no se activa el plan B (V-P4).**

Evidencia verificada:

- Publish AOT (`PublishAot=true`, `RuntimeIdentifier=win-x64`, target `net10.0`) con **0 avisos** (auditoría con publish fresco; sin IL2xxx/IL3xxx).
- Ejecutable único de **13,18 MB**; `Everything64.dll` se copia automáticamente junto al exe (cubre de facto **V-P3**: resolución de la DLL bajo AOT).
- Prueba stdio completa contra el exe AOT: `initialize` (handshake correcto), `tools/list`, `tools/call` → sonda P/Invoke `__stdcall` devolviendo **1.4.1032** con Everything en ejecución desde proceso x64 (previsualización de **P1**: x64↔Everything funcionando en el entorno local).
- El `.pdb` (57 MB) **no se distribuye**: excluir del paquete (`DebugType=none` o filtrado en empaquetado).

Hallazgos de API/SDK relevantes para la implementación (ModelContextProtocol **2.5.0** + Microsoft.Extensions.Hosting):

- Patrón mínimo: `Host.CreateApplicationBuilder(args)` + `builder.Logging.ClearProviders()` + `AddMcpServer().WithStdioServerTransport().WithTools<T>()`; clases de herramienta **no estáticas** con `[McpServerToolType]`/`[McpServerTool]`; namespaces requeridos: `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.Logging`, `ModelContextProtocol.Server`.
- **Higiene de stdout confirmada como riesgo real**: sin `ClearProviders()`, el logger de consola por defecto escribe en stdout y contamina el protocolo (reproducido). El logger de stderr de la tarea 6.2 es obligatorio.
- **Negociación de protocolo**: `initialize` con `protocolVersion: 2026-07-28` se rechaza con error JSON-RPC adecuado (el servidor sigue operativo); versiones soportadas en el handshake: `2024-11-05`, `2025-03-26`, `2025-06-18`, `2025-11-25`. Los clientes deben negociar; documentar en README.
- `Microsoft.Extensions.Hosting` es necesario para el builder de host (companion de los samples oficiales del SDK MCP; se considera parte del patrón de integración del SDK aprobado, no una tecnología nueva).

## Hallazgos de la Fase 2 (capa de integración, 2026-12-30)

Diagnóstico empírico con DLL instrumentada construida desde la fuente MIT del SDK (MSVC) y probes aislados (.NET y C):

1. **El marshaling automático de retorno `LPWStr` rompe en .NET 10**: los getters de string del SDK (`GetResultFileNameW/GetResultPathW/GetResultExtensionW`) declarados con `[return: MarshalAs(UnmanagedType.LPWStr)] string` crashean (0xC0000409 fastfail) aunque el puntero nativo sea válido (la DLL instrumentada verificó que el nativo devuelve el string correcto; el fallo está en la conversión gestionada; el test oficial C del SDK, compilado con MSVC, lee los mismos datos sin problema). **Fix aplicado**: retorno `IntPtr` + copia acotada por prefijo de longitud (`Marshal.ReadInt32(p - 4)` + `PtrToStringUni(p, len)`), sin depender de terminación NUL.
2. **Protocolo v2 obligatorio**: `_Everything_ShouldUseVersion2` devuelve FALSE solo con flags == (PATH|FILE_NAME) y sort == NAME_ASC; en v1 los getters de metadatos 1.4.1 no funcionan (`_Everything_List2` NULL → INVALIDCALL). El cliente usa flags base = NAME|PATH|FULL_PATH (7) → **siempre v2**. Verificado empíricamente (flags 7|SIZE + sort SIZE_DESC: todo correcto).
3. **Limitación de conteos en v2 (verificada en la fuente del SDK)**: `GetNumFileResults`, `GetNumFolderResults`, `GetTotFileResults` y `GetTotFolderResults` solo tienen rama v1; en v2 devuelven 0 + `INVALIDCALL`. Válidos en v2: `GetNumResults`, `GetTotResults`, `IsFileResult/IsFolderResult/IsVolumeResult` y todos los getters de metadatos. **Consecuencia**: `SearchTotals` sustituido por `TotalMatches` (GetTotResults) + `ResultPageBreakdown` (desglose por tipo limitado a la página devuelta). **Spec `index-info` actualizada** en consecuencia (el brief prohíbe exponer información no obtenible de forma fiable).
4. **`GetResultFullPathNameW`**: funciona con `StringBuilder` en dos pasadas (si requerido > capacidad, reintentar con capacidad requerida). Verificado con rutas reales (hasta 88+ caracteres).
5. **P3 parcialmente resuelta**: URL oficial verificada (`https://www.voidtools.com/Everything-SDK.zip`, descarga OK); contenido **idéntico por hash SHA256** al `sdk/` vendorado (la referencia local está actualizada); el paquete oficial **no incluye LICENSE standalone** → `LICENSES.txt` (tarea 9.2) debe extraer el aviso MIT de las cabeceras de `Everything.h`/`Everything.c`.
6. **Entorno local**: la ventana taskbar de IPC pertenece a la instalación x64 (`C:\Program Files\Everything`); también existe instalación x86. Las consultas v2 responden correctamente desde procesos x64. P1 (bitness mixta) sigue pendiente para la Fase 6.
7. **Resultado P1 (bitness mixta, task 7.2 — verificado 2026-12-30)**: la sonda local reporta `targetMachine=2` (`EVERYTHING_IPC_TARGET_MACHINE_X64`, constante verificada en `everything_ipc.h` L15) desde un proceso x64 → la instancia que responde el IPC es la **x64** (coherente con `FindWindow`: la única ventana `EVERYTHING_TASKBAR_NOTIFICATION` pertenece al PID x64). **Verificado**: servidor x64 ↔ Everything x64 (suite T2 completa verde contra 1.4.1.1032). **No verificable en este entorno sin forzar el orden de ventanas**: servidor x64 ↔ instancia x86 respondiente (CopyData entre amplitudes). La SDK no permite elegir instancia; **limitación documentada**: si el usuario ejecuta solo Everything x86 con servidor x64 y el CopyData fallara, la recomendación es usar Everything x64 (disponible en este equipo). Validación manual opcional pendiente (parar la instancia x64 — acción del usuario).
8. **Licencia real del SDK MCP**: `ModelContextProtocol 2.5.0` declara **Apache-2.0** en su nuspec (no MIT como se asumía en el diseño de empaquetado). El paquete no incluye fichero de licencia standalone → `build.ps1` genera `LICENSES.txt` con: aviso MIT del wrapper (extraído de `src/Everything.c` del SDK oficial), texto completo Apache-2.0 (cacheado desde apache.org) y nota MIT de componentes .NET. NativeAOT enlaza estáticamente el SDK gestionado → la inclusión del texto completo es el cumplimiento estándar.
9. **Resultado Fase 8 (paquete y V-P2, 2026-12-30)**: `build.ps1` completo (descarga C1 cacheada + publish AOT + aprovisionado DLL + LICENSES.txt + sin pdb). Paquete win-x64: `EverythingMcp.Server.exe` **13,5 MB** + `Everything64.dll` 89 KB + `LICENSES.txt`. **V-P2 medido**: arranque hasta respuesta `initialize` = **60 ms** (margen 83× sobre el timeout por defecto de OpenCode, 5000 ms); memoria (working set) = **18,8 MB**. Humo del paquete publicado: handshake, `tools/list` (search + index_info), `tools/call` real contra Everything local (resultados correctos) y cierre limpio por stdin (exit 0). **Auditoría AOT**: recompilación nativa completa forzada (obj/bin borrados) con **0 avisos y 0 errores** en log completo.
