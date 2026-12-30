# Design: transporte MCP del servidor de Everything

> **Estado: APROBADO por el usuario el 2026-12-30 — transporte elegido: stdio.** Este documento queda como decision record de la elección.

## Contexto y restricciones

- Runtime aprobado: **C# / .NET 10 (LTS)** con el SDK MCP oficial `ModelContextProtocol` (Tier 1, v2.x, alineado con la spec 2026-07-28), que soporta stdio, Streamable HTTP y SSE (legacy).
- Integración con Everything vía SDK oficial v2: IPC por mensajes de ventana con la aplicación **local** en ejecución (≥ 1.4.1). Sin acceso remoto inicial.
- Hecho verificado en el SDK vendorado (`sdk/src/Everything.c`): la API expone **estado global por proceso** (cadena de búsqueda, listas de resultados, ventana/ID de respuesta) protegido por un único `CRITICAL_SECTION`. Las llamadas son seguras en memoria entre hilos, pero la secuencia `Set*` → `Query` **no es atómica**: la concurrencia lógica debe serializarse a nivel de aplicación.
- Criterios del encargo: compatibilidad con OpenCode y clientes afines, facilidad de configuración, ejecución local sin red, seguridad/aislamiento, múltiples clientes simultáneos, ciclo de vida, complejidad, compatibilidad con el runtime elegido.

## Estado verificado del ecosistema (diciembre 2026)

- La spec MCP **2026-07-28** define dos transportes vigentes: **stdio** y **Streamable HTTP** (POST a un único endpoint; respuesta JSON o stream SSE acotado a la request). La spec es **stateless**: sin sesiones de protocolo, sin resumiabilidad; el stream `GET` se sustituye por la request `subscriptions/listen`; los POST llevan cabeceras `Mcp-Method`/`Mcp-Name`.
- **HTTP+SSE (transporte legacy 2024) está formalmente Deprecated** en 2026-07-28: no debe elegirse para nuevo desarrollo.
- **OpenCode** soporta ambos: `mcp.servers.<nombre>` con `type: "local"` + `command` (proceso hijo, stdio) o `type: "remote"` + `url` + `headers` (OAuth incluido). Otros clientes de escritorio (Claude Desktop, etc.) siguen el patrón comando-local para stdio.

## Comparativa

### 1. stdio

- **Compatibilidad OpenCode**: nativa (`type: "local"`); OpenCode lanza y supervisa el proceso hijo.
- **Configuración de clientes**: mínima — una entrada con el comando/ejecutable; sin URL, ni puerto, ni proceso persistente que gestionar.
- **Ejecución local / red**: cero dependencia de red; comunicación por tuberías stdin/stdout del proceso hijo. Sin puertos abiertos ni firewall.
- **Seguridad y aislamiento**: la superficie es el propio proceso (mismo usuario). No hay endpoint escuchando: otros procesos locales no pueden conectarse. Para una herramienta que expone metadatos del sistema de archivos, es la mínima exposición.
- **Múltiples clientes simultáneos**: cada cliente lanza **su propio proceso servidor** (una sesión por proceso). El estado global del SDK queda aislado por proceso; la concurrencia solo existe dentro de cada proceso (ver Consecuencias). Everything atiende consultas de varios procesos sin problema conocido (cada servidor crea su ventana listener propia); pendiente de prueba (validación V1).
- **Ciclo de vida**: lo gestiona el cliente (lanza al conectar, termina al desconectar). Sin huérfanos ni limpieza de puertos; sin demonio ni servicio que mantener.
- **Complejidad**: la más baja — sin hosting HTTP, sin auth, sin sesiones, sin gestión de puertos. Es la ruta más documentada del C# SDK.
- **Compatibilidad con runtime**: soportada de serie por el C# SDK (`WithStdioServerTransport`).
- **Gotchas conocidos**: stdout debe reservarse exclusivamente al protocolo (logs a stderr); el proceso debe arrancar rápido (los clientes suelen tener timeout de conexión) — relevante para elegir publish strategy (NativeAOT/framework-dependent), decisión ya pendiente y ajena a este change.

### 2. Streamable HTTP

- **Compatibilidad OpenCode**: soportada (`type: "remote"` + `url`), pensado para servidores remotos/gateway.
- **Configuración de clientes**: requiere que el servidor esté **corriendo** antes de configurar; URL + (opcional) cabeceras; más pasos y más puntos de fallo.
- **Ejecución local / red**: bind de un puerto localhost (elección de puerto libre, colisiones, firewall en algunos entornos corporativos). Red local innecesaria para un caso de uso estrictamente local.
- **Seguridad y aislamiento**: cualquier proceso local puede alcanzar el puerto salvo autenticación; la spec exige conformarse al framework de autorización HTTP para implementaciones con auth. Exponer metadatos del sistema de archivos en un puerto abierto es un riesgo evitable en este dominio.
- **Múltiples clientes simultáneos**: una única instancia puede servir varias sesiones (ventaja teórica), pero el **estado global del SDK obliga a serializar todas las consultas en el proceso** (cola/lock de aplicación), anulando el paralelismo y añadiendo contención. La statelessness de 2026-07-28 facilita escalar horizontalmente, irrelevante para un escritorio de un solo usuario.
- **Ciclo de vida**: el servidor debe mantenerse activo (inicio manual, programado o servicio); el cliente no lo lanza. Más operación: puertos, health, actualizaciones con reinicio.
- **Complejidad**: mayor — hosting HTTP, cabeceras `Mcp-Method`/`Mcp-Name`, `subscriptions/listen`, auth si se expone más allá de localhost.
- **Compatibilidad con runtime**: soportada por el C# SDK, pero es la ruta con más superficie de código propio.
- **Nota**: la spec 2026-07-28 es reciente; la interoperabilidad real cliente-servidor aún se está asentando (clientes que ofrecen solo SSE legacy, p. ej. OpenHands con el transporte por defecto obsoleto).

