# everything-mcp

Servidor **MCP (Model Context Protocol)** para [Everything](https://www.voidtools.com/) (voidtools): búsqueda de archivos y directorios e información del índice para agentes de IA, mediante las herramientas `search` e `index_info`.

- **Solo lectura**: no expone operaciones administrativas/destructivas de Everything.
- **Transporte stdio**, un proceso servidor por cliente. Sin red, sin servicio, sin autenticación.
- Integración nativa con el **SDK oficial de Everything v2** (P/Invoke sobre `Everything64.dll`).

## Requisitos

- Windows **x64**.
- [Everything](https://www.voidtools.com/) **1.4.1 o superior en ejecución** (recomendado: el último build 1.4.1.x; verificado con 1.4.1.1032).
- **Everything 1.5 no está soportado/verificado** con el SDK v2 (el SDK oficial de 1.5 usa named pipes con una API distinta); el servidor lo rechaza con un mensaje informativo.
- **No** requiere .NET runtime instalado: el ejecutable es NativeAOT autocontenido.

## Instalación

1. Obtén el paquete (producido por `.\build.ps1` en `artifacts\publish\`):
   - `EverythingMcp.Server.exe`
   - `Everything64.dll` (wrapper del SDK oficial de Everything, MIT)
   - `LICENSES.txt`
2. Copia el directorio a una ruta estable y **mantén los ficheros juntos** (el ejecutable carga la DLL desde su directorio).
3. Configura tu cliente MCP (ver abajo).

### Despliegue

La ruta de despliegue **nunca se guarda en el repositorio**: se indica en cada ejecución mediante el parámetro `-DeployTo` o la variable de entorno `EVERYTHING_MCP_DEPLOY_TO`:

```powershell
.\build.ps1 -DeployTo "C:\ruta\a\tu\carpeta"
# o bien
$env:EVERYTHING_MCP_DEPLOY_TO = "C:\ruta\a\tu\carpeta"; .\build.ps1
```

El paquete completo (exe + `Everything64.dll` + `LICENSES.txt`) se copia al destino indicado (la carpeta se crea si no existe). Cada cliente MCP puede apuntar a su propia copia del paquete en una subcarpeta de tu elección.

### Compilar desde el código

- Requisitos de build: .NET SDK (verificado con SDK 11 compilando `net10.0`) y MSVC (Visual Studio Build Tools con componentes C++) para NativeAOT.
- `.\build.ps1` — pipeline completo: descarga el SDK oficial de voidtools (cacheado en `artifacts\cache`), publica AOT `win-x64`, aprovisiona `Everything64.dll`, genera `LICENSES.txt` y elimina símbolos de depuración.
- Desarrollo: `dotnet build` y `dotnet test`. Las pruebas de integración auto-detectan Everything y se omiten si no está disponible (nunca fallan por falta de la dependencia).

## Configuración de clientes MCP

### OpenCode (`opencode.json`)

```json
{
  "mcp": {
    "servers": {
      "everything": {
        "type": "local",
        "command": ["RUTA\\ABSOLUTA\\EverythingMcp.Server.exe"]
      }
    }
  }
}
```

### Otros clientes de escritorio (Claude Desktop, etc.)

Mismo patrón comando-local: `command` apunta al ejecutable. No hace falta URL ni proceso previo: el cliente lanza el servidor bajo demanda.

## Herramientas

### `search`

Busca archivos, directorios y volúmenes con la sintaxis de búsqueda de Everything.

| Parámetro | Tipo | Defecto | Descripción |
|---|---|---|---|
| `query` | string | `""` | Consulta con sintaxis Everything (p. ej. `informe`, `ext:pdf size:>10mb`). Vacío = todo. |
| `matchPath` | bool | `false` | Coincidir también contra rutas. |
| `matchCase` | bool | `false` | Distinguir mayúsculas. |
| `matchWholeWord` | bool | `false` | Solo palabras completas. |
| `regex` | bool | `false` | Expresión regular. |
| `sort` | string | `name` | `name\|path\|size\|extension\|created\|modified\|accessed`. |
| `sortDirection` | string | `ascending` | `ascending\|descending`. |
| `offset` | int | `0` | Desplazamiento de paginación (>= 0). |
| `maxResults` | int | `100` | Máximo 1-1000. |
| `fields` | string | `""` | CSV de metadatos opcionales: `extension,size,created,modified,accessed,attributes,runcount`. |

**Éxito**: `{items:[{name,path,fullPath,type,extension?,size?,dateCreated?,dateModified?,dateAccessed?,attributes?[],runCount?}], totalMatches, hasMore, breakdown:{files,folders,volumes,unknown}}`

- `totalMatches`: coincidencias totales de la consulta. `breakdown`: desglose por tipo **limitado a la página devuelta** (el SDK v2 no provee totales por tipo de toda la consulta).
- Los campos de metadatos solo aparecen si se solicitaron en `fields`; los valores no disponibles se omiten (no se confunden con cero).

**Error**: `{status, error}` con `status` ∈ `invalid_parameters`, `dll_missing`, `architecture_mismatch`, `not_running`, `version_too_old`, `version_unsupported`, `version_unknown`, `query_error`, `operation_timeout`. El mensaje de `error` es accionable.

Ejemplos:

```json
{"query": "informe", "sort": "modified", "sortDirection": "descending", "maxResults": 20}
{"query": "ext:pdf size:>10mb", "fields": "size,modified"}
```

### `index_info`

Sin parámetros. Devuelve `{version, databaseLoaded, targetMachine, lastSearch?:{totalMatches, availableInList, breakdown:{...}}, note?}` o `{status, error}`.

- `lastSearch`: estadísticas de la última búsqueda ejecutada en esta sesión del servidor (ausente si aún no hay ninguna, con `note` explicativo).
- `targetMachine`: valor best-effort del proceso de Everything (`1`=x86, `2`=x64, `3`=ARM, `4`=ARM64; `0`=no reportado).

## Diagnóstico de problemas

| Status | Significado / acción |
|---|---|
| `not_running` | Everything no está en ejecución: inicialo y reintenta. |
| `version_too_old` / `version_unsupported` | Versión de Everything fuera del rango soportado (mínimo 1.4.1; 1.5+ no verificado). |
| `dll_missing` / `architecture_mismatch` | Problema de empaquetado: restaura `Everything64.dll` junto al ejecutable (x64). |
| `invalid_parameters` | Parámetros fuera de rango; el mensaje lista los valores permitidos. |
| `operation_timeout` | La operación excedió el timeout (por defecto 30 s): reintenta o reduce `maxResults`. |
| `query_error` | Error del SDK de Everything (el mensaje incluye el código). |

Los logs de diagnóstico van por **stderr** del proceso (stdout está reservado exclusivamente al protocolo MCP).

## Limitaciones conocidas

- Everything 1.5 no soportado/verificado (SDK v2 = IPC por mensajes de ventana de 1.4.x).
- Totales por tipo (archivos/directorios) solo de la página devuelta; sin conteos de toda la base de datos (el SDK v2 no los provee).
- Bitness mixta (servidor x64 ↔ instancia x86 respondiente) no verificada; se recomienda la instalación x64 de Everything.
- Una consulta en curso no puede abortarse a mitad de IPC: el timeout acota la espera del llamante y la secuencia in-flight completa bajo el lock de serialización.

## Licencias

Ver `LICENSES.txt` del paquete: wrapper del SDK de Everything (MIT), `ModelContextProtocol` (Apache-2.0) y componentes .NET (MIT).
