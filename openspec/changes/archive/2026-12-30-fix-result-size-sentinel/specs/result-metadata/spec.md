# result-metadata — Delta spec

## MODIFIED Requirements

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
