# index-info Specification

## Purpose

Información del índice de Everything limitada a lo que el SDK v2 permite obtener de forma fiable: estado de carga de la base de datos, versión de Everything, máquina destino best-effort y estadísticas de la última consulta ejecutada en la sesión del servidor.

## Requirements

### Requirement: Estadísticas de consulta de Everything

El sistema SHALL exponer una herramienta de información del índice que devuelve las estadísticas de la última consulta ejecutada en la sesión del servidor: el total de coincidencias (conteo de elementos), los resultados disponibles en la lista actual y el desglose por tipo limitado a la página devuelta. La herramienta SHALL NOT exponer información que el SDK no permita obtener de forma fiable.

#### Scenario: Estadísticas tras una búsqueda

- **WHEN** se ha ejecutado una búsqueda con coincidencias y se invoca la información del índice
- **THEN** la respuesta incluye el total de coincidencias (elementos), los disponibles en la lista actual y el desglose por tipo de la página devuelta
- **AND** el desglose por tipo queda declarado como limitado a la página actual
- **AND** no declara totales de consulta separados por archivos/directorios ni totales de toda la base de datos

#### Scenario: Sin consulta previa

- **WHEN** la información del índice se invoca sin haber ejecutado búsquedas en la sesión
- **THEN** la respuesta incluye versión y estado de la base de datos
- **AND** indica que las estadísticas de consulta no están disponibles, con valores cero/ausentes explicados

### Requirement: Estado de la base de datos y versión de Everything

La herramienta de información del índice SHALL informar si la base de datos de Everything está cargada, la versión de Everything (major, minor, revision, build) y, best-effort, la máquina destino (arquitectura del proceso de Everything) según la decisión aprobada.

#### Scenario: Informe normal

- **WHEN** Everything >= 1.4.1 está en ejecución y se invoca la información del índice
- **THEN** la respuesta incluye la versión completa, el estado de carga de la base de datos y la máquina destino cuando está disponible

#### Scenario: Base de datos no cargada

- **WHEN** Everything está en ejecución pero la base de datos no está cargada
- **THEN** la respuesta informa del estado "no cargada" como diagnóstico
- **AND** las llamadas no fallan por ello

#### Scenario: Máquina destino no disponible

- **WHEN** Everything no provee información de máquina destino
- **THEN** el campo aparece como no disponible sin que la llamada falle

### Requirement: Solo consulta

La herramienta de información del índice SHALL ser exclusivamente de lectura: no SHALL ejecutar operaciones que modifiquen la base de datos, el historial o la configuración de Everything.

#### Scenario: Sin superficie de escritura

- **WHEN** el agente inspecciona los parámetros de la herramienta de información del índice
- **THEN** no existe ningún parámetro u opción que modifique el estado de Everything