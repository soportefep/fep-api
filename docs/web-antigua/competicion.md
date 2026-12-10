# Web antigua · Competición (calendarios, campeonatos, inscritos, cuadros y marcadores)

> **Estado (30/11/2026)**: lote 1 (calendario) hecho.
>
> | Lote | Páginas | Estado |
> |---|---|---|
> | 1. Calendario | `Calendario.asp` (y sus copias) | ✅ `GET /api/v1/competicion/calendario`, `/calendario/anios`, `/calendario/categorias` |
> | 2. Campeonatos e inscritos públicos | `Campeonatos`, `Torneos_Previo`, `Camp_Parejas*`, `Camp_Silla`, `Camp_Liga`, `Camp_Equipos`, `Empr_Equipos`, `Camp_Clasificatorio`, `Camp_*_Inscritos`, `Camp_Equipos_Modificar/Clubes/AltaClub*/InscPrevia` | Pendiente (hay que decidir qué datos personales se publican, sección 4) |
> | 3. Cuadros y resultados | `Cuadro*`, `CuadroEquipos*`, `CuadroPrevia*`, lectura de `Equipos-Alineaciones-*` | Pendiente (un endpoint parametrizado sustituye a ~25 páginas) |
> | 4. Marcador en directo | `Arbitraje*` (marcadores para el streaming) | Pendiente |
> | Formularios, pagos y licitaciones | inscripciones de parejas y equipos, firmas y certificados, TPV, `Organizacion_P0`–`P5`, `Sortear_Inscritos` | Con las escrituras (tras el login) |
>
> **Ya migrado de la API antigua** (no se repite aquí): listado y ficha de torneos (`/api/v1/competicion/torneos`),
> inscritos, cuadros y próximos partidos en la fachada Legacy (docs/api-antigua/competicion*.md).

## 1. Inventario

Unas 200 páginas. Clasificación (lectura de solo los ficheros; las comunes —noticias destacadas, menú, barra lateral—
no se cuentan):

| Familia | Páginas | Qué hace | Escribe | Login |
|---|---|---|---|---|
| Calendario | `Calendario` (~30 enlaces); copias huérfanas `Calendario2`, `CalendarioFEP` (lee `SFEP_Calendario_Documentos`), `CalendarioFT`, `Calendario_Menores_FFAA`, `Calendario_Veteranos_FFAA` | Calendario anual por federación | No | No |
| Licitación de torneos | `Organizacion_Torneos(_Especial)`, `Licitacion_Especial_Torneos` (huérfana) | Lista de pruebas licitables (año 2027 escrito en el código) + formulario | Sí (`Organizacion_P*`) | No |
| Campeonatos | `Campeonatos` (81 enlaces), `Torneos_Previo` (redirige según el tipo), `Camp_Parejas(_Copa/_Inclusivo/_Menores/_Veteranos)`, `Camp_Silla`, `Camp_Liga`, `Camp_Equipos`, `Empr_Equipos`, `Camp_Clasificatorio` | Página de cada torneo: información, adjuntos, noticias, enlaces a cuadros | No | No |
| Inscritos públicos | `Camp_Parejas_Inscritos` (+ `_Copa`, `_Liga`, `_Veteranos`, `_CoachInscritos`), `Camp_Equipos_Modificar` (pese al nombre, listado), `_Clubes`, `_AltaClubAA/AC`, `_InscPrevia` | Listados de parejas, equipos, entrenadores y jueces | No | No |
| Datos de equipos | `Camp_Equipos_Integrantes`, `_Resumen`, `_Inscritos_Excell` | Integrantes con **fecha de nacimiento**; resumen con **teléfonos y email**; Excel con licencia y nacimiento | `Integrantes`: **UPDATE en cada visita** | No |
| Cuadros | `Cuadro2`…`Cuadro128`, `CuadroEquipos*`, `CuadroPrevia*` (se llega por `Previo.asp`) | Cuadro con horarios y resultados | No | No |
| Alineaciones | `Equipos-Alineaciones-*`, `Equipos-Menores-Equipo`, `EquiposAlinMenores` (huérfanas) | Alineaciones y resultados por equipos; con sesión, introducir resultados | Sí (con sesión) | `AccesoEquiposTorneo` |
| Marcadores | `ArbitrajeActivo`, `ArbitrajeCtoFep(Equipos)`, `ArbitrajeFAP`, `ArbitrajeStreaming(FEP)(2)` | Marcador en directo (sets, puntos) para el streaming, por token `Aleatorio` | No | No |
| TV | `TV_*`, `Esp_MundialMenores15` | Vídeos de YouTube de 2015 escritos en el HTML | No | No → obsoletas |
| Formularios y pagos | `Camp_Parejas_intro…`, `Camp_Equipos_Nuevo…`, `_Firmar*`, `_Certificado*`, `Empr_*_Intro…`, `*_TPV*`, `Organizacion_*`, `Sortear_Inscritos` | Inscripciones, firmas, certificados, pagos con TPV, licitaciones, sorteo | Sí | Varias sesiones y cookies |

