# Design: lenguaje y runtime del servidor MCP de Everything

> **Estado: APROBADO por el usuario el 2026-12-30 — runtime elegido: C# / .NET 10 (LTS).** Este documento queda como decision record de la elección.

## Contexto y restricciones

- SDK oficial de Everything v2 aprobado y vendorado en `sdk/`: API C con exportaciones `__stdcall`, DLLs y libs por arquitectura (32/64/ARM/ARM64), comunicación por IPC (mensajes de ventana/CopyData) con la aplicación Everything ≥ 1.4.1 en ejecución.
- Criterios del proyecto: ligero y eficiente; integración nativa sin servicios externos; sin dependencias innecesarias; fácil de distribuir; separación entre la lógica de integración con Everything y el protocolo MCP; sin operaciones destructivas.
- Plataforma objetivo: Windows x64 como prioridad; otras arquitecturas solo si el SDK lo permite (existe DLL ARM64, no verificada contra Everything ARM64 real).
- Estudio realizado en diciembre de 2026; estado del ecosistema MCP verificado web mediante en esa fecha (especificación MCP 2026-07-28).

## Criterios de evaluación

1. Facilidad de interoperabilidad con la API C del SDK (`__stdcall`, punteros `LPCWSTR`/`LPWSTR`, `LARGE_INTEGER`/`FILETIME`).
2. Rendimiento y consumo de recursos.
3. Complejidad de desarrollo y mantenimiento.
4. Compatibilidad con Windows x64 y otras arquitecturas.
5. Distribución y requisitos de instalación.
6. Madurez del ecosistema MCP.
7. Facilidad de pruebas automatizadas.

## Estado verificado del ecosistema MCP (diciembre 2026)

- SDKs oficiales en la organización `modelcontextprotocol`: TypeScript, Python, Go, C#, Rust y Ruby son **Tier 1** (soporte completo); **Java es Tier 2**; Kotlin, Swift y PHP Tier 3.
- C# SDK v2.4.0: alineación estable con la spec 2026-07-28; transportes stdio, Streamable HTTP y SSE; samples con inyección de dependencias y OpenTelemetry.
- TypeScript SDK: Tier 1; paquete monolítico sustituido por paquetes enfocados (`@modelcontextprotocol/server`, `/client`).
- Nota: el sample "EverythingServer" del repositorio csharp-sdk oficial es una plantilla genérica de servidor (EchoTool, AddTool…), **no** una integración con voidtools; no es precedente reutilizable.

## Comparativa

### 1. C# / .NET

- **Interoperabilidad**: excelente. P/Invoke (`DllImport`) es first-class en el runtime; `UnmanagedFunctionPointer` cubre `__stdcall`; marshaling estándar de `LPCWSTR`, parámetros out y structs. El propio SDK vendorado incluye ejemplos C# (proyectos x86 y x64 con P/Invoke) que sirven de referencia directa.
- **Rendimiento**: JIT maduro; opciones de arranque rápido y ejecución sin runtime mediante NativeAOT o trimming. Suficiente para cargas de búsqueda por lotes.
- **Complejidad**: baja-media. Tooling muy maduro (dotnet CLI, Visual Studio), generators para tools MCP (`[McpServerTool]`), ecosistema de testing robusto.
- **Arquitecturas**: win-x64, win-x86, win-arm64. El proceso debe coincidir en arquitectura con la DLL cargada (`Everything64.dll` en x64).
- **Distribución**: framework-dependent (requiere runtime .NET) o self-contained single-file; NativeAOT produce un exe único sin runtime instalado.
- **Ecosistema MCP**: SDK oficial Tier 1, alineado con la spec vigente; respaldo de Microsoft y amplia adopción en herramientas Windows.
- **Pruebas**: xUnit/NUnit; los handlers MCP son testeables sin cliente real (SDK provee clientes de test).
- **Observación de coherencia**: el `.gitignore` del proyecto ya anticipa artefactos .NET/MSBuild (`bin/`, `obj/`, `TestResults/`, `.vs/`); sugerencia del entorno, no argumento técnico.

### 2. TypeScript / Node.js

