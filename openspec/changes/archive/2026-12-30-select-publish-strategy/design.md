# Design: estrategia de publicación y distribución del servidor MCP

> **Estado: APROBADO por el usuario el 2026-12-30.** D1: **NativeAOT win-x64 condicionada a spike de verificación V-P1**; D2: plan B **self-contained single-file sin trimming**; D3: **framework-dependent excluida de distribución**; D4: **actualización manual por sustitución de directorio**; D5: **build con SDK 11 local** (target net10.0). Este documento queda como decision record.

## Contexto y hechos verificados

Decisiones aprobadas que se respetan: **C# / .NET 10 LTS** (target `net10.0`; no se deriva a .NET 11, que es STS), SDK MCP oficial `ModelContextProtocol` (NuGet), P/Invoke sobre SDK Everything v2, transporte **stdio** con **un proceso por cliente**, stdout reservado al protocolo, win-x64 único en esta fase, C1 (descarga del SDK oficial en build), sin dependencias innecesarias.

Verificado en este estudio:

- **Entorno local de build**: .NET SDK **11.0.100** instalado (no hay SDK 10; el SDK 11 puede compilar `net10.0`); runtime **Microsoft.NETCore.App 10.0.15** presente; **Visual Studio Build Tools 2026 con componentes VC x86.x64** (prerrequisito MSVC de NativeAOT en Windows: cubierto).
- **Entorno local de ejecución**: Everything x86 y x64, ambos 1.4.1.1032, en ejecución (decision record de compatibilidad).
- **Cobertura NativeAOT del SDK MCP oficial** (repositorio `modelcontextprotocol/csharp-sdk`): existe proyecto de tests `ModelContextProtocol.AotCompatibility.TestApp`; los paquetes declaran `IsAotCompatible=true`; hay trabajo activo de cobertura AOT (p. ej. PR #1711 "Add MCP Apps to NativeAOT coverage", issue #1659). El registro de tools por reflección (`WithToolsFromAssembly`) genera avisos IL2026 bajo trimming/AOT: el SDK ofrece **source generators** (`WithToolsFromAssemblySourceGen`, atributos `McpServerToolType`/`McpServerTool`); la serialización requiere **`JsonSerializerContext` de source generation** (la reflección no es AOT-safe).
- **P/Invoke y NativeAOT**: `DllImport` es compatible con AOT (no requiere reflección en tiempo de ejecución); las limitaciones AOT relevantes (sin carga dinámica de ensamblados, sin `Reflection.Emit`) no afectan a la integración planificada. La DLL nativa (`Everything64.dll`) debe seguir presente en runtime junto al ejecutable.
- **Benchmarks de terceros** (.NET 10, hello-world / CLI pequeño — escala de referencia, no medida en este servidor real): framework-dependent ~0,2 MB y ~18 ms de arranque; self-contained ~77 MB / ~190 ficheros, mismo arranque; single-file ~70 MB; trimmed single-file ~12 MB; **NativeAOT ~0,7-2 MB y ~3-7 ms**, memoria ~7 MB frente a ~40 MB del JIT. Un servidor MCP real (SDK + JSON-RPC + serialización) será mayor; cifras exactas pendientes de medición (validación V-P2).
- **Timeout de clientes MCP**: OpenCode usa 5000 ms por defecto para conexión de servidores (configurable) — todas las estrategias caben con margen amplio; la validación V3 queda como medición.

## 1. Framework-dependent deployment

- **Requisitos de instalación**: exige runtime .NET 10 en la máquina del usuario. En este equipo existe (10.0.15), pero el objetivo de distribución ya aprobado es operar en máquinas **sin** SDK/entorno de desarrollo previo: el prerequisito de runtime es la misma fricción que la decisión de empaquetado buscó evitar.
- **Tamaño y mantenimiento**: el paquete es mínimo (~1 MB) y los parches de seguridad del runtime los aplica Microsoft automáticamente (ventaja real frente a self-contained/NativeAOT, donde el runtime va incluido y se actualiza republicando).
- **Clientes MCP**: configuración idéntica (comando al ejecutable); el riesgo es que el cliente falle al lanzar el servidor si falta el runtime, con un mensaje de error poco accionable para un agente de IA.
- **Veredicto**: válida solo para entornos controlados o desarrollo local; **descartada como distribución principal**.

## 2. Self-contained deployment

- **Requisitos**: ninguno en la máquina destino (runtime incluido).
- **Tamaño**: ~70-90 MB sin trimming (190+ ficheros); **single-file** lo condensa (~70 MB; con compresión menos); **trimmed single-file** ~12-25 MB, pero exige gestionar avisos de trimming (el SDK es `IsAotCompatible`, por lo que se esperan pocos, no cero).
- **Mantenimiento del runtime**: los parches de seguridad del runtime quedan atados al ciclo de republicación del servidor (se republica con un SDK parcheado y se redistribuye).
- **Arranque**: igual que framework-dependent (mismo runtime JIT); el single-file añade una pequeña sobrecarga de extracción en el primer arranque (evitable con NativeAOT).
- **Veredicto**: **plan B sólido**: cero prerequisitos, sin restricciones de código, coste = tamaño y ciclo de actualización del runtime.

## 3. NativeAOT

- **Compatibilidad con el SDK MCP oficial**: cobertura AOT verificada a nivel de SDK (tests `AotCompatibility`, `IsAotCompatible`, source generators para tools y JSON). **No asumible para nuestro uso sin spike**: el código propio debe seguir patrones AOT-safe (registration por source generator, `JsonSerializerContext`, sin reflección).
- **Compatibilidad con P/Invoke**: sí; `DllImport` funciona bajo AOT. Matiz por verificar: resolución de `Everything64.dll` junto al ejecutable y comportamiento de rutas de aplicación bajo AOT (V-P3).
- **Limitaciones**: sin carga dinámica de ensamblados ni emisión de código en runtime (irrelevantes para este proyecto); build requiere **MSVC** (verificado: VS Build Tools 2026 local) y el publish AOT es lento (minutos); debugging/telemetría más limitados que JIT.
- **Arranque y consumo**: los mejores de las tres opciones (benchmarks de referencia: ms y ~7 MB de memoria); relevante porque **cada cliente MCP lanza su propio proceso**: el coste de arranque/memoria se paga por cliente y se multiplica con varios clientes.
- **Costes de build/mantenimiento**: toolchain MSVC, publish lento, avisos de trim/AOT que hay que gestionar en cada actualización de dependencias; el desarrollo diario puede seguir en JIT (`dotnet run`), con AOT solo para releases.
- **Veredicto**: mejor alineación con los criterios del proyecto ("ligero y eficiente", distribución simple, un exe + DLL + NOTICE), **condicionado a spike de verificación** (no asumir compatibilidad sin verificarla, según el encargo).

## Matriz de compatibilidad técnica

| Criterio | Framework-dependent | Self-contained single-file | NativeAOT |
|---|---|---|---|
| Runtime en destino | **Requerido** (.NET 10) | No | No |
| Tamaño del paquete | ~1 MB | ~70 MB (trimmed: ~12-25 MB) | ~1-15 MB (estimar en spike) |
| Arranque (referencia hello-world) | ~18 ms | ~16-40 ms | **~3-7 ms** |
| Memoria (referencia) | ~40 MB | ~37-40 MB | **~7 MB** |
| SDK MCP oficial | OK | OK | OK con patrones AOT-safe (cobertura verificada a nivel SDK; spike pendiente) |
| P/Invoke (Everything64.dll) | OK | OK | OK (verificar resolución de DLL, V-P3) |
| Restricciones de código | Ninguna | Ninguna (trimmed: avisos) | AOT-safe obligatorio (source generators, JSON gen) |
| Toolchain de build | SDK .NET | SDK .NET | SDK .NET + **MSVC** (local: verificado) |
| Tiempo de build/publish | Rápido | Rápido | Lento (minutos) |
| Parches de runtime | Automáticos (Microsoft) | Atados a republicación | Atados a republicación |
| Multi-cliente (proceso por cliente) | Coste por cliente JIT | Coste por cliente JIT | **Coste mínimo por cliente** |
| Compatibilidad win-x64 | Sí | Sí | Sí (Windows AOT: x64/arm64/x86 desde .NET 9) |

## Recomendación

**NativeAOT (`PublishAot`, win-x64) como estrategia principal, condicionada a un spike de verificación previo**; **self-contained single-file como plan B documentado** si el spike falla; **framework-dependent descartada para distribución** (viable solo en desarrollo/entornos con runtime).

Argumentos:
1. **Alineación con los criterios acordados**: ligero, eficiente, distribución mínima (un exe + `Everything64.dll` + `LICENSES.txt`), sin prerequisitos de runtime para el usuario final.
2. **Modelo de proceso por cliente**: el arranque y la memoria de AOT se pagan por conexión; es la opción que mejor escala con varios clientes MCP simultáneos.
3. **Riesgo acotado y acotable**: la cobertura AOT del SDK oficial está verificada; lo único no verificado es nuestro uso concreto → spike obligatorio como primera tarea de implementación (publicar un esqueleto MCP + P/Invoke con `PublishAot`, cero avisos, arranque y `initialize` correctos). Si el spike falla, se activa el plan B sin rediseñar.
4. **No viola restricciones**: no introduce dependencias nuevas (MSVC ya está en la máquina de build verificada); mantiene la solución sencilla para el usuario (un directorio con tres ficheros).

## Arquitecturas objetivo

- **Esta fase: `win-x64` único** (decisión de empaquetado ya aprobada). NativeAOT soporta Windows x64/arm64/x86 (.NET 9+); ARM64/x86 se atenderían con publish por RID bajo demanda, sin complejidad añadida ahora.
- **Emparejamiento exe↔DLL**: el proceso x64 carga `Everything64.dll` (decisión de runtime). Las instalaciones locales de Everything son x86 y x64 (ambas 1.4.1.1032, verificadas): la validación **P1** (bitness mixta servidor x64 ↔ app x86) sigue pendiente y es independiente de la estrategia de publicación.

## Estructura de distribución y actualización

```
everything-mcp-server-<version>-win-x64/
  EverythingMcp.Server.exe        (NativeAOT: exe único con runtime incluido; plan B: single-file)
  Everything64.dll                (wrapper SDK, MIT — obtenido en build vía C1)
  LICENSES.txt                    (aviso MIT del wrapper + licencias NuGet incluidos)
```

- **Versiones**: la versión del ensamblado/servidor se alinea con la versionado del proyecto (`openspec/config.yaml`, actualmente 0.0.1) y se plasma en el nombre del paquete; el `build` interno (yyyyMMddhhmmss) sigue la directiva padre.
- **Actualización**: sustitución manual del directorio de instalación (no hay auto-actualización: se mantiene la solución simple; un futuro instalador/actualizador sería proposal propia).
- **Clientes MCP**: el `command` apunta al exe en una ruta de instalación estable elegida por el usuario (la prohibición de rutas fijas aplica a la instalación de **Everything**, no al servidor). Configuración esperada (OpenCode): `mcp.servers.everything` → `type: local` + `command`.
- **Requisitos de ejecución stdio**: nada más que Windows x64 y la DLL; sin runtime, sin red, sin servicio.

## Rendimiento y operativa (estimaciones, a medir en V-P2)

- **Arranque**: NativeAOT en decenas de ms (hello-world de referencia: ~3-7 ms; servidor real: medir). Muy por debajo del timeout de OpenCode (5000 ms por defecto).
- **Memoria**: NativeAOT sensiblemente menor que JIT; con N clientes hay N procesos: la diferencia se multiplica.
- **Tamaño**: paquete NativeAOT estimado en pocos MB frente a ~70 MB del plan B sin trimming.
- **Instalación/mantenimiento**: copiar un directorio; actualizar = reemplazar directorio. El coste operativo vive en el build (MSVC, publish AOT lento), no en el usuario.

## Consecuencias de la decisión propuesta (si se aprueba)

- El proyecto de implementación se configura con `PublishAot=true`, `RuntimeIdentifier=win-x64`, target `net10.0`, y patrones AOT-safe desde el primer código (source generators de tools, `JsonSerializerContext`, sin reflección).
- El script de build/publish (C1) descarga el SDK oficial, extrae `Everything64.dll` y publica con AOT; requiere MSVC en la máquina de build.
- El desarrollo iterativo puede hacerse en JIT (`dotnet run`); AOT solo en releases/validación.
- Si el spike falla: plan B self-contained single-file (mismos ficheros de paquete, cambian tamaño y arranque; sin restricciones de código).
- La máquina de build local ya cumple prerrequisitos (SDK 11.0.100 compila `net10.0`; VS Build Tools 2026 con VC tools); queda pendiente decidir si se instala además el SDK 10 (alternativa: compilar con SDK 11).

## Decisiones adoptadas (aprobación explícita del usuario, 2026-12-30)

1. **Estrategia principal: NativeAOT win-x64 condicionada a spike de verificación (V-P1)**; si el spike falla se activa el plan B sin rediseñar.
2. **Plan B: self-contained single-file sin trimming** (evita gestionar avisos de trimming; paquete ~70 MB).
3. **Framework-dependent excluida de la distribución** (solo desarrollo/entornos con runtime).
4. **Actualización manual por sustitución del directorio de instalación** (sin instalador ni auto-actualización en esta fase).
5. **Build con el SDK 11 local** (compila `net10.0`; sin instalar el SDK 10; el target sigue siendo .NET 10 LTS).

## Validaciones pendientes (para la implementación)

1. **V-P1 (spike bloqueante de la estrategia)**: esqueleto (SDK MCP + P/Invoke sobre `Everything64.dll`) publicado con `PublishAot win-x64`: build sin avisos AOT/trim, arranque rápido, `initialize` + listado de tools correctos por stdio, resolución de la DLL junto al exe.
2. **V-P2**: medir tamaño/arranque/memoria del servidor real (estrategia elegida) y margen frente al timeout de OpenCode (evolucionada de V3 del decision record de transporte).
3. **V-P3**: resolución de `Everything64.dll` bajo AOT y comportamiento de rutas de aplicación (equivalente al aviso de `ProcessPath` vacío en single-file: verificar equivalente en AOT).
4. **V-P4 (plan B)**: si V-P1 falla, publish self-contained single-file del mismo esqueleto y medición comparativa.
5. **V-P5**: confirmar en pruebas que compilar `net10.0` con SDK 11.0.100 no introduce desviaciones (y decidir si se instala el SDK 10).
6. Heredadas y vigentes: **P1** bitness mixta x64↔x86 (independiente de la estrategia), **P3** URL oficial del SDK para C1, **P4** detección de instalación.
