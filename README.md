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

Estado: **paso 12** (migración por módulos). Bloques A y B terminados; el SQL se prueba contra un SQL Server temporal en
Docker (en la CI) con un esquema reconstruido, a falta del esquema real de la BD.

## Módulos

Mismo nombre en `FEP.Application/<Modulo>`, `FEP.Contracts/<Modulo>`, `FEP.Infrastructure/Datos/Repositorios/<Modulo>`
y en los tests; las carpetas se crean al migrar o desarrollar el primer endpoint de cada módulo.

| Módulo | Qué cubre |
|---|---|
| `Formacion` | Convocatorias, cursos y jornadas, inscripciones, exámenes, vídeos, bolsa de empleo |
| `Contenidos` | Noticias, documentos, multimedia, banners, avisos, patrocinadores, micrositios, portada |
| `Federacion` | Federaciones autonómicas, órganos de gobierno, equipo, transparencia |
| `Clubes` | Buscador, ficha, cercanos, datos del propio club |
| `Competicion` | Calendario, campeonatos, cuadros, horarios, resultados y **categorías por edad** |
| `Rankings` | Clasificaciones, normativa, historial, estadísticas |
| `Licencias` | Fichas y licencias, buscador, foto, **tarifas de licencia** |
| `Territorios` | Países, comunidades autónomas, provincias y localidades (antes llamado «Maestros») |
| `Asistente` | Chat FEPi |
| … | Inscripciones, Pagos, Arbitraje, Ligas, Certificados, Sanciones, Elecciones, Licitaciones, Comunicaciones, Eventos, Informes, Administracion, Personal, Integraciones, Cuenta |

**Estado del paso 12 por módulo.** Los que tienen operaciones en la API antigua se migran desde ella (tabla de la
sección siguiente); los que solo existen en la web se migran desde las páginas ASP de la web actual, con `web-fep-002`
como referencia. Las rutas publicadas **se mantienen** aunque el módulo interno se llame distinto.

| Módulo | Fuente | Estado |
|---|---|---|
| Formación | Web (`index.asp`) | ✅ Convocatorias abiertas · pendientes cursos, exámenes, vídeos y bolsa de empleo |
| Territorios | API antigua | ✅ |
| Clubes | API antigua | ✅ Lectura · `Club_Modificar` con las escrituras |
| Rankings | API antigua | ✅ Lectura · normativa y estadísticas de la web, pendientes |
| Competición | API antigua + web | ✅ API antigua (las 14 operaciones de lectura) · web: **calendario hecho** (`/api/v1/competicion/calendario`), **inscritos y cuadros hechos** (`/api/v1/competicion/torneos/{id}/inscritos` y `…/cuadros`); pendientes campeonatos y marcadores ([competicion.md](docs/web-antigua/competicion.md)) · escrituras con el login |
| Licencias | API antigua + web | **Lectura hecha** (7 operaciones) · altas y renovaciones con las escrituras |
| Contenidos | Web (noticias, documentos, multimedia, banners, portada…) + `Documentos` de la API antigua | ✅ **Hecho** (4 lotes): portada, documentos por categoría, circulares, noticias, galerías, micrositios y fachada `Documentos` ([contenidos.md](docs/web-antigua/contenidos.md)) |
| Federación | Web (ficha y estadísticas de cada federación, órganos de gobierno, equipo, transparencia, Asamblea) · el listado ya está en Territorios | **Ficha y estadísticas hechas** (`/api/v1/federacion/federaciones/{id}` y `…/estadisticas`) · las páginas de HTML fijo se quedan en el front · Asamblea, censo electoral y contacto con el login y las escrituras ([federacion.md](docs/web-antigua/federacion.md)) |
| Asistente | Chat FEPi (`web-fep-002`; no existe en el ASP) | **Hecho** con documentos y rankings (`POST /api/v1/asistente/chat`, mismo contrato que web-fep-002) · búsqueda por nombre y estadísticas de jugador en otro lote ([asistente.md](docs/web-antigua/asistente.md)) |
| Ligas | API antigua | **Lectura hecha** (13 operaciones; `Ligas_ControlAcceso` no se reproduce) · `DatosNuevoJugador`, actas y equipos con las escrituras |

## Migración desde la API antigua (en producción)

La fuente de verdad es la API antigua en ASP (`/API/Produccion/<Operacion>`, 78 rutas en el `web.config` de la web
actual). Por cada grupo: análisis del comportamiento real en `docs/api-antigua/`, endpoint nuevo y ruta en la
**fachada Legacy** que responde igual que hoy. `web-fep-002` solo es referencia secundaria.

