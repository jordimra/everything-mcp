# Tasks

Convención: cada tarea indica objetivo, componentes afectados y verificación. Las dependencias se infieren del orden y se anotan como "tras X.Y". Las tareas de pruebas requieren la aprobación de **xUnit** señalada en la proposal (bandera D-Banderas 1); si no se aprueba, el grupo 3-8 de pruebas se pausa y se consulta al usuario.

## 1. Fase 0 — Spike NativeAOT (V-P1, bloqueante)

- [x] 1.1 Esqueleto mínimo desechable: consola `net10.0` con `ModelContextProtocol` (stdio) + stub P/Invoke sobre `Everything64.dll`; publicar con `PublishAot=true` y `RuntimeIdentifier=win-x64`. Verificación: build sin avisos AOT/trim; el exe arranca y responde `initialize` por stdio. **Gate**: si falla, activar V-P4 (plan B self-contained single-file sin trimming), documentar el motivo y continuar.
- [x] 1.2 Registrar el resultado del spike (éxito/fracaso, avisos encontrados, ajustes necesarios) en una nota de este change (`design.md` o sección de notas). Verificación: nota escrita con la decisión de estrategia confirmada.

## 2. Fase 1 — Estructura de la solución

- [x] 2.1 Crear la solución y los tres proyectos (`src/EverythingMcp.Integration` librería, `src/EverythingMcp.Server` consola, `tests/EverythingMcp.Tests` xUnit*) con target `net10.0`, RID `win-x64` en Server y propiedades AOT; referencias: Server→Integration, Integration→(ninguna NuGet externa), Tests→ambos + xUnit*. Verificación: `dotnet build` OK con el SDK 11 local (V-P5 parcial); estructura de namespaces según design D1.
- [x] 2.2 Script de build/publish base (`build.ps1` o equivalente) invocado de forma reproducible. Verificación: el script publica el esqueleto en un directorio de salida sin intervención manual.

## 3. Fase 2 — Capa de integración (P/Invoke y fachada serializada)

- [x] 3.1 Firmas P/Invoke del subconjunto aprobado de la API del SDK v2 (`SetSearch W/A`, `SetMatchPath/Case/WholeWord`, `SetRegex`, `SetMax/Offset`, `SetSort`, `SetRequestFlags`, `Query W/A`, `GetNum*`/`GetTot*`, `Is*Result`, `GetResultFileName/Path/FullPathName`, metadatos 1.4.1 (extensión, tamaño, fechas, atributos, run count), `GetMajor/Minor/Revision/BuildVersion`, `GetLastError`, `IsDBLoaded`, `GetTargetMachine`, `Reset`) con `CallingConvention.StdCall`. Verificación: compilación limpia; revisión contra las anotaciones de versión de `sdk/include/Everything.h`.
- [x] 3.2 Fachada `EverythingClient` + interfaz `IEverythingClient`: un único lock serializando la secuencia `Set*`→`Query`→lectura; copiado de cadenas bajo lock; marshaling (BStr, `FullPathName` en dos pasadas, `LARGE_INTEGER`→`long`, `FILETIME`→`DateTime` UTC); `Everything_Reset` entre operaciones. Verificación: pruebas unitarias con fake (secuencia y serialización) + humo manual contra Everything local (búsqueda real devuelve resultados).
- [x] 3.3 Modelos de dominio y mapeo de errores del SDK (códigos `EVERYTHING_ERROR_*`, `GetLastError`) a tipos tipados con mensaje accionable. Verificación: pruebas unitarias de mapeo (cada código → tipo/mensaje esperado).

## 4. Fase 3 — Detección y compuerta de versión

- [x] 4.1 `EverythingDiagnostics`: carga de DLL, sonda IPC+versión con compuerta aprobada (< 1.4.1 no soportada; >= 1.5 rechazo informativo; ilegible no compatible), detección best-effort de instalación (sin rutas fijas) y `GetTargetMachine` best-effort; caché de sonda reintentable. Verificación: pruebas unitarias con sonda mockada (T4: < 1.4.1, >= 1.5, ilegible, IPC caído) + sonda real contra Everything 1.4.1.1032 local (T1: versión leída = 1.4.1.1032).
- [x] 4.2 Mensajes de error accionables por clase de detección (DLL ausente, arquitectura, no en ejecución, versión) según spec `server-runtime`. Verificación: pruebas unitarias de mensajes; revisión manual contra la taxonomía de la spec.

## 5. Fase 4 — Herramientas MCP

- [x] 5.1 Herramienta `search`: registro por source generator (`McpServerToolType`/`McpServerTool`, sin reflección), parámetros `query`, flags (`matchPath/matchCase/matchWholeWord/regex`), `sort`+`sortDirection` (conjunto documentado), `offset` (>= 0), `maxResults` (defecto 100, límite duro 1000 — ajustable), `fields` (extension|size|created|modified|accessed|attributes|runCount); validación previa sin invocar SDK. Verificación: pruebas unitarias de validación (valores fuera de conjunto → error con valores permitidos, cero llamadas al fake) + `tools/list` expone la herramienta.
- [x] 5.2 Herramienta `indexInfo`: versión completa, estado de BD, máquina destino (best-effort) y estadísticas de la última consulta de la sesión (totales `GetTot*` y disponibles `GetNum*`; cero/ausente explicados sin consulta previa). Verificación: pruebas unitarias (sin consulta previa / con consulta) + llamada real contra Everything local.
- [x] 5.3 Mapeo de respuestas: items base (nombre, ruta, ruta completa, tipo archivo/directorio/volumen) + campos solicitados; fechas ISO 8601 UTC; atributos como banderas con nombre; nulos explícitos para no disponibles; totales y aviso de más resultados; `JsonSerializerContext` de source generation. Verificación: pruebas unitarias de mapeo con datos fake (incluye caso valor-no-disponible ≠ cero).

