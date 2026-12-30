# Design: empaquetado y detección del SDK de Everything

> **Estado: APROBADO por el usuario el 2026-12-30.** D1 adoptada como **C1 fuente principal** (variante distinta de la recomendada A+fallback); D2 (LICENSES.txt), D3 (detección IPC + best-effort) y D4 (win-x64 único) aprobadas tal cual. La publish strategy de .NET sigue pendiente. Este documento queda como decision record.

## Contexto y restricciones

Decisiones aprobadas que se respetan (no se revisan aquí): runtime **C# / .NET 10 LTS**, integración vía **P/Invoke** sobre la API C del SDK oficial v2, transporte **stdio**, objetivo actual **`Everything64.dll`**, `sdk/` excluido de control de versiones, **sin rutas fijas** de instalación de Everything, **sin operaciones administrativas/destructivas**.

Hechos **verificados** en este estudio:

- El SDK vendorado (`sdk/`) **no incluye fichero LICENSE standalone**; el texto MIT (David Carpenter) está en las cabeceras de `include/Everything.h` y `src/Everything.c`.
- Mecanismo IPC del SDK (`ipc/everything_ipc.h`): localización de la app por `FindWindow` con las clases de ventana `"EVERYTHING_TASKBAR_NOTIFICATION"` (`EVERYTHING_IPC_WNDCLASS`) y `"EVERYTHING"` (`EVERYTHING_IPC_SEARCH_CLIENT_WNDCLASS`); sin proceso cliente, las consultas fallan con `EVERYTHING_ERROR_IPC` (código 2, documentado en la cabecera).
- APIs de diagnóstico disponibles: `Everything_GetMajorVersion/GetMinorVersion/GetBuildNumber`, `Everything_GetLastError`, `Everything_IsDBLoaded`.
- Entorno local: hay una instalación de Everything **en ejecución**, y la instalación visible es **x86** (`C:\Program Files (x86)\Everything\Everything.exe`, proceso `Everything`). El escenario de bitness mixta (servidor x64 ↔ app 32 bits) es real para este usuario, no hipotético.
- Consulta local al registro (Uninstall HKLM/HKCU): **no se encontró entrada de Everything** — la detección de "instalado" por registro no está confirmada (ver Validaciones).

## 1. Distribución de la DLL

| Alternativa | Descripción | Evaluación |
|---|---|---|
| **A. Incluir en el paquete** (recomendada) | `Everything64.dll` acompañando al ejecutable en el publish | El usuario no necesita el SDK de desarrollo; reproducible; transparente. La licencia MIT del wrapper permite redistribución **si se acompaña del aviso de copyright y la licencia**. Coste: binario tercero en el paquete, Notices que mantener al día. |
| B. Distribuir la DLL por separado | El usuario descarga/instala el SDK | Contradice el objetivo explícito ("evitar depender de que el usuario tenga instalado el SDK de desarrollo"); fricción adicional sin beneficio. |
| C1. Descarga en build | El pipeline baja el SDK oficial de voidtools durante la construcción | Mantiene el repo ligero (coherente con `sdk/` no versionado), pero depende de una URL oficial estable (**por verificar**) y de red en build. |
| C2. Compilar el wrapper en build | Compilar `src/Everything.c` (MIT) con toolchain C | Reproducible desde fuente vendorada, pero exige MSVC/toolchain en build y genera más complejidad que el beneficio aporta. |

**Recomendación: A**, tomando la DLL de `sdk/dll/` cuando exista (máquinas de desarrollo) y con **C1 como fallback** para clones nuevos/CI (**URL oficial por verificar**). El paquete incluye el aviso MIT (ver §5). La app Everything **no se redistribuye** (software aparte; el usuario la instala por su cuenta).

**Decisión adoptada (2026-12-30): C1 como fuente principal** — el build descarga el SDK oficial de voidtools; `sdk/dll/` local queda como referencia de desarrollo, no como fuente de build. La verificación **P3** (URL oficial estable y contenido del paquete oficial, ¿incluye LICENSE?) pasa a ser **crítica** al ser la fuente principal.

## 2. Detección de Everything

Sin rutas fijas. Señales, de mayor a menor confianza:

1. **IPC disponible (señal primaria, verificada)**: el propio SDK localiza la app por clases de ventana; una consulta ligera (p. ej. `Everything_GetMajorVersion`) devuelve la versión o `EVERYTHING_ERROR_IPC` si no hay cliente en ejecución. Es la única señal que garantiza que las búsquedas funcionarán.
2. **En ejecución**: enumeración de procesos (`Everything`; otros nombres **por verificar**). Útil para mensajes más precisos, no imprescindible.
3. **Instalado**: registro (sin entrada encontrada localmente — **por verificar**), accesos directos del menú inicio o presencia del ejecutable. Uso único: diferenciar "no instalado" de "instalado pero parado" en el mensaje de error. Detección *best-effort*: ante duda, prevalece el mensaje "no en ejecución".

**Comportamiento definido**:

- IPC no disponible → la herramienta responde con error accionable ("Everything no está en ejecución; inicialo y reintenta"); el servidor **sigue operativo** (consecuencia ya aprobada del decision record de transporte: `initialize` no debe fallar).
- Instalación no detectada Y sin IPC → mensaje que sugiere instalar Everything (enlace a voidtools), formulado con prudencia (ver punto 3 anterior).
- En ejecución pero versión < 1.4.1 (vía APIs de versión) → error de versión incompatible.
- En ejecución pero `IsDBLoaded == FALSE` → información de diagnóstico en la respuesta (índice aún construido).

