# Tasks

## Fix y pruebas

- [x] 1.1 Mapear los tamaños negativos del SDK (centinela "sin tamaño") a no disponible en `EverythingClient.ReadItems` (`size < 0` → null), con pruebas unitarias: carpeta/volumen con tamaño -1 → no disponible; tamaño real 0 → conservado; tamaños positivos → conservados; la respuesta JSON de la herramienta omite el campo `size` cuando es no disponible. Verificación: nuevas pruebas verdes en `EverythingMcp.Tests`.

## Documentación

- [x] 2.1 Comprobar la coherencia del README (documenta "los valores no disponibles se omiten"): ajustar la redacción solo si hiciera falta tras el fix. Verificación: el README es consistente con la spec `result-metadata` sincronizada.

## Verificación y re-despliegue

- [x] 3.1 Suite de pruebas completa verde (`dotnet test`, sin regresiones sobre las 84 existentes). Verificación: `dotnet test` con EXIT=0.
- [x] 3.2 Rebuild del paquete (`build.ps1`) y verificación del fix en el artefacto publicado: búsqueda de carpetas/volúmenes con `fields=size` → el campo `size` queda omitido. Verificación: comprobación e2e sobre el exe publicado.
- [x] 3.3 Re-despliegue al destino elegido por el usuario (`build.ps1 -DeployTo <ruta>` o variable de entorno `EVERYTHING_MCP_DEPLOY_TO`; la ruta nunca se escribe en ficheros del repo). Verificación: paquete actualizado en el destino + smoke `initialize`.

## Workflow follow-up

- Commit obligatorio al terminar el apply (directiva padre).
- Archive: sync del delta spec a la spec principal; subida de **patch** (`0.1.0` → `0.1.1`, corrección) y regeneración de `build` (directiva padre); commit.
