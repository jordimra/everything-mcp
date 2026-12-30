# AGENTS.md — everything-mcp

## Estado del repositorio

- Proyecto greenfield en fase de **análisis e inicialización**: aún no hay código del servidor ni tests.
- Esqueleto: `openspec/config.yaml` (schema `spec-driven`, sin reglas personalizadas), `.gitignore` y `sdk/` (ver sección siguiente).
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

## Decisiones pendientes (tramitar vía OpenSpec antes de implementar)

- Transporte MCP (stdio vs HTTP).
- Empaquetado y distribución de las DLL del SDK (no versionadas) y detección de la instalación de Everything.
- Versión objetivo de Everything (1.4.x vs 1.5 alpha) y estrategia de compatibilidad.
- Publish strategy de .NET: framework-dependent vs self-contained vs NativeAOT.

## Para el próximo change (implementación)

- Recoger las validaciones pendientes de `openspec/changes/archive/2026-12-30-select-mcp-server-runtime/design.md`: emparejamiento de arquitectura proceso/DLL (bitness del IPC), manejo de `EVERYTHING_ERROR_IPC` con mensaje accionable, compatibilidad Everything 1.4 vs 1.5 alpha y empaquetado de las DLL no versionadas.

## Criterios de diseño acordados

- Ligero y eficiente; priorizar integración nativa con Everything frente a servicios externos; sin dependencias innecesarias.
- No asumir rutas de instalación fijas de Everything.
- Separar la lógica de integración con Everything de la implementación del protocolo MCP.
- Herramientas fáciles de usar para un agente de IA: simples, predecibles y eficientes.
- **Prohibido** implementar operaciones destructivas sobre archivos.