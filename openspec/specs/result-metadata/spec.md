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

Cuando Everything no provea un valor para un campo solicitado (p. ej. tamaño de una carpeta o volumen, fecha no disponible), la herramienta SHALL representarlo explícitamente como no disponible **omitiendo el campo de la respuesta**; NUNCA SHALL devolver un centinela del SDK (p. ej. tamaño negativo), un cero ni un valor vacío engañoso. Los tamaños negativos del SDK (centinela de "sin tamaño") SHALL mapearse a no disponible. La misma semántica de omisión aplica a los campos no solicitados.

#### Scenario: Valor no disponible

- **WHEN** se solicitan metadatos que incluyen un campo que Everything no provee para un resultado concreto
- **THEN** el campo no aparece en la respuesta (omitido como no disponible)
- **AND** no se muestra como cero ni como centinela

#### Scenario: Centinela de tamaño en carpetas y volúmenes

- **WHEN** se solicita el campo de tamaño y un resultado es una carpeta o un volumen sin tamaño
- **THEN** el campo de tamaño no aparece en la respuesta
- **AND** no aparece el centinela negativo del SDK (-1) ni ningún otro valor numérico engañoso

#### Scenario: Cero real conservado

- **WHEN** un resultado tiene un tamaño real de cero bytes y se solicita el campo de tamaño
- **THEN** el campo aparece con valor cero (no se confunde con "no disponible")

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