Copias u obsoletas: `Calendario2`, `Camp_Parejas2`, `Camp_Equipos_Modificar2`, `_AltaClubAA2`, `_AltaClubAAPrueba`,
`_SeleccionesBueno220425`, `CuadroPrevia256-8ok`, `Empr_Equiposok`, `Empr_Equipos_Jugadores2`,
`Equipos-Alineaciones-Menores2`, `Camp_Liga_TPVCantabria`, `Camp_Equipos_AltaSubir` (se usa `AltaSubir2`), `TV_*`.

## 2. Lote 1: calendario (`Calendario.asp`)

`ano` y `fed` con `limpiar`; `ano` entre comillas y `fed` **sin comillas** en el SQL. Sin `fed` → 0 (FEP). Sin `ano` →
el más reciente con pruebas visibles **de la FEP** (aunque se pida otra federación), o el actual si no hay ninguno.
El selector de federaciones ofrece las 1–21.

- Pruebas: `SFEP_Calendario ⋈ SFEP_Calendario_Categorias`, `Año`, `Federacion`, `Visible='S'`, por `FechaIni`, en 12
  consultas (una por mes de `FechaIni`: las que no tienen fecha de inicio no salen). El contador de la cabecera cuenta
  **también las ocultas**. Columnas: fechas (día y mes abreviado), `Campeonato`, `TextoCategoria`, `Sede`.
- Enlace: si `IdPrueba` = 0, sin enlace; si no, a la página del torneo (`Campeonatos_Previo.asp` con `IdPrueba`) salvo
  que `Link` sea «#».
- Ficheros (`SFEP_Calendario_Archivo`, una fila, solo con `fed`=0): fecha de actualización (`Fecha`, la de subida de
  `Archivo` según `gestion/Configuracion_Calendario_Subir.asp`) y «Descarga del Calendario», que **enlaza
  `ArchivosLicitacion`**, no `Archivo`. Con `HabitaSolicitud='S'`, banner a `Organizacion_Torneos`.

API:

| Endpoint | Qué devuelve |
|---|---|
| `GET /api/v1/competicion/calendario?federacion=0&anio=&categoria=` | `{federacion, anio, documentos, solicitudOrganizacionAbierta, pruebas[]}`; prueba: `id, fechaInicio, fechaFin, campeonato, idCategoria, categoria, sede, idTorneo` |
| `GET /api/v1/competicion/calendario/anios?federacion=0` | Años con pruebas visibles, del más reciente |
| `GET /api/v1/competicion/calendario/categorias` | `{id, nombre (TextoCategoria), clave (Categoria)}` |

Diferencias con la web: parámetros en vez de SQL concatenado; federación fuera de 0–99, año fuera de 1990–2100 o
categoría < 1 → 400; años de **la federación pedida** y, sin año, el más reciente de esa federación; los **tres
ficheros por separado** (`calendarioUrl` con `actualizado`, `licitacionUrl`, `calendarioLicitacionUrl`: el front decide
cuál enseña como descarga); `idTorneo` solo si hay torneo y `Link` no es «#»; filtro por categoría (sustituye a las
copias de menores y veteranos); desempate por id; textos recortados.

## 3. Dudas

1. ¿«Descarga del Calendario» debe ser el calendario (`Archivo`) o la licitación (`ArchivosLicitacion`) como hoy? La
   API da los dos.
2. `CalendarioFEP.asp` (huérfana) lee el calendario de `SFEP_Calendario_Documentos` (por año y tipo). ¿Se usa esa
   tabla en algún sitio? Si no, se queda fuera.

## 4. Seguridad y datos personales (para sistemas y para el lote 2)

- **Inyección SQL sin login**: todos los `Cuadro*`, `CuadroEquipos*` y `CuadroPrevia*` (parámetros sin limpiar),
  `Torneos_Previo`, `Camp_Equipos_Inscritos_Excell`, `Camp_Clasificatorio` (`genero`), `Equipos-Alineaciones-*` y
  `Camp_Equipos_Integrantes` (dentro de un **UPDATE que se ejecuta en cada GET**). `limpiar` no protege los números.
- **Escrituras sin login**: `Sortear_Inscritos.asp?accion=reiniciar|mandar` cambia el sorteo; `Camp_Equipos_Integrantes`
  actualiza `Inscripciones_Equipos` al mirarla.
- **Datos personales públicos**: `Camp_Equipos_Resumen` (email y teléfono del equipo y teléfonos de jugadores, por id
  correlativo), `Camp_Equipos_Integrantes` y `_Inscritos_Excell` (fecha de nacimiento y licencia), marcas de
  aceptación COVID en los listados de inscritos. Propuesta: no pasarlos a la API.
- **XSS reflejado**: `IdTorneo` sin escapar en `Camp_Liga`, `Camp_Silla` y en la redirección de `Previo.asp`.
