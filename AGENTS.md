# AGENTS.md — everything-mcp

## Estado del repositorio

- Proyecto greenfield en fase de **análisis e inicialización**: aún no hay código del servidor ni tests.
- Esqueleto: `openspec/config.yaml` (schema `spec-driven`, contexto de decisiones y versionado), `.gitignore` y `sdk/` (ver sección siguiente).
- OpenSpec CLI disponible; `openspec list` muestra los cambios activos (actualmente ninguno).

## Propósito del proyecto

Servidor **MCP para Everything (voidtools)**, el buscador de archivos de Windows: dar a los agentes de IA capacidades de búsqueda de archivos/directorios e información del índice mediante herramientas MCP.

## Restricciones de la fase actual (no relajar sin aprobación explícita del usuario)

- Solo análisis: **no implementar código** salvo indicación explícita del usuario.
- Dependencias aprobadas: el SDK vendorado en `sdk/` y el SDK MCP oficial de C# (`ModelContextProtocol`, NuGet). Cualquier otra tecnología, herramienta o dependencia debe tramitarse mediante `@openspec-proposal` antes de su aprobación.
- No inventar capacidades de Everything: distinguir siempre entre funcionalidades documentadas, posibilidades por verificar y recomendaciones.

## Integración: SDK de Everything vendorado en `sdk/`

