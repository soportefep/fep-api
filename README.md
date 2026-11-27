# fep-api

API única de la Federación Española de Pádel (FEP) para la **web**, la **app móvil** y los **integradores**.

> Proyecto en construcción, paso a paso. Cada paso es un commit.

## Requisitos

- .NET SDK 10 (versión fijada en `global.json`; `dotnet --version` debe mostrar 10.0.x).
- Git.
- Para los pasos con base de datos (a partir del 9): un SQL Server **local de pruebas**. Nunca la base de datos real.

## Reglas básicas

- **Ningún secreto en el repositorio** (cadenas de conexión, claves de Redsys, tokens…): en desarrollo se usan
  *user secrets*; en servidor, variables de entorno o Key Vault.
- **Nunca se conecta a la base de datos real** desde desarrollo ni desde los tests.

## Ruta de construcción

| Bloque | Pasos |
|---|---|
| A · Cimientos | 1 Entorno · 2 Repositorio · 3 Reglas de compilación · 4 Solución y proyectos · 5 Esqueleto de la API · 6 Superficies y seguridad base · 7 Tests de arquitectura · 8 Integración continua |
| B · Transversales | 9 Acceso a datos · 10 CORS, límites, caché, errores, logs · 11 Contrato OpenAPI |
| C · API existente | 12 Migrar módulos de `web-fep-002` · 13 Conectar la web · 14 Despliegue en preproducción |
| D · Identidad y zona privada | 15 FEP.Identity · 16 `/me` de lectura · 17 Inscripciones y pagos |
| E · Resto | 18 Gestión por módulos · 19 Integradores y fachada Legacy · 20 Cierre de la API antigua |

Estado: **paso 3** (reglas de compilación).

## Reglas de compilación

- `Directory.Build.props`: se aplica a todos los proyectos. .NET 10, tipos que admiten null explícitos, **advertencias
  como errores**, analizadores de código, estilo de `.editorconfig` comprobado al compilar y **auditoría de paquetes
  vulnerables**.
- `Directory.Packages.props`: versiones de NuGet centralizadas. Los `.csproj` declaran el paquete sin versión.
