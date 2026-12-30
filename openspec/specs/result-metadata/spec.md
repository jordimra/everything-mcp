# result-metadata Specification

## Purpose

Metadatos detallados por resultado de búsqueda (extensión, tamaño, fechas, atributos y número de ejecuciones), con representación explícita de valores no disponibles, formatos estables (ISO 8601 UTC y banderas con nombre) y sujeción a la compuerta de versión aprobada (Everything >= 1.4.1).

## Requirements

### Requirement: Campos de metadatos opcionales por resultado

La búsqueda SHALL permitir al agente solicitar metadatos adicionales por resultado: extensión, tamaño, fecha de creación, fecha de modificación, fecha de acceso, atributos y número de ejecuciones (run count). Cuando no se soliciten, la respuesta SHALL contener únicamente los campos base (nombre, ruta, ruta completa, tipo).

#### Scenario: Solicitud de metadatos

- **WHEN** la búsqueda se invoca solicitando los campos de tamaño y fecha de modificación
- **THEN** cada resultado devuelto incluye esos campos
- **AND** los campos no solicitados no aparecen en la respuesta

### Requirement: Representación de valores no disponibles

Cuando Everything no provea un valor para un campo solicitado (p. ej. tamaño de un volumen, fecha no disponible), la herramienta SHALL representarlo explícitamente como no disponible, sin confundirlo con un valor cero o vacío real.

#### Scenario: Valor no disponible

- **WHEN** se solicitan metadatos que incluyen un campo que Everything no provee para un resultado concreto
- **THEN** el campo aparece como no disponible (nulo) en la respuesta
- **AND** no se muestra como cero

### Requirement: Formatos de fechas y atributos

Las fechas SHALL devolverse en formato ISO 8601 en UTC. Los atributos SHALL devolverse como conjunto de banderas con nombre (solo lectura, oculto, sistema, directorio, archivo, etc.), no como valor numérico sin interpretar.

#### Scenario: Fechas y atributos solicitados

- **WHEN** la búsqueda se invoca solicitando fecha de creación y atributos
- **THEN** la fecha de creación se devuelve como cadena ISO 8601 (UTC)
- **AND** los atributos se devuelven como lista de nombres de banderas

### Requirement: Metadatos sujetos a la compuerta de versión

La exposición de metadatos SHALL operar únicamente con la compuerta de versión superada (Everything >= 1.4.1, decisión aprobada): las funciones de metadatos del SDK requieren 1.4.1. El diagnóstico opcional reservado a builds >= 1.4.1.859 SHALL omitirse sin error en builds anteriores.

#### Scenario: Builds anteriores a 1.4.1.859

- **WHEN** la versión detectada de Everything es >= 1.4.1 pero < 1.4.1.859
- **THEN** los metadatos estándar operan con normalidad
- **AND** cualquier diagnóstico opcional exclusivo de 1.4.1.859 se omite sin producir errores