- **Interoperabilidad**: la más débil de las candidatas principales. No hay bindings nativos del SDK; opciones: FFI de terceros (koffi, binarios precompilados), FFI nativo experimental de Node (documentado en Node 26, pero con límite de ~3 argumentos totales en Win64, insuficiente para funciones como `Everything_GetResultFullPathNameW`), o addon nativo propio (node-addon-api, requiere toolchain C++). `node-ffi` clásico está sin mantener; `ffi-napi` exige node-gyp.
- **Rendimiento**: V8 rápido, pero el overhead FFI por llamada es reportadamente 10-100× mayor que una llamada nativa, agravado por el marshaling de muchos resultados (una llamada por resultado para leer strings).
- **Complejidad**: baja para el servidor MCP, media-alta para la capa FFI.
- **Arquitecturas**: debe empaquetarse por RID (win-x64, win-arm64); los binarios FFI también.
- **Distribución**: requiere Node.js instalado, bundling (~50 MB+), SEA (single executable applications) aún experimental, o bun/deno compile.
- **Ecosistema MCP**: Tier 1, referencia histórica; mayor volumen de ejemplos comunitarios.
- **Pruebas**: jest/vitest, muy buenos.

### 3. Python

- **Interoperabilidad**: buena con `ctypes`/`cffi` (stdlib); `WinDLL` para `__stdcall`. Sin compilación.
- **Rendimiento**: la peor de las candidatas (GIL, marshaling por resultado). Aceptable para búsquedas, contradictorio con "ligero y eficiente".
- **Complejidad**: muy baja; prototipado más rápido.
- **Arquitecturas**: win-x64/win-arm64 según build de Python; debe emparejarse con la DLL.
- **Distribución**: la peor: requiere Python instalado o PyInstaller/uv (exes grandes, arranque lento, falsos positivos de antivirus habituales).
- **Ecosistema MCP**: Tier 1 (FastMCP); enorme volumen de ejemplos.
- **Pruebas**: pytest, excelente.

### 4. Java

- **Interoperabilidad**: aceptable. JNA (sin compilación, maduro) o Panama FFM (Java 21+, estándar y eficiente).
- **Rendimiento**: bueno tras JIT; arranque lento (GraalVM AOT lo resuelve pero añade complejidad).
- **Complejidad**: media-alta; verboso para un servidor pequeño.
- **Distribución**: requiere JRE/JDK; jlink para runtime customizado; poco adecuado para un helper de escritorio "ligero".
- **Ecosistema MCP**: SDK oficial solo Tier 2 (java-sdk / Spring AI); menos maduro que Tier 1.
- **Pruebas**: JUnit, buenos.
- **Conclusión**: sin ventajas relevantes frente a C# para este caso; descartable.

### 5. Go y Rust (alternativas secundarias)

- **Go**: `syscall.NewLazyDLL`/`LazyProc` en stdlib soporta `__stdcall`; binario estático único de pocos MB (mejor distribución de todas); MCP SDK Tier 1 pero más reciente, menos ejemplos y menos adopción. Ventaja clara solo si el footprint mínimo prevalece.
- **Rust**: bindings vía crate `windows`; exe único; MCP SDK Tier 1; curva de pronunciada y ecosistema MCP aún reducido. Sobredimensionado para el problema.

## Tabla resumen

| Criterio | C#/.NET | Node/TS | Python | Java | Go |
|---|---|---|---|---|---|
| 1. Interop API C | ★★★★★ (P/Invoke + ejemplos del SDK) | ★★☆☆☆ (FFI terceros/experimental) | ★★★★☆ (ctypes stdlib) | ★★★★☆ (JNA/Panama) | ★★★★☆ (LazyDLL stdlib) |
| 2. Rendimiento/recursos | ★★★★☆ | ★★★☆☆ | ★★☆☆☆ | ★★★☆☆ | ★★★★★ |
| 3. Complejidad dev/mant. | ★★★★☆ | ★★★★☆ | ★★★★★ | ★★★☆☆ | ★★★☆☆ |
| 4. Arquitecturas Win | ★★★★★ | ★★★★☆ | ★★★☆☆ | ★★★★☆ | ★★★★★ |
| 5. Distribución | ★★★★☆ (self-contained/AOT) | ★★★☆☆ | ★★☆☆☆ | ★★☆☆☆ | ★★★★★ |
| 6. Ecosistema MCP | ★★★★★ (Tier 1, v2.4) | ★★★★★ (Tier 1) | ★★★★★ (Tier 1) | ★★★☆☆ (Tier 2) | ★★★★☆ (Tier 1, joven) |
| 7. Pruebas | ★★★★★ | ★★★★★ | ★★★★★ | ★★★★☆ | ★★★★☆ |