### 3. HTTP+SSE (legacy)

- Formalmente **Deprecated** en la spec 2026-07-28. Descartado de entrada: no implementar transporte deprecated en desarrollo nuevo.

### 4. Otros

- No existen transportes MCP oficiales adicionales en la spec vigente (WebSocket aparece en implementaciones no oficiales, fuera de estándar).

## Tabla resumen

| Criterio | stdio | Streamable HTTP |
|---|---|---|
| 1. Compatibilidad OpenCode | Nativa (`type: local`) | Soportada (`type: remote`) |
| 2. Config. clientes | Mínima (comando) | URL + servidor en marcha |
| 3. Local sin red | Total | Puerto localhost + firewall |
| 4. Seguridad/aislamiento | Sin superficie de red | Auth o riesgo de exposición local |
| 5. Multi-cliente | Proceso por cliente (estado aislado) | Proceso compartido + serialización forzada del SDK |
| 6. Ciclo de vida | Gestionado por el cliente | Demonio/servicio propio |
| 7. Complejidad | Baja | Media-alta |
| 8. Runtime (C#/.NET 10) | Soporte de serie | Soporte de serie, más superficie |

## Recomendación

**stdio** como transporte del servidor MCP de Everything.

Argumentos:
1. **El caso de uso es estrictamente local y monousuario**: no hay requisito de acceso remoto; Streamable HTTP aporta complejidad (red, auth, ciclo de vida) sin beneficio en este dominio.
2. **Alineación con la concurrencia real del SDK**: un proceso por cliente aísla el estado global de la DLL; con HTTP compartido habría que serializar todas las consultas igualmente, pagando la complejidad del transporte sin ganar paralelismo.
3. **Mínima superficie de seguridad** para una herramienta que expone metadatos del sistema de archivos.
4. **Configuración trivial en OpenCode y clientes afines** (`type: local` + comando), sin pasos de despliegue.
5. **No cierra puertas**: si en el futuro se requiere acceso remoto o multiusuario, se puede añadir Streamable HTTP como transporte alternativo (el C# SDK soporta ambos); la statelessness de la spec 2026-07-28 facilita esa migración. La decisión queda registrada como reversible.

## Configuración esperada en clientes MCP

OpenCode (`opencode.json` o `~/.config/opencode/opencode.json`):

```json
{
  "mcp": {
    "servers": {
      "everything": {
        "type": "local",
        "command": ["RUTAS/EverythingMcp.Server.exe"]
      }
    }
  }
}
```

Otros clientes de escritorio siguen el mismo patrón comando-local (p. ej., Claude Desktop: `command` + `args`). No se necesita URL ni proceso previo.

## Consecuencias arquitectónicas (si se aprueba)

- **Un proceso servidor por cliente/sesión**: sin estado compartido entre clientes; cada proceso carga su DLL `Everything64.dll` y crea su ventana listener de IPC.
- **Serialización interna obligada**: dentro de cada proceso, las llamadas `Set*`/`Query`/lectura de resultados deben ejecutarse bajo un lock o cola única (el `CRITICAL_SECTION` del SDK protege memoria, no la lógica de secuencia).
- **stdout reservado al protocolo MCP**: cualquier log/diagnóstico a stderr; el código de arranque no debe escribir en stdout.
- **Arranque rápido y tolerante a fallos**: si Everything no está en ejecución, el servidor debe responder a `initialize` correctamente y reportar `EVERYTHING_ERROR_IPC` con mensaje accionable en las herramientas (no fallar en el arranque).
- **Empaquetado**: el `command` del cliente apunta al ejecutable; la publish strategy (framework-dependent vs self-contained vs NativeAOT) sigue siendo decisión pendiente independiente, pero afecta al arranque y por tanto a la experiencia stdio.
- **Sin auth ni red**: no implementar servidor HTTP ni puertos en esta fase.

## Alternativas descartadas y motivos

- **Streamable HTTP**: sin requisito remoto que lo justifique; superficie de red y de ciclo de vida innecesarias; concurrencia peor alineada con el estado global del SDK; interoperabilidad aún en asentamiento. Reevaluar solo si aparece un requisito de acceso remoto/multiusuario.
- **HTTP+SSE (legacy)**: formalmente deprecated en la spec 2026-07-28; descartado por estándar.
- **WebSocket no oficial**: fuera de la spec MCP; descartado.

## Validaciones pendientes (previas o durante la implementación)

1. **V1 — Concurrencia multi-proceso**: probar consultas simultáneas de varios procesos servidor contra la misma instancia de Everything (ventanas listener múltiples, CopyData) antes de dar por bueno el modelo proceso-por-cliente.
2. **V2 — Concurrencia in-process**: verificar si el C# SDK ejecuta tool calls en paralelo y diseñar el lock/cola de la capa de integración en consecuencia.
3. **V3 — Arranque y timeout de clientes**: medir tiempo de arranque del ejecutable final (según publish strategy elegida) frente al timeout de conexión de OpenCode (5000 ms por defecto, configurable).
4. **V4 — Everything 1.5 alpha**: mantener la validación ya pendiente del decision record de runtime (compatibilidad del SDK v2 con 1.5); el transporte no la resuelve.
