# Design: compatibilidad con versiones de Everything

> **Estado: APROBADO por el usuario el 2026-12-30.** D1: mínimo **1.4.1**; D2: objetivo/recomendada **1.4.1.1032 x64** (instalación local verificada, x86 y x64 en ese build); D3: **estrategia A** (implementación única SDK v2); D4: **rechazo informativo** de >= 1.5; D5: **GetTargetMachine best-effort** en la sonda. Este documento queda como decision record.

## Contexto y hechos verificados

Decisiones aprobadas que se respetan: C# / .NET 10 LTS, P/Invoke sobre el **SDK oficial v2**, transporte stdio, C1 (descarga del SDK oficial en build), publish win-x64.

Verificado en este estudio (SDK vendorado `sdk/` y entorno local):

- **Entorno local**: Everything **1.4.1.1032 (x86)** instalado y en ejecución (`C:\Program Files (x86)\Everything\Everything.exe`).
- **Anotaciones de versión en `include/Everything.h`**: un grupo de funciones está anotado `// Everything 1.4.1` (entre ellas `SetSort`, `SetRequestFlags`, todos los metadatos de resultado: extensión, tamaño, fechas, atributos, run count, highlighted, e `IsDBLoaded`); dos funciones requieren `// Everything 1.4.1.859` (`IsFastSort`, `IsFileInfoIndexed`). El resto de la API (búsqueda, flags básicos path/case/wholeword/regex, paginación, consulta, conteos, tipos de resultado, nombre/ruta/full path, versiones, `GetLastError`, reply window) **no lleva anotación**.
- **Detección de versión**: `Everything_GetMajorVersion/GetMinorVersion/GetRevision/GetBuildNumber` están implementados como comandos IPC (`_Everything_SendAPIDwordCommand` con `EVERYTHING_IPC_GET_MAJOR_VERSION` etc. en `src/Everything.c`, verificado) — **requieren Everything en ejecución**; formato de versión `major.minor.revision.build` (`ipc/everything_ipc.h`).
- **El SDK vendorado no expone funcionalidad 1.5**: las únicas referencias a 1.5 en `sdk/` son constantes IPC en `everything_ipc.h` (flags `MATCHPREFIX`/`MATCHSUFFIX`/`IGNOREPUNCTUATION`/`IGNOREWHITESPACE` y algunos comandos), no exportadas por el wrapper v2.
- **Posición oficial de voidtools** (GitHub `voidtools/everything_sdk3` + foro t=15853): existe un **SDK 3 separado para Everything 1.5 basado en named pipes** con API distinta (`Everything3_*`, estados de búsqueda, properties); el README oficial sitúa el SDK v2 como "for Everything 1.4".
- **Evidencia de terceros** (port Rust `everything-ipc`, paquete Go, hilos de foro 2022-2026): el IPC por mensajes de ventana (wm) podría funcionar parcialmente con 1.5 alpha/some builds (históricamente con instancia "1.5a" y el ajuste `alpha_instance=0`; en builds recientes como 1.5.0.1424b se reportan cambios en IPC y desaparición de la instancia 1.5a). **No es documentación oficial ni está verificado localmente.**

## 1. Everything 1.4.x

**Versión mínima realmente soportada: 1.4.1.** Razón: el conjunto de funciones que el proyecto necesita para sus herramientas (búsqueda avanzada con orden y request flags, metadatos por resultado, estado del índice) está anotado `// Everything 1.4.1` en la cabecera oficial del SDK. La búsqueda básica (nombre/ruta) no lleva anotación y funcionaría con versiones anteriores, pero el proyecto no puede prometer un subconjunto mínimo menor sin degradar las herramientas acordadas.

**Matriz de funciones del proyecto → requisito de versión** (anotaciones del SDK vendorado):

| Grupo de funciones | Uso en el proyecto | Requisito |
|---|---|---|
| `SetSearch W/A`, `SetMatchPath/Case/WholeWord`, `SetRegex`, `SetMax`/`SetOffset`, `Query W/A`, `GetNumResults`/`GetTot*`/`GetNumFile*`/`GetNumFolder*`, `IsVolumeResult`/`IsFolderResult`/`IsFileResult`, `GetResultFileName/Path/FullPathName`, `SortResultsByPath`, `Reset`, `GetLastError`, `GetMajor/Minor/Revision/BuildVersion`, `GetResultDateRun`/`DateRecentlyChanged` | búsqueda, sintaxis avanzada, estadísticas, detección de versión | sin anotación (línea base SDK v2 / Everything 1.4) |
| `SetSort`, `SetRequestFlags`, `GetResultExtension`, `GetResultSize`, `GetResultDateCreated/Modified/Accessed`, `GetResultAttributes`, `GetResultFileListFileName`, `GetResultRunCount`, `GetResultHighlighted*`, `IsDBLoaded` | filtrado por extensión/tamaño/fechas/atributos, ordenación, metadatos, estado del índice | **1.4.1** |
| `IsFastSort`, `IsFileInfoIndexed` | diagnóstico opcional (no necesario para el mínimo) | **1.4.1.859** |
| Operaciones administrativas (`Exit`, `RebuildDB`, `SaveDB`, `DeleteRunHistory`, `Set/IncRunCountFromFileName*`…) | **prohibidas** por los criterios del proyecto | n/a |