## Recomendación

**C# / .NET 10 (LTS, soporte hasta noviembre 2028)** como runtime propuesto, con **Go** como alternativa si el usuario prioriza un binario único mínimo por encima del resto.

Argumentos:
1. **Interoperabilidad sin fricción**: P/Invoke es estándar del runtime y el SDK vendorado incluye ejemplos C# de referencia; ninguna otra candidata ofrece este alineamiento (SDK + ejemplos + ecosistema).
2. **Ecosistema MCP Tier 1** alineado con la spec 2026-07-28, con transportes stdio y HTTP (la decisión de transporte sigue abierta y no queda prejuiciada).
3. **Distribución razonable**: publish self-contained single-file o NativeAOT; sin requisitos exóticos.
4. **Mantenimiento**: LTS garantizado hasta 2028, tooling y testing de primera clase.

Go queda como segunda opción legítima: mejor distribución (exe único, pocos MB), interop stdlib suficiente; se descarta como primera opción por ecosistema MCP más joven y menos documentación/adopción.

## Consecuencias de la decisión propuesta (si se aprueba)

- El proyecto se estructura como solución .NET con separación clara: capa de integración con Everything (P/Invoke sobre `sdk/dll/Everything64.dll`) y capa MCP (`ModelContextProtocol` SDK), según el criterio de diseño ya acordado.
- Target `net10.0` con RID `win-x64` (evaluar `win-arm64` si hay usuarios ARM64; la DLL ARM64 existe pero no está verificada).
- Dependencia nueva a tramitar en la proposal de implementación: paquete NuGet del C# SDK MCP (Tier 1). El runtime .NET o el publish strategy (framework-dependent vs self-contained) se decidirá en ese cambio.
- Las DLL del SDK no están versionadas (`sdk/` en `.gitignore`): el empaquetado/detección de la instalación de Everything sigue siendo decisión pendiente independiente.
- La arquitectura del proceso debe coincidir con la DLL; un servidor x64 carga `Everything64.dll`.

## Alternativas descartadas y motivos

- **TypeScript/Node.js**: capa FFI frágil o experimental (límites de argumentos en Win64, dependencias de terceros o toolchain C++), overhead por llamada, distribución con bundling. El ecosistema MCP Tier 1 no compensa la fricción de interoperabilidad, que es el requisito dominante.
- **Python**: distribución (requiere runtime o empaquetado pesado) y rendimiento; descartado pese a ser el más rápido de prototipar y su Tier 1.
- **Java**: JVM como requisito de instalación, SDK MCP Tier 2 y ninguna ventaja frente a C# para este dominio.
- **Rust**: curva de desarrollo y ecosistema MCP reducido para el beneficio; sin ventaja decisiva.
- **Go**: no descartado, relegado a alternativa (ver Recomendación).

## Riesgos y validaciones pendientes (previas a la implementación)

1. **Emparejamiento de arquitectura**: verificar si el IPC por mensajes de ventana funciona entre procesos de distinta bitness (p. ej., servidor x64 con Everything 32 bits); no verificable sin prueba.
2. **Everything en ejecución**: el servidor debe detectar y reportar `EVERYTHING_ERROR_IPC` con mensaje accionable para el agente (diseño de la capa MCP, change posterior).
3. **Compatibilidad Everything 1.5 alpha**: el SDK v2 está anotado para 1.4.1+; verificar comportamiento contra 1.5 antes de prometerlo.
4. **Empaquetado de DLLs no versionadas**: estrategia de entrega (copiar `sdk/dll/` al publish, detección en runtime, o instrucción al usuario) — decisión pendiente independiente de esta.
5. **NativeAOT vs framework-dependent**: elegir en la proposal de implementación según objetivo de distribución; ambos compatibles con P/Invoke.