| Grupo | Operaciones antiguas | Endpoints nuevos | Fachada Legacy | Estado |
|---|---|---|---|---|
| Territorios | `provincias`, `comunidades`, `paises`, `federaciones`, `Historico` | `/api/v1/territorios/{paises,comunidades,provincias}`, `/api/v1/federacion/federaciones` | Las 5 | ✅ |
| Clubes | `Clubes_Fed`, `Clubes_Cercanos`, `Clubes_Localidades`, `Clubes_Listado`, `Datos_Club` | `/api/v1/clubes`, `/clubes/cercanos`, `/clubes/localidades`, `/clubes/{id}` | Las 5 | ✅ (`Club_Modificar`, con las escrituras) |
| Rankings | `RankingFed`, `CategoriasRanking`, `RankingFinal`, `RankingTorneo`, `RankingHistorial`, `Ranking_FEP`, `FCP_Rnk_FEP` | `/api/v1/competicion/rankings/tipos`, `/{federacion}/{tipo}`, `…/torneos/{idTorneo}`, `…/jugadores/{licencia}`, `/jugadores/{licencia}` | Las 7 | ✅ (DNI de `RankingFinal`: decisión pendiente) |
| Competición (torneos) | `Calendario`, `Listado_Torneos`, `Datos_Torneo`, `Categorias_Torneo`, `Cat_Visibles`, `TorneosFinalizadosJugador`, `CampeonatosJugador` | `/api/v1/competicion/torneos`, `/torneos/{id}` | Las 7 | ✅ (móvil de jueces y código de inscripción: decisión pendiente; `/torneos/{id}` corregido el 04/12/2026: daba 500 por ordenar por columnas `Id` que la BD real no tiene) |
| Competición (inscritos) | `Inscritos`, `Listado_Insc`, `Listado_Eliminados`, `Coach_Autorizados` | `/api/v1/competicion/torneos/{id}/inscritos` (pública, sin datos personales); el resto, en `/gestion` | Las 4 | ✅ (datos personales de `Listado_Insc`: decisión pendiente) |
| Competición (cuadros) | `Cuadro`, `Enfrentamientos`, `ProximosPartidos` | `/api/v1/competicion/torneos/{id}/cuadros` (todos los cuadros visibles con horarios y resultados); `ProximosPartidos`, en `/me` | Las 3 | ✅ |
| Licencias (lectura) | `Datos_Ficha`, `Info_Jugador`, `Jugadores`, `Precios_Licencias`, `Tarifas`, `API_NumFEP_Cat`, `usuarioRegistrado` | — | 7 de 7 | Hecho ([licencias.md](docs/api-antigua/licencias.md); `Datos_Ficha` sin escribir ni llamar a Sunpad, `Jugadores` sin inyección, por decisión) |
| Contenidos (API antigua) | `Documentos` | `/api/v1/contenidos/…` (portada, noticias destacadas, banners, avisos, patrocinadores, fotos, menú, redes) | 1 de 1 | Hecho ([contenidos.md](docs/web-antigua/contenidos.md)) |
| Ligas (lectura) | `Ligas_Listado`, `Ligas_Info`, `Ligas_Categorias`, `Ligas_Clasificacion`, `Ligas_DatosEquipo`, `Ligas_DetalleEquipo`, `Ligas_Documentos`, `Equipos_Listado`, `Ligas_Calendario`, `Ligas_DetalleEliminatoria`, `Ligas_EquiposEliminatoria`, `Ligas_ActaEliminatoria`, `Ligas_AccesoActa` | — (con la web) | 13 de 13 | Hecho ([ligas.md](docs/api-antigua/ligas.md); `Ligas_DatosEquipo` mantiene la clave del equipo por decisión; `Ligas_ControlAcceso`: no se reproduce) |
| Escrituras | Licencias, inscripciones, actas, arbitraje, login y registro | — | — | Tras el login (paso 15) |

**Conexión de la web nueva** (`padelfederacion-web`, ASP.NET Core, paso 13): la web llama a la API desde su servidor.
Ya están conectadas las noticias y las federaciones. Qué endpoint alimenta cada bloque, qué falta en la API y las
decisiones pendientes, en [`docs/web-nueva.md`](docs/web-nueva.md).

**Cómo se pasa a producción** (sin corte y operación a operación): ver [`docs/migracion-produccion.md`](docs/migracion-produccion.md).
Antes de desviar un grupo, `tools/comparar-api.ps1` compara las respuestas de la API antigua y de la fachada en
preproducción (credenciales en las variables de entorno `FEP_ORG_ID`/`FEP_SECRET_KEY`; peticiones en
`tools/comparar-api.peticiones.txt`).