**Diferencias relevantes entre builds 1.4.x**: todas las versiones estables son 1.4.1.x (difiere el build, p. ej. 859 vs 1032). Única diferencia documentada en el SDK por build: `1.4.1.859` añade `IsFastSort`/`IsFileInfoIndexed` (diagnóstico, opcional). El entorno local (1.4.1.1032) cumple el mínimo con margen.

## 2. Everything 1.5 alpha

Clasificación exigida por el encargo:

- **Documentado (oficial)**: 1.5 usa un **SDK distinto** (`everything_sdk3`, named pipes, API `Everything3_*`, búsqueda por estados/properties). El SDK v2 (wm IPC) está oficialmente situado para 1.4. El IPC header del SDK vendorado muestra que 1.5 añadió flags/comandos IPC nuevos que el wrapper v2 **no expone**.
- **Probable (terceros, no oficial)**: el wm-IPC podría responder parcialmente con 1.5 alpha y algunos builds (evidencia: port Rust con soporte "v1.4 y v1.5 incluyendo alpha" vía wm; hilos de 2022 con instancia "1.5a" y `alpha_instance=0`). Los builds recientes de 1.5 (p. ej. 1.5.0.1424b) reportan cambios en IPC según changelogs de terceros — **frágil y en movimiento**.
- **Pendiente de pruebas**: nada verificado localmente (el equipo ejecuta 1.4.1.1032). Heredado como **P5/V4** de los decision records anteriores.

**Conclusión**: la compatibilidad del SDK v2 con 1.5 **no puede darse por buena**. Soportar 1.5 de forma fiable exigiría integrar `everything_sdk3` (named pipes): **API distinta, dependencia nueva** → fuera del alcance aprobado; tramitarla sería un proposal propio (`@openspec-proposal`).

## 3. Detección de versiones

- **Mecanismo**: sonda única de compatibilidad al usar el servidor (y reintentable), basada en las APIs de versión del SDK (`GetMajorVersion`/`GetMinorVersion`/`GetRevision`/`GetBuildNumber`) — verificadas como comandos IPC: **solo funcionan con Everything en ejecución**; si no lo está, la propia sonda devuelve el error IPC (trátalo como "no en ejecución", no como "versión desconocida").
- **Por verificar**: valor de retorno concreto de `_Everything_SendAPIDwordCommand` cuando falla el IPC (¿0? ¿valor por defecto?) — diferencia "IPC caído" de "versión 0.0.0" en las pruebas.
- **Regla de decisión**:
  - `major.minor < 1.4` → versión no soportada (mínimo 1.4.1).
  - `major.minor == 1.4` → soportado (cualquier build; el mínimo efectivo es 1.4.1, verificar en pruebas que no existan instalaciones 1.4.0 activas — la rama estable es 1.4.1.x).
  - `major.minor >= 1.5` → **no verificado** (ver §5).
  - Versión ilegible/imposible de obtener → tratar como no soportada con mensaje explícito; nunca suponer compatibilidad.
- **Complemento interesante (por verificar)**: `Everything_GetTargetMachine` (1.4.1) podría informar de la arquitectura del proceso de Everything — útil para la validación P1 (bitness mixta x64↔x86, escenario real en este equipo).

## 4. Estrategia de compatibilidad

| Alternativa | Descripción | Evaluación |
|---|---|---|
| **A. Implementación única 1.4.x (recomendada)** | SDK v2; mínimo 1.4.1; 1.5 rechazado con mensaje informativo | Cubre el caso real (1.4.1.1032 local); cero complejidad extra; alinea con "evitar abstracciones innecesarias". |
| B. Dual 1.4 + 1.5 (SDK v2 + sdk3) | Detección de instancia y doble backend (wm IPC + named pipes) | Fiabilidad 1.5 sin verificar; API muy distinta; **dependencia nueva** (`everything_sdk3`) que requiere proposal propia; doble superficie de pruebas. Justificación ausente hoy. |
| C. Best-effort sobre 1.5 con SDK v2 | Intentar wm-IPC contra 1.5 y degradar | Contradice "no inventes compatibilidad" y "evitar que una versión no verificada se considere automáticamente compatible"; comportamiento impredecible según build. |