## 6. Fase 5 — Concurrencia, cancelación y timeouts

- [x] 6.1 Timeout por operación (propuesto 30 s, ajustable) acotando la espera del llamante; cancelación cooperativa con descarte de resultados; la secuencia in-flight completa bajo lock; siguiente operación encolada. Verificación: pruebas unitarias con fake lento (timeout → error sin bloqueo; cancelación → estado limpio para la siguiente) y prueba V2 (dos llamadas concurrentes in-process → resultados consistentes por llamada).
- [x] 6.2 Higiene de stdout: todo log por stderr; verificación de que ninguna ruta de código escribe en stdout. Verificación: prueba stdio capturando stdout puro protocolo (tras 8.1) o revisión estática + prueba de humo inicial.

## 7. Fase 6 — Integración con Everything real

- [x] 7.1 Suite de integración T2 contra Everything local 1.4.1.x (búsqueda, sintaxis avanzada, ordenación, metadatos por fields, paginación offset/max, estadísticas, `IsDBLoaded`); auto-detección de Everything con skip si no está disponible. Verificación: suite verde en el entorno local (1.4.1.1032 x86+x64).
- [x] 7.2 Validación P1 bitness: servidor x64 contra las dos instalaciones locales (x86 y x64 en ejecución simultánea); determinar a qué instancia llega el IPC (`FindWindow` primera ventana + `GetTargetMachine` diagnóstico) y documentar el comportamiento; si CopyData entre amplitudes falla, registrar el requisito "Everything x64" como limitación documentada. Verificación: resultado escrito (exitoso/limitación) en notas del change.
- [x] 7.3 Validación V1 concurrencia multi-proceso: dos procesos servidor consultando simultáneamente la misma instancia de Everything. Verificación: ambos procesos devuelven resultados consistentes; sin colisión de estado.

## 8. Fase 7 — Comunicación MCP por stdio

- [x] 8.1 Prueba end-to-end stdio: lanzar el ejecutable, handshake `initialize`, `tools/list`, `callTool` de `search` e `indexInfo`, cierre limpio del proceso; verificar stdout exclusivo del protocolo. Verificación: prueba verde con el cliente MCP del SDK en el test; proceso termina sin huérfanos.

## 9. Fase 8 — Build, paquete y publicación

- [x] 9.1 Paso C1: verificar y fijar la URL oficial del SDK de voidtools (P3), script de descarga que extrae `Everything64.dll` y la deja junto al ejecutable publicado; `sdk/dll/` local solo referencia de desarrollo. Verificación: el script aprovisiona la DLL en un clon nuevo sin `sdk/` (P3 resuelta o fallback manual documentado).
- [x] 9.2 Generar `LICENSES.txt` del paquete: aviso MIT del wrapper (texto de las cabeceras `sdk/include/Everything.h`/`src/Everything.c`) + licencias de los NuGet incluidos (`ModelContextProtocol` y sus dependencias redistribuibles). Verificación: fichero presente en el paquete con los tres avisos.
- [x] 9.3 Publish final (`PublishAot` win-x64, o plan B V-P4 si el spike falló) y humo del paquete en directorio limpio: exe + `Everything64.dll` + `LICENSES.txt`, arranque y `tools/list` correctos; medir tamaño/arranque/memoria (V-P2) y registrar comparativa con el timeout de cliente (OpenCode 5000 ms defecto). Verificación: humo verde + cifras V-P2 documentadas.

## 10. Fase 9 — Documentación y cierre

- [x] 10.1 `README.md`: requisitos previos (Windows x64, Everything >= 1.4.1 en ejecución), instalación (sustitución de directorio), configuración de clientes MCP (OpenCode `mcp.servers` type local + patrón Claude Desktop), referencia de `search`/`indexInfo` con parámetros y ejemplos, diagnóstico de errores habituales (mapeo accionable) y limitaciones conocidas (1.5 no soportado, estadísticas por consulta, bitness mixta según 7.2). Verificación: checklist del brief sección 9 cubierto; un usuario nuevo puede configurar un cliente siguiendo solo el README.
- [x] 10.2 Actualizar `AGENTS.md` (estado del repositorio: código implementado; consumir los ítems de "Para el próximo change" resueltos) y dejar `openspec/config.yaml` coherente. Verificación: diff consistente con lo implementado; sin afirmaciones obsoletas.

## Validaciones manuales pendientes (referencia; no tracked — requieren entorno del usuario)

- T3: suite funcional contra un build 1.4.1 < 859 (requiere instalar un build antiguo de Everything).
- T5/P5: comportamiento contra Everything 1.5.x (opcional; evidencia de wm-IPC no oficial).
- P4: modo servicio de Everything y nombres de proceso/ejecutable reales para la detección best-effort.
- Error IPC manual: parar Everything y comprobar el mensaje accionable (no automatizar el cierre de la app del usuario).

## Workflow follow-up

- Commit obligatorio al terminar el apply (directiva padre); con código nuevo, el archive subirá versión (nueva funcionalidad → minor: `0.0.1` → `0.1.0`, patch a 0) y regenerará `build`.
- Archivar el change tras revisión (`@openspec-archive-change`) + commit.