- **Decidido por el usuario**: usar el SDK oficial de Everything (voidtools / David Carpenter, licencia MIT), versión 2 (`EVERYTHING_SDK_VERSION 2`).
- **NO versionado**: `.gitignore` excluye `sdk/` (dependencia local). En un clon nuevo no existirá; comprobar su presencia antes de asumirla.
- Estructura: `include/Everything.h` (API C), `src/Everything.c` + `lib/Everything{32,64,ARM,ARM64}.lib`, `dll/Everything{32,64,ARM,ARM64}.dll`, `ipc/everything_ipc.h`, `example/` (C/C++/C#/VB), `vs/` (proyectos VS).
- Exportaciones `__stdcall`; una DLL y un `.lib` por arquitectura (32/64/ARM/ARM64). Los ejemplos C# usan P/Invoke (proyectos x86 y x64 separados).
- **Requiere Everything ≥ 1.4.1 en ejecución**: la DLL se comunica con la app por IPC (mensajes de ventana / CopyData); si no está corriendo, `EVERYTHING_ERROR_IPC`. Gran parte de la API está anotada `// Everything 1.4.1` (algunas `1.4.1.859`). Compatibilidad con Everything 1.5 alpha: **no verificada** con este SDK.
- API relevante para las herramientas MCP: `Everything_SetSearchW/A`, `SetMatchPath/MatchCase/MatchWholeWord/Regex`, `SetMax`/`SetOffset` (paginación), `SetSort`, `SetRequestFlags`, `QueryW/A(bWait)`, `GetNumResults`/`GetTotResults`/`GetNumFileResults`/`GetNumFolderResults` (estadísticas), `IsFolderResult`/`IsFileResult`/`IsVolumeResult`, `GetResult*` (nombre, ruta, full path, extensión, tamaño, fechas, atributos, run count, highlighted), `GetMajorVersion`/`GetMinorVersion`/`GetBuildNumber`, `IsDBLoaded`, `IsAdmin`, `SetReplyWindow`/`SetReplyID` (modo asíncrono).
- **Peligro**: el SDK expone operaciones administrativas/destructivas (`Everything_Exit`, `RebuildDB`, `SaveDB`, `UpdateAllFolderIndexes`, `DeleteRunHistory`, `SetRunCountFromFileName*`). Prohibidas como herramientas MCP según los criterios del proyecto.

## Decisiones aprobadas

- **Runtime del servidor MCP: C# / .NET 10 (LTS)** — aprobado por el usuario el 2026-12-30. Comparativa y consecuencias: `openspec/changes/archive/2026-12-30-select-mcp-server-runtime/design.md`. Capa de integración con Everything vía P/Invoke sobre `sdk/dll/Everything64.dll`; capa MCP con el SDK oficial `ModelContextProtocol`.
- **Transporte MCP: stdio** — aprobado por el usuario el 2026-12-30. Comparativa y consecuencias: `openspec/changes/archive/2026-12-30-select-mcp-transport/design.md`. Un proceso servidor por cliente; sin red ni auth; stdout reservado al protocolo (logs a stderr); serialización interna de las llamadas al SDK (estado global por proceso).
- **Empaquetado y detección del SDK** — aprobado por el usuario el 2026-12-30: **C1 como fuente principal** de la DLL (el build descarga el SDK oficial de voidtools; `sdk/dll/` local queda como referencia de desarrollo), **LICENSES.txt** con avisos MIT/NuGet, **detección por sonda IPC del SDK** + best-effort de instalación, **publish win-x64 único** en esta fase. Comparativa: `openspec/changes/archive/2026-12-30-select-sdk-packaging-detection/design.md`.
- **Compatibilidad con versiones de Everything** — aprobado por el usuario el 2026-12-30: **mínimo 1.4.1**, **objetivo/recomendada 1.4.1.1032 x64** (instalación local verificada), **estrategia A** (implementación única sobre SDK v2; soporte 1.5 futuro = proposal propia con `everything_sdk3`), **>= 1.5 = rechazo informativo**, **GetTargetMachine best-effort** en la sonda de versión. Detalle: `openspec/changes/archive/2026-12-30-select-everything-version-compat/design.md`.
- **Estrategia de publicación: NativeAOT win-x64 condicionada a spike de verificación (V-P1)** — aprobado por el usuario el 2026-12-30. Plan B: **self-contained single-file sin trimming**; **framework-dependent excluida de distribución**; **actualización manual** por sustitución de directorio; **build con SDK 11 local** (target `net10.0` LTS). Paquete: exe + `Everything64.dll` + `LICENSES.txt`. Detalle: `openspec/changes/archive/2026-12-30-select-publish-strategy/design.md`.

## Decisiones pendientes (tramitar vía OpenSpec antes de implementar)

- (ninguna: todas las decisiones previas a la implementación están adoptadas)

## Para el próximo change (implementación)

- Recoger las validaciones pendientes de `openspec/changes/archive/2026-12-30-select-mcp-server-runtime/design.md`: emparejamiento de arquitectura proceso/DLL (bitness del IPC), manejo de `EVERYTHING_ERROR_IPC` con mensaje accionable, compatibilidad Everything 1.4 vs 1.5 alpha y empaquetado de las DLL no versionadas.
- Recoger las validaciones pendientes de `openspec/changes/archive/2026-12-30-select-mcp-transport/design.md`: V1 concurrencia multi-proceso del IPC con Everything, V2 concurrencia in-process (lock/cola de la capa de integración), V3 arranque del ejecutable vs timeout de conexión del cliente, V4 compatibilidad Everything 1.5 alpha.
- Recoger las validaciones pendientes de `openspec/changes/archive/2026-12-30-select-sdk-packaging-detection/design.md`: P1 bitness mixta x64↔x86, P2 DLL nativa en .NET 10 según publish strategy, P3 URL oficial del SDK (**crítica**: C1 es la fuente principal de la DLL), P4 detección de instalación (procesos/registro/modo servicio), P5 Everything 1.5 alpha.
- Recoger las pruebas necesarias de `openspec/changes/archive/2026-12-30-select-everything-version-compat/design.md`: T1 sonda sobre entorno local (cubre P1 y retorno fallido de IPC), T2 suite funcional 1.4.1.x, T3 build mínimo (~859), T4 rechazo de versiones con mocks, T5 Everything 1.5 (opcional); y la validación P3 vinculada (la descarga C1 debe incluir el SDK v2).
- Recoger las validaciones de `openspec/changes/archive/2026-12-30-select-publish-strategy/design.md`: **V-P1 spike AOT bloqueante** (esqueleto MCP + P/Invoke con `PublishAot` win-x64, cero avisos, `initialize` correcto), V-P2 medición real (tamaño/arranque/memoria vs timeout de cliente), V-P3 resolución de `Everything64.dll` bajo AOT, V-P4 plan B self-contained single-file sin trimming si el spike falla, V-P5 build `net10.0` con SDK 11 local; heredadas vigentes: P1 bitness mixta, P3 URL oficial C1, P4 detección de instalación.

## Criterios de diseño acordados

- Ligero y eficiente; priorizar integración nativa con Everything frente a servicios externos; sin dependencias innecesarias.
- No asumir rutas de instalación fijas de Everything.
- Separar la lógica de integración con Everything de la implementación del protocolo MCP.
- Herramientas fáciles de usar para un agente de IA: simples, predecibles y eficientes.
- **Prohibido** implementar operaciones destructivas sobre archivos.

## Directivas padre y git

- **Directivas padre obligatorias**: `B:\proyectos\programar\Asistido\AGENTS.md`. No se inyectan automáticamente en este repo: leerlas al inicio de cada sesión. Reglas clave: documentos en castellano, **código fuente en inglés**, UTF-8 sin BOM, `version`/`build` en `openspec/config.yaml` y **commit git obligatorio al terminar cada `openspec-apply` o `openspec-archive`**.
- Conventional commits en ASCII (ej. `chore: ...`, `docs: ...`, `feat: ...`).
- `sdk/` no se versiona (ver sección de integración); no usar `git add -f` sobre ella.