**Recomendación: A** — versión mínima **1.4.1**, versión objetivo/recomendada **el último build 1.4.1.x** (local: 1.4.1.1032, verificado), implementación única sobre SDK v2. La versión recomendada conviene declararla en la documentación del servidor (no es un requisito duro).

## 5. Comportamiento ante incompatibilidades

Principio heredado (decision record de transporte): **el servidor nunca falla el arranque**; la sonda se ejecuta de forma perezosa y cada herramienta reporta su estado.

- **< 1.4.1**: error accionable: "Everything <versión> no es compatible; se requiere 1.4.1 o superior".
- **>= 1.5**: **rechazo informativo por defecto** (decisión adoptada): "Everything 1.5 no está soportado/verificado con el SDK v2 (el SDK oficial de 1.5 usa named pipes, API distinta); usa Everything 1.4.1.x". No se admite el modo "intentar con aviso de no verificado" (contradeciría el principio de no tratar lo no verificado como compatible).
- **Versión ilegible / sonda fallida sin IPC**: distinguir "no en ejecución" (mensaje de la decisión de empaquetado ya aprobada) de "versión desconocida" (mensaje propio); ante duda, no ejecutar funciones 1.4.1.
- **Funciones 1.4.1.859** (`IsFastSort`/`IsFileInfoIndexed`): diagnóstico opcional; si la versión es < 859, omitirlas sin error (no son parte del mínimo).
- **Sin fallos silenciosos**: todo rechazo se refleja en el resultado de la herramienta + log a stderr.

## Matriz de compatibilidad (resumen para documentación)

| Everything | Estado | Comportamiento del servidor |
|---|---|---|
| < 1.4.1 | No soportado | Error accionable (versión mínima 1.4.1) |
| 1.4.1.x (objetivo: último build) | **Soportado** (SDK v2, verificable localmente en 1.4.1.1032) | Operativo; diagnóstico 859+ opcional |
| 1.5 alpha /.x | **No verificado** (SDK oficial de 1.5 = named pipes, API distinta; evidencia de terceros fragmentaria) | Rechazo informativo por defecto (pendiente de aprobación) |
| Desconocida / sonda fallida | No asumible | Mensaje explícito; nunca compatibilidad por defecto |

## Decisiones adoptadas (aprobación explícita del usuario, 2026-12-30)

1. **Versión mínima soportada: 1.4.1** (derivada de las anotaciones del SDK oficial).
2. **Versión recomendada/objetivo: 1.4.1.1032 x64** — sustituye a "último build 1.4.1.x" genérico; corresponde a la instalación local verificada (x86 y x64, ambas 1.4.1.1032). Declarativa en documentación, no requisito duro.
3. **Estrategia A (implementación única 1.4.x, SDK v2)**; B (dual con `everything_sdk3`) y C (best-effort sobre 1.5) descartadas; futuro soporte 1.5 = proposal propia.
4. **Tratamiento de >= 1.5: rechazo informativo por defecto**; no se admite el modo opt-in "intentar con aviso".
5. **GetTargetMachine incluido en la sonda como diagnóstico best-effort no bloqueante** (si falla, se ignora; semántica exacta pendiente de P1).

## Pruebas necesarias para verificar la compatibilidad

1. **T1 — Sonda sobre entorno local** (1.4.1.1032 x86 + servidor x64): verificar lectura de versión vía IPC y que coincide con la del ejecutable; cubre además P1 (bitness mixta) y el "valor de retorno cuando falla el IPC" (§3).
2. **T2 — Suite funcional completa** contra 1.4.1.x: búsqueda, sintaxis avanzada, orden (`SetSort`), request flags, metadatos, paginación, estadísticas, `IsDBLoaded`.
3. **T3 — Build mínimo**: instalar/obtener un build 1.4.1 bajo (p. ej. ~859) y verificar la suite sin las funciones 859+; confirmar omisión graceful de diagnóstico.
4. **T4 — rechazo de versiones**: simular/forzar respuesta de sonda < 1.4.1, =1.5.x e ilegible (mock de la capa de detección) y verificar mensajes y no-fallos-silenciosos.
5. **T5 — 1.5 (P5/V4, opcional hoy)**: si el usuario quiere evidencia directa, probar wm-IPC contra un 1.5.x instalado y documentar el comportamiento real; no bloquea la implementación.

## Validaciones pendientes vinculadas

- **P3** (decision record de empaquetado): la descarga del SDK oficial en build (C1) debe incluir el SDK v2 para 1.4; si voidtools solo distribuyera sdk3 en su URL actual, revisar la fuente.
- **P5/V4**: esta decisión cierra la *política* de versiones; la verificación técnica contra 1.5 (T5) sigue pendiente y optativa.