## Base de datos de pruebas

- `db/esquema/*.sql`: esquema de **pruebas** por módulo, con solo las columnas que usa la API. Es una reconstrucción;
  los tipos marcados «SUPUESTO» se confirmarán con el esquema real (sistemas) y entonces se sustituye.
- `db/datos-prueba/*.sql`: datos **inventados** que cubren los casos raros (ceros a la izquierda, tildes y ñ, `%` en
  nombres, fechas inválidas, registros borrados o de otro año).
- `tests/FEP.Infrastructure.Tests`: levanta un **SQL Server temporal en Docker** (Testcontainers), crea la BD
  `FEP_Pruebas` con intercalación `Modern_Spanish_CI_AS`, carga esquema y datos y ejecuta las consultas reales. Sin
  Docker en el equipo, estos tests salen como **omitidos**; en la CI de GitHub se ejecutan siempre.

## Catálogo de la base de datos actual

`docs/bd/catalogo-tablas.md` (resumen) y `docs/bd/catalogo-tablas.csv` (columnas y ficheros de ejemplo) recogen las
tablas y columnas de la BD FEP que usa hoy la web en ASP clásico, quién las lee y quién las escribe (pública, gestión,
API antigua). Se generan en **solo lectura** a partir del SQL de las páginas, sin ficheros de conexión ni datos:

```powershell
powershell -NoProfile -File tools\inventariar-bd.ps1 -Origen C:\Users\angela\Desktop\mock-web\TICS\WEB -EndpointsMd ..\dev\web-fep-002\docs\api\endpoints.md
```

Es una aproximación (el SQL está concatenado en VBScript): indica qué tablas necesita cada módulo; los tipos exactos
y los nulos hay que confirmarlos con el esquema real.

## Contrato y documentación

- **Contrato:** `docs/api/openapi.json` se regenera al compilar y **se sube con cada cambio**, de modo que en el PR se
  ve exactamente qué cambia en la API.