## 3. Arquitectura

- **Resolución proceso → DLL**: mapear `RuntimeInformation.ProcessArchitecture` a la DLL correspondiente: x64 → `Everything64.dll`, ARM64 → `EverythingARM64.dll`, x86 → `Everything32.dll`. En runtime solo se necesita la DLL (los `.lib` sirven para compilar, no para ejecutar).
- **Objetivo de esta fase: `win-x64` único** (coherente con el decision record de runtime). ARM64/x86 se atenderían con publish por RID bajo demanda, **sin** lógica de conmutación dinámica de DLL más allá del mapeo anterior.
- **Riesgo real verificado**: la instalación local de Everything es x86. `FindWindow` por clase funciona entre bitness (las clases de ventana son globales a la sesión), pero el CopyData con punteros entre procesos de distinta amplitud es el punto de riesgo — **no asumir**; es la validación P1 (§ Validaciones), heredada como V1 del decision record de runtime.

## 4. Gestión de errores

Principios: **sin fallos silenciosos**; todo error → resultado de herramienta accionable + log a **stderr** (stdout reservado al protocolo MCP).

| Causa | Señal técnica | Mensaje (esquema) |
|---|---|---|
| DLL ausente | `DllNotFoundException` al primer P/Invoke | "Falta `Everything64.dll` junto al ejecutable (problema de empaquetado del servidor)." |
| Arquitectura incompatible | `BadImageFormatException` | "La DLL del SDK no coincide con la arquitectura del proceso (x64)." |
| IPC no disponible | `EVERYTHING_ERROR_IPC` (2) | "Everything no está en ejecución. Iniciá Everything y volvé a intentar." |
| Versión incompatible | APIs de versión < 1.4.1 | "Everything <detected> es anterior a la versión mínima soportada (1.4.1)." |
| Error en consulta | `Everything_GetLastError` | Incluir código y significado devueltos por el SDK. |

## 5. Distribución

Estructura reproducible propuesta (publish `win-x64`):

```
everything-mcp-server-<version>-win-x64/
  EverythingMcp.Server.exe        (+ .runtimeconfig.json y assemblies gestionados si es framework-dependent)
  Everything64.dll                (wrapper del SDK, MIT)
  LICENSES.txt                    (aviso MIT del SDK wrapper + licencias de los paquetes NuGet incluidos, p. ej. ModelContextProtocol — por verificar)
```

- Nada más: sin `.lib`, sin `include/`, sin SDK de desarrollo, sin la app Everything.
- **Publish strategy** (framework-dependent / self-contained / NativeAOT): decisión que **sigue abierta** y no se toma aquí; la colocación de la DLL nativa debe validarse para la estrategia elegida en .NET 10 (single-file extrae libs nativas en runtime; **por verificar** detalles exactos).
- Reproducibilidad: script `dotnet publish` versionado; fuente de la DLL: `sdk/dll/` local o paso de descarga (C1) en clones nuevos/CI.

## Decisiones que requieren aprobación explícita

1. **Distribución de la DLL**: opción A (incluida en el paquete) con C1 como fallback de build — propuesta, no adoptada.
2. **Notices de terceros**: incluir `LICENSES.txt` con el aviso MIT del wrapper (requisito de la licencia) y licencias de paquetes NuGet incluidos.
3. **Estrategia de detección**: sondas IPC del SDK como señal primaria; detección de "instalado" best-effort solo para mejorar mensajes.
4. **Arquitectura de esta fase**: publish `win-x64` único; ARM64/x86 por RID bajo demanda.
5. La **publish strategy de .NET** permanece pendiente (change propio o dentro de la implementación).

## Consecuencias y limitaciones

- El paquete contiene un binario MIT de tercero: mantener el aviso legal sincronizado con la versión del SDK.
- La detección de "instalado" es best-effort (registro sin entrada confirmada localmente); los mensajes priorizan siempre la señal IPC.
- Escenario x64+x86 (verificado en este equipo) sin confirmar: hasta la validación P1 no se promete soporte de bitness mixta.
- Everything 1.5 alpha sigue sin verificar (heredado V4); el modo servicio de Everything y su disponibilidad IPC: **por verificar**.
- La URL oficial de descarga del SDK para el fallback C1 debe fijarse y verificarse antes de usarla en CI.

## Alternativas descartadas y motivos

- **Exigir el SDK de desarrollo al usuario (B)**: contradice los objetivos del proyecto.
- **Distribuir la DLL por separado (B)**: fricción sin beneficio para una herramienta local.
- **Rutas fijas de instalación**: prohibidas por los criterios acordados.
- **Compilar el wrapper en cada build (C2)**: complejidad de toolchain sin beneficio frente a redistribuir la DLL MIT.

## Validaciones pendientes (para la implementación)

1. **P1 — Bitness mixta**: servidor x64 ↔ Everything x86 (escenario verificado localmente): CopyData/IPC entre amplitudes; heredada como V1 del decision record de runtime.
2. **P2 — DLL nativa en .NET 10**: comportamiento de colocación/extracción para P/Invoke según publish strategy elegida.
3. **P3 — URL oficial del SDK**: estabilidad del descarga para el fallback C1 y contenido del paquete oficial (¿incluye LICENSE?).
4. **P4 — Detección de instalación**: nombres de proceso/ejecutable reales (¿`Everything64.exe`?), claves de registro reales, modo servicio y su IPC.
5. **P5 — Everything 1.5 alpha**: heredada como V4.
