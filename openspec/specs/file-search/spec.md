# file-search Specification

## Purpose

Búsqueda de archivos, directorios y volúmenes en el índice de Everything mediante la sintaxis de búsqueda propia de Everything, con las opciones de coincidencia del SDK oficial v2, ordenación y paginación, expuestas como herramienta MCP de solo lectura.

## Requirements

### Requirement: Búsqueda de texto de archivos, directorios y volúmenes

El sistema SHALL exponer una herramienta de búsqueda que consulta Everything mediante una cadena de texto con la sintaxis de búsqueda propia de Everything y devuelve los resultados coincidentes — archivos, directorios y volúmenes — en forma de lista.

#### Scenario: Búsqueda con coincidencias

- **WHEN** el agente invoca la herramienta de búsqueda con una consulta válida
- **THEN** la respuesta contiene una lista de resultados que incluye como mínimo nombre, ruta, ruta completa y tipo de resultado (archivo/directorio/volumen) de cada elemento
- **AND** la respuesta indica el número total de coincidencias de la consulta

#### Scenario: Búsqueda sin coincidencias

- **WHEN** la consulta no encuentra coincidencias en el índice
- **THEN** la herramienta responde con éxito y cero resultados
- **AND** la respuesta indica que no hay coincidencias, sin tratarse como error

### Requirement: Opciones de búsqueda del SDK

La herramienta de búsqueda SHALL soportar las opciones de coincidencia que provee el SDK oficial de Everything v2: búsqueda por ruta, distinción de mayúsculas/minúsculas, palabra completa y expresiones regulares. Cada opción SHALL tener un valor por defecto documentado y poder anularse por llamada.

#### Scenario: Búsqueda con expresiones regulares

- **WHEN** la búsqueda se invoca con expresiones regulares activadas y un patrón válido
- **THEN** la consulta se ejecuta con coincidencia por expresión regular

#### Scenario: Parámetro de búsqueda inválido

- **WHEN** un parámetro de búsqueda es inválido (p. ej. una expresión regular malformada detectada antes o durante la llamada)
- **THEN** la herramienta devuelve un error con información accionable
- **AND** el proceso no falla ni queda en estado inconsistente

### Requirement: Ordenación

La herramienta de búsqueda SHALL soportar ordenación por un único campo dentro del conjunto documentado (nombre, ruta, tamaño, extensión, fecha de creación, fecha de modificación, fecha de acceso), con dirección ascendente o descendente. El orden por defecto SHALL ser determinista y estar documentado.

#### Scenario: Ordenación por tamaño descendente

- **WHEN** la búsqueda se invoca con ordenación por tamaño y dirección descendente
- **THEN** los resultados se devuelven ordenados de mayor a menor tamaño

### Requirement: Paginación

La herramienta de búsqueda SHALL soportar paginación mediante desplazamiento (offset) y máximo de resultados, con un máximo por defecto y un límite duro documentados. Los valores fuera de rango SHALL producir errores de validación sin llegar a invocar a Everything.

#### Scenario: Paginación acotada

- **WHEN** la búsqueda se invoca con un desplazamiento y un máximo de resultados sobre una consulta con más coincidencias de las solicitadas
- **THEN** la respuesta contiene como máximo el número de resultados solicitados a partir del desplazamiento indicado
- **AND** la respuesta informa del total de coincidencias, dejando claro que hay más resultados

#### Scenario: Parámetros de paginación inválidos

- **WHEN** el máximo de resultados es menor o igual a cero, supera el límite duro, o el desplazamiento es negativo
- **THEN** la herramienta devuelve un error de validación con los valores permitidos
- **AND** no se invoca a Everything