- **CI:** falla si el contrato subido no coincide con el generado y, en los PR, si el cambio es **incompatible** con
  el contrato de `main` (endpoint o campo borrado o renombrado, parámetro obligatorio nuevo…), comprobado con
  [oasdiff](https://github.com/oasdiff/oasdiff) 1.37.0. Un cambio incompatible va a una versión nueva (`/api/v2`).
- **Documentación navegable:** http://localhost:5125/docs (Scalar). Se publica en desarrollo, o en otros entornos con
  `Documentacion:Publicar=true` (p. ej. preproducción para integradores). Sin publicidad, telemetría ni recursos
  externos.

## Transversales (`src/FEP.Api/Infraestructura`)

| Pieza | Configuración | Comportamiento |
|---|---|---|
| Errores | — | Siempre ProblemDetails con `code` estable (`no-encontrado`, `no-autenticado`, `demasiadas-peticiones`…) y `traceId` |
| CORS | `Cors:OrigenesPermitidos` | Solo esas webs, solo GET/HEAD. Validado al arrancar: `https://dominio`, sin comodines ni barra final (http solo en localhost) |
| Límite de peticiones | `Limites:PeticionesPorMinuto` (600), `Limites:BusquedasSensiblesPorMinuto` (30) | Por IP; `429` con `Retry-After`. `/health` no tiene límite |
| Tamaño de petición | `Limites:TamanoMaximoPeticionBytes` (1 MB) | Kestrel rechaza cuerpos mayores |
| Caché pública | — | Lo público se guarda 5 minutos en el servidor y se marca `Cache-Control: public, max-age=300` |
| Cabeceras de seguridad | — | `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, CSP estricta, sin cabecera `Server` |
| Logs | — | En desarrollo, texto; en el resto de entornos, JSON con hora UTC |

Si la configuración no es válida, **la API no arranca** (mejor fallar al desplegar que funcionar mal).

## Integración continua

- `.github/workflows/ci.yml`: en cada push a `main` y en cada PR a `main`, GitHub Actions restaura,
  compila (advertencias y paquetes vulnerables = error) y ejecuta todos los tests. Guarda los resultados 14 días.
- `.github/dependabot.yml`: cada lunes propone PRs a `main` con versiones nuevas de los paquetes NuGet y de
  las acciones de GitHub.
- Flujo de trabajo: se trabaja directamente en `main`, con las normas de `CLAUDE.md` (revisar GitHub antes de subir y de publicar).

## Tests

```powershell
dotnet test
```

| Grupo | Qué comprueba |
|---|---|
| `FEP.Application.Tests/Arquitectura` | Contracts no depende de nadie; Application solo de Contracts y nunca de SQL, Dapper, ASP.NET ni capas superiores |
| `FEP.Api.Tests/Arquitectura` | Todo controlador hereda de una superficie, su ruta empieza por el prefijo correcto y un controlador público no usa prefijos reservados |
| `FEP.Api.Tests/Seguridad` | Sin sesión, lo público responde y `/me`, gestión, integradores y Legacy responden **401** |
| `FEP.Api.Tests/Infraestructura` | Salud (`live` 200, `ready` 503 sin BD), errores en ProblemDetails y reloj de Madrid (invierno, verano y cambio de día) |

`FabricaApi` arranca la API en memoria en el entorno `Testing` (sin user-secrets) y con la cadena de conexión
forzada a vacía: **los tests nunca pueden tocar una base de datos real**.

## Superficies

Cada controlador hereda de la base de su superficie, que fija la autorización, y compone su ruta con `RutasApi`.

| Carpeta (`src/FEP.Api/Controllers`) | Prefijo | Quién | Autorización |
|---|---|---|---|
| `Publico/` | `/api/v1` | Web y app sin sesión | Anónima |
| `Me/` | `/api/v1/me` | Jugador, técnico, árbitro o club | `usuario-fep`; la persona sale del token |
| `Gestion/` | `/api/v1/gestion` | Personal FEP y federaciones | `gestion` (2FA) + permiso de cada acción |
| `Partners/` | `/api/partners/v1` | Integradores | `partner` (client credentials + federación) |
| `Webhooks/` | `/api/v1/webhooks` | Redsys y otros terceros | Verificación propia (firma) |
| `Legacy/` | `/API/Produccion` | Integradores antiguos (temporal) | `legacy` (Org_id/Secret_Key) |

Seguridad en `src/FEP.Api/Seguridad`: roles (`jugador`, `tecnico`, `arbitro`, `club`, `federacion-autonomica`,
`personal-fep`, `admin-fep`), 17 permisos de gestión, políticas y el usuario actual centrado en la persona. Hasta
que exista FEP.Identity, un esquema provisional hace que todo lo protegido responda **401**, salvo lo que abren los
tokens provisionales de Mi Portal, Mi Club y la gestión (ver «Ejecutar la API»).

## Ejecutar la API

```powershell
dotnet run --project src/FEP.Api --launch-profile http
```

| URL | Qué devuelve |
|---|---|
| http://localhost:5125/health/live | `200 Healthy`: el proceso responde |
| http://localhost:5125/health/ready | `200` si la BD es accesible; `503` si no lo es o no hay cadena configurada |
| http://localhost:5125/openapi/v1.json | Documento OpenAPI (solo en desarrollo) |
| Cualquier error | `application/problem+json` (ProblemDetails), sin detalles internos |

### Cadena de conexión (solo contra una BD de pruebas)

Nunca en `appsettings*.json`. En desarrollo:

```powershell
dotnet user-secrets --project src/FEP.Api set "ConnectionStrings:FEP" "Server=localhost;Database=FEP_Dev;Integrated Security=True;TrustServerCertificate=True"
```

En servidor, la variable de entorno `ConnectionStrings__FEP` (o Key Vault). La clave de Anthropic del asistente, igual:
`Asistente:ApiKey` en user-secrets y `Asistente__ApiKey` en servidor (ver [asistente.md](docs/web-antigua/asistente.md)).

**Mi Portal** (`POST api/v1/sesion` y `api/v1/me/*`): la API firma la sesión del federado (licencia + clave personal) con
`SesionPortal:Clave`, una cadena aleatoria de 32 caracteres o más: `SesionPortal__Clave` en servidor. Sin ella el acceso
responde 503 y `/me` 401. Cambiarla cierra todas las sesiones abiertas (duran 60 minutos, `SesionPortal:Minutos`). Es
provisional hasta FEP.Identity: el token solo vale para `/me` (no lleva `amr` ni `client_id`, así que no abre gestión
ni socios). Los cambios de la ficha se apuntan en `SFEP_HistorialCambios` con `ModQuien = 48`, como en la web antigua.

**Mi Club** (`POST api/v1/sesion-club` y `api/v1/me/club/*`): el club entra con su código (`SFEP_Clubes.IdClub`, con o
sin ceros delante) y su `ClaveMod`, la misma del censo y la asamblea; 5 fallos seguidos bloquean ese club 1 hora (sus claves antiguas son débiles). Usa la
misma `SesionPortal:Clave`, pero su token (`sub = club:<IdClub>`, rol `club`) solo abre `/me/club` (política
`club-sesion`) y el del federado solo abre `/me` (política `federado`). Edita los datos del club salvo banco, fiscales,
provincia, baja, renovación y asamblea; cada cambio va a `SFEP_Clubes_HistorialCambios`.

**IP del visitante**: la web y FEP.Gestion llaman a la API desde su servidor y mandan la IP del visitante en
`X-Forwarded-For`. La API solo la cree si la petición viene del propio equipo o de una IP de `Proxies:Conocidos`
(`Proxies__Conocidos__0` en servidor), y solo el último salto; si no, cuenta la IP de la conexión. Sin poner ahí la IP de
los servidores de la web y de FEP.Gestion, todos sus visitantes comparten un único límite por minuto.

**Gestión** (`POST api/v1/sesion-gestion`, `POST api/v1/sesion-gestion/codigo` y `api/v1/gestion/*`), para
FEP.Gestion (padelfederacion-web), provisional hasta FEP.Identity: usuario y clave del SFEP (`SFEP_Usuarios`, activo y
no borrado) y un código de 6 cifras que se manda a su correo (dura 10 minutos; 5 códigos malos anulan el reto y 5 claves
malas bloquean al usuario 30 minutos). Hace falta el correo configurado (`Correo:*`); sin él responde 503. El token
(`sub = usuario:<IdUsuario>`, rol `personal-fep` si la federación es 0 y `federacion-autonomica` si no, `amr = mfa`,
un `permiso` por módulo) dura `SesionPortal:MinutosGestion` (480) y solo lleva permisos de módulos ya migrados:
`SFEP_Usuarios_Permisos` 7-1 → `portal`. El servidor de FEP.Gestion lo guarda; el navegador nunca lo ve.

**Noticias** (`api/v1/gestion/noticias`, permiso `portal`): lo mismo que `gestion/noticias` del SFEP. La web sale de
la federación del usuario (0 → `FEP`, 13 → `CAN`, 8 → `GAL`; otra, 403). Escribe en `SFEP_Noticias`,
`SFEP_Noticias_Archivos` y `SFEP_Noticias_Hastag` con las mismas columnas que el SFEP (borrado lógico, `QuienMod`,
`FechaMod`); el cuerpo no admite scripts, eventos, `javascript:` ni más iframes que YouTube sin cookies. Las fotos (JPG
o PNG) y documentos (PDF y Office) se comprueban por su contenido, se renombran y van a `GestionNoticias:CarpetaArchivos`
(la carpeta `refs/Noticias` de la web actual; sin ella, subir responde 503). El banner de la web nueva (solo FEP) se
guarda en `GestionNoticias:ArchivoBanner` (JSON). `GestionNoticias:Fija` es la noticia fija de la posición 1.


## Proyectos

```
FEP.Api ──┐
          ├──► FEP.Application ──► FEP.Contracts
FEP.Jobs ─┤          ▲
          └──► FEP.Infrastructure

FEP.Identity  (independiente: emite los tokens que valida FEP.Api)
```

| Proyecto | Qué contiene | Regla |
|---|---|---|
| `src/FEP.Contracts` | DTOs: el contrato público de la API | No depende de nadie |
| `src/FEP.Application` | Casos de uso y reglas de negocio | Solo depende de Contracts; sin SQL ni HTTP |
| `src/FEP.Infrastructure` | Repositorios Dapper y servicios externos | Implementa las interfaces de Application |
| `src/FEP.Api` | Controladores, seguridad, OpenAPI | Sin SQL ni reglas de negocio |
| `src/FEP.Jobs` | Tareas programadas | Llama a casos de uso |
| `src/FEP.Identity` | Servidor de identidad (OpenID Connect) | Se despliega aparte |
| `tests/FEP.Application.Tests` | Tests unitarios | Sin BD |
| `tests/FEP.Api.Tests` | Tests de integración y de arquitectura | Nunca la BD real |

```powershell
dotnet build
dotnet test
```

## Reglas de compilación

- `Directory.Build.props`: se aplica a todos los proyectos. .NET 10, tipos que admiten null explícitos, **advertencias
  como errores**, analizadores de código, estilo de `.editorconfig` comprobado al compilar y **auditoría de paquetes
  vulnerables**.
- `Directory.Packages.props`: versiones de NuGet centralizadas. Los `.csproj` declaran el paquete sin versión.
