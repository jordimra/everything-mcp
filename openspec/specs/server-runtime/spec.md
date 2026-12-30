# server-runtime Specification

## Purpose

Comportamiento operativo del servidor MCP de Everything: ciclo de vida stdio con un proceso por cliente, stdout exclusivo del protocolo con diagnóstico por stderr, detección de dependencias y compuerta de versión, taxonomía de errores accionables, serialización y cancelación del acceso al SDK, y garantía de solo consulta.

## Requirements

### Requirement: Operación stdio y ciclo de vida del proceso

El servidor SHALL operar como servidor MCP sobre el transporte stdio, con un proceso servidor por cliente MCP. El servidor SHALL arrancar y completar el handshake MCP (initialize) sin requerir que Everything esté instalado ni en ejecución. El servidor SHALL terminar limpiamente cuando el cliente desconecte o cierre stdin, sin dejar procesos huérfanos.

#### Scenario: Arranque sin Everything

- **WHEN** el cliente lanza el servidor con Everything no instalado o no en ejecución
- **THEN** el servidor arranca y responde correctamente a initialize y al listado de herramientas
- **AND** las herramientas de búsqueda devuelven un error accionable, sin fallo de arranque

#### Scenario: Desconexión del cliente

- **WHEN** el cliente MCP cierra la conexión
- **THEN** el servidor termina limpiamente

### Requirement: stdout exclusivo del protocolo y diagnóstico por stderr

stdout SHALL estar reservado exclusivamente al protocolo MCP; todo log y diagnóstico SHALL escribirse por stderr.

#### Scenario: Logging durante la operación

- **WHEN** el servidor registra información, advertencias o errores
- **THEN** la salida de diagnóstico va por stderr y stdout solo contiene mensajes del protocolo MCP

### Requirement: Detección de dependencias

El servidor SHALL detectar: (a) la presencia de la DLL del wrapper del SDK junto al ejecutable; (b) si Everything está en ejecución, mediante la sonda IPC del SDK; (c) si Everything está instalado, best-effort y sin asumir rutas fijas de instalación. Los resultados de detección SHALL reflejarse en errores accionables, priorizando la señal IPC sobre la de instalación.

#### Scenario: DLL ausente

- **WHEN** la DLL del wrapper del SDK no está disponible junto al ejecutable
- **THEN** las herramientas devuelven un error de empaquetado que identifica el fichero ausente
- **AND** el fallo no es silencioso

#### Scenario: Everything no en ejecución

- **WHEN** la sonda IPC indica que Everything no está en ejecución
- **THEN** las herramientas devuelven un mensaje que indica al agente iniciar Everything y reintentar

#### Scenario: Instalación no detectada con dudosa fiabilidad

- **WHEN** la detección best-effort de instalación no encuentra Everything pero la sonda IPC no confirma lo contrario
- **THEN** el mensaje prioriza la señal "no en ejecución" y no afirma con certeza que Everything no está instalado

### Requirement: Compuerta de versión de Everything

El servidor SHALL soportar exclusivamente Everything >= 1.4.1 (versión mínima aprobada). Una versión < 1.4.1 SHALL producir un error de versión no soportada; una versión >= 1.5 SHALL producir un rechazo informativo (compatibilidad no verificada con el SDK v2). Una versión ilegible o desconocida NO SHALL tratarse como compatible.

#### Scenario: Versión por debajo del mínimo

- **WHEN** Everything en ejecución es anterior a 1.4.1
- **THEN** las herramientas devuelven un error indicando la versión mínima soportada (1.4.1)

#### Scenario: Everything 1.5

- **WHEN** Everything en ejecución es 1.5.x
- **THEN** las herramientas devuelven un rechazo informativo explicando que 1.5 no está soportado/verificado con el SDK v2 y recomendando 1.4.1.x

#### Scenario: Versión desconocida

- **WHEN** la sonda de versión no puede leer la versión sin producir un error IPC
- **THEN** el servidor trata la versión como desconocida y no la da por compatible

### Requirement: Taxonomía de errores accionables

El servidor SHALL clasificar y reportar sin fallos silenciosos las clases de error de la taxonomía: DLL ausente, arquitectura incompatible, IPC no disponible (no instalado/no en ejecución), versión no soportada (< 1.4.1 o >= 1.5), error de consulta (con código del SDK), timeout y parámetros inválidos. Cada error SHALL incluir información accionable para el agente. Los resultados vacíos NO SHALL tratarse como error.

#### Scenario: Arquitectura incompatible

- **WHEN** la DLL cargada no coincide con la arquitectura del proceso
- **THEN** el error identifica el problema de arquitectura sin derribar el proceso

#### Scenario: Error de consulta

- **WHEN** una consulta a Everything falla devolviendo un código de error del SDK
- **THEN** la respuesta incluye el código y su significado, y el servidor continúa operativo

#### Scenario: Timeout

- **WHEN** una operación con Everything excede el timeout documentado
- **THEN** la herramienta devuelve un error de timeout sin bloquear indefinidamente el proceso
- **AND** las peticiones posteriores continúan sirviéndose

### Requirement: Serialización y cancelación del acceso al SDK

Todo acceso al SDK de Everything dentro del proceso SHALL serializarse (el SDK mantiene estado global por proceso); las llamadas concurrentes SHALL encolarse con espera acotada. La cancelación SHALL ser cooperativa: una operación cancelada no SHALL dejar el estado del SDK inconsistente para la operación siguiente.

#### Scenario: Búsquedas concurrentes

- **WHEN** dos llamadas de herramientas se solapan en el mismo proceso servidor
- **THEN** las llamadas se ejecutan serializadas y cada una devuelve resultados consistentes con su propia consulta
- **AND** la espera de la segunda llamada está acotada (no indefinida)

#### Scenario: Operación cancelada

- **WHEN** una operación en curso es cancelada por el cliente
- **THEN** el servidor marca la cancelación, descarta el procesamiento de resultados y la siguiente operación parte de un estado limpio

### Requirement: Garantía de solo consulta

El servidor SHALL NOT exponer ni ejecutar operaciones administrativas o destructivas de Everything (cerrar la aplicación, reconstruir o guardar la base de datos, actualizar índices de carpetas, borrar historial, modificar contadores de ejecuciones o la configuración). Todas las herramientas expuestas SHALL ser de solo consulta.

#### Scenario: Sin superficie destructiva

- **WHEN** el agente lista las herramientas del servidor
- **THEN** todas las herramientas expuestas son consultas de lectura
- **AND** ninguna puede modificar la base de datos, la configuración o el estado del proceso de Everything

### Requirement: Validación de parámetros

Las herramientas SHALL validar sus parámetros (tipos, rangos y valores permitidos) antes de invocar al SDK y SHALL devolver errores de validación explícitos y accionables.

#### Scenario: Valor fuera del conjunto permitido

- **WHEN** una herramienta se invoca con un parámetro cuyo valor no pertenece al conjunto permitido (p. ej. un campo de ordenación no definido)
- **THEN** la herramienta devuelve un error de validación que enumera los valores permitidos
- **AND** no se invoca a Everything