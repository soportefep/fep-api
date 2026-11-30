# API antigua · Rankings

Análisis del comportamiento **real en producción** (código ASP de `TICS\WEB\API\Produccion`, solo lectura, 30/11/2026).
Todas son de lectura (aunque `RankingHistorial` escribe en una tabla auxiliar para calcular, ver abajo).

| Ruta | Fichero | Para qué |
|---|---|---|
| `/API/Produccion/RankingFed` | `RankingFed.asp` | Rankings (tipos) de una federación |
| `/API/Produccion/CategoriasRanking` | `CategoriasRanking.asp` | Rankings en los que aparece un jugador |
| `/API/Produccion/RankingFinal` | `RankingFinal.asp` | Clasificación de un ranking |
| `/API/Produccion/RankingTorneo` | `RankingTorneo.asp` | Puntos que dio un torneo en un ranking |
| `/API/Produccion/RankingHistorial` | `RankingHistorial.asp` | Torneos de un jugador en un ranking y cuáles suman |
| `/API/Produccion/Ranking_FEP` | `Ranking_FEP.asp` | Clasificación de un ranking de la FEP (federación 0) |
| `/API/Produccion/FCP_Rnk_FEP` | `FCP_RnkUnico.asp` | Ranking único FEP por categoría de edad, con sus torneos (para la FCP) |

Comunes: parámetros por `request()` (query o formulario); `Org_id`/`Secret_Key` contra `SFEP_Federaciones`; SQL
concatenado **sin comillas** en los números (si llega texto, error 500); JSON escrito a mano; HTTP 200 en los casos
controlados. Ninguna filtra por la federación de las credenciales: cualquier integrador ve los rankings de todas.

## Tablas

| Tabla | Qué es |
|---|---|
| `SFEP_Ranking_Tipos` | Cada ranking: `TipoRanking` + `IdFederacion` (clave), `Ranking` (nombre), `Modalidad`, `Genero`, `Categoria`, `Visible`, `Borrado`, `SumaDeRankings`, `FechaAct` |
| `SFEP_RankingFinal` | Clasificación calculada: `IdFederacion`, `TipoRanking`, `NumLicencia`, `IdFicha`, `Posicion`, `Nombre`, `Apellido1`, `Apellido2`, `TorneosJugador`, `PuntosTotal`, `Torneos` (torneos del average), `Puntos` (puntos del average) |
| `SFEP_RankingTorneos` | Puntos de cada jugador en cada torneo: `IdPrueba`, `Federacion`, `Ranking`, `IdJugador` (licencia), `Ronda`, `Extra`, `Puntos`, `Obs`, `EstaSumando` |
| `SFEP_Torneos_Rankings` | Qué torneos puntúan en qué ranking (`IdPrueba`, `Ranking`, `SumaRanking`) |
| `SFEP_Torneos`, `SFEP_Fichas`, `SFEP_Licencia`, `SFEP_Clubes`, `JugadorUltimoAno` (vista: último año con licencia de cada jugador) | Datos del torneo, del jugador y de su club |
| `SFEP_Aux_RankingsListados` | Tabla auxiliar que **escribe** `RankingHistorial` en cada consulta |

## La función `limpiar()`: variantes de este grupo

| Variante | Ficheros | Diferencia con la A |
|---|---|---|
| A | `RankingFed`, `CategoriasRanking`, `RankingTorneo`, `RankingHistorial`, `Ranking_FEP` | — |
| A | `FCP_RnkUnico` | `LTRIM` antes que `RTRIM` (mismo resultado) |
| **E** | `RankingFinal` | **No** quita `CHR` |

## `RankingFed` — rankings de una federación
- Parámetros: `federacion` (obligatorio), `provincia` (se lee y no se usa).
- Comprobación: **primero** `federacion` vacío → llama a `fallo("002")`, que **no existe** en el fichero → **error 500**.
  Después las credenciales → `001`.
- SQL: `SFEP_Ranking_Tipos` de la federación con `Visible='S'`, `Borrado='N'`, `SumaDeRankings='N'`, ordenados por
  `Modalidad, Categoria, TipoRanking`.
- Respuesta 100: `{"result":"100","Rankings":[{"IdRanking":n,"Modalidad","Genero","Categoria","Descripcion"}]}` —
  `IdRanking` número; textos con `RTRIM` salvo `Genero` (tal cual); sin `limpiar`. Sin filas: 100 con lista vacía.
- Error: `{"result":"001", "Rankings": []}`.

## `CategoriasRanking` — rankings de un jugador
- Parámetro: `licjugador`. Orden: credenciales (`001`) y después `licjugador` vacío (`002`).
- SQL: `SFEP_RankingFinal` del jugador unido a `SFEP_Ranking_Tipos` (mismos filtros que `RankingFed`), por `TipoRanking`.
  Un jugador puede salir varias veces con el mismo `TipoRanking` si está en rankings de varias federaciones.
- Respuesta 100: `{"result":"100","CategoriasRanking":[{"NumRanking":n,"IdFederacion":n,"Modalidad","Categoria","NombreRanking"}]}`
  (textos con `RTRIM`).

## `RankingFinal` — clasificación
- Parámetros: `NumRanking`, `Federacion` (obligatorios) y `provincia` (opcional; vacío = 0).
- Orden: credenciales (`001`), `NumRanking` vacío (`002`), `Federacion` vacío (`002`).
- SQL: `SFEP_RankingFinal` con `PuntosTotal > 0`, unido a `JugadorUltimoAno` → `SFEP_Licencia` (licencia del último
  año) → `SFEP_Clubes` (LEFT, para la provincia del club) y a `SFEP_Fichas`, ordenado por `Posicion`.
- **Caso especial** federación 13 (Madrid): el ranking 125 junta los tipos 114, 116, 118, 120, 122 y 124, y el 126 junta
  115, 117, 119 y 121 (un mismo jugador puede salir varias veces).
- Con `provincia > 0`: filtra por la provincia **del club** de la licencia, salvo la federación 6 (Canarias), que usa la
  provincia **de la ficha**. Y **recalcula la posición**: cuenta filas y solo cambia la posición cuando cambian los
  puntos del average (`CLng(Puntos)`, redondeados), así que los empates comparten posición.
- Respuesta 100: `{"result":"100","RankingFinal":[{"Posicion":n,"dni":"…","Jugador":"…","TotalTorneos":n,"TotalPuntos":n,
  "TorneosAverage":n,"PuntosAverage":n}]}` — `Jugador` y `dni` pasados por `limpiar` (variante E); `dni` NULL → `""`.
- ⚠️ **Publica el DNI de todos los jugadores del ranking** a cualquier integrador con credenciales.

## `RankingTorneo` — puntos de un torneo
- Parámetros: `NumRanking`, `Federacion`, `idtorneo`. Orden: credenciales, `NumRanking` vacío (`002`), `Federacion`
  vacío (`002`). **`idtorneo` no se comprueba**: vacío → error 500.
- SQL: `SFEP_RankingTorneos` del torneo, federación y ranking, unido a `SFEP_Fichas`, por `Puntos DESC`.
- Respuesta 100: `{"result":"100","RankingTorneo":[{"Licencia":n,"Jugador","Ronda","Puntos":n,"Extra","Obs"}]}` —
  `Licencia` y `Jugador` con `limpiar` (A); el resto con `RTRIM`.

## `RankingHistorial` — torneos de un jugador en un ranking
- Parámetros: `licjugador`, `NumRanking`. Los estados son **textos**, no códigos: credenciales →
  `"Error de autentificación"`; `licjugador` vacío → `"Introduce una licencia de jugador/a"`; `NumRanking` vacío →
  `"Introduce un número de ranking"`; correcto → `"OK"`.
- Cálculo (con `INSERT`/`UPDATE`/`DELETE` sobre `SFEP_Aux_RankingsListados` en **cada consulta**):
  1. Federación = la de la licencia de jugador (`Tipo='J'`) del **año más reciente**. Si no hay licencia: error 500.
  2. Filas = todos los `SFEP_RankingTorneos` del jugador en ese ranking y esa federación, con año, nombre y fecha de
     fin del torneo.
  3. «Cuentan» los torneos que están en `SFEP_Torneos_Rankings` para ese ranking con `SumaRanking` no nulo.
  4. N = `SFEP_RankingFinal.Torneos` del jugador (0 si no está). De los que cuentan, los N con más puntos (a igualdad,
     el más reciente) llevan `Ranking = "S"`; el resto `"N"`.
- Respuesta: `{"result":"OK","RankingHistorial":[{"Año":n,"Mes":"Ene…Dic","Torneo","Avance","Extra","Puntos":n,"Obs",
  "Ranking":"S|N"}]}` por fecha de fin descendente. Con fecha nula, `Mes` repite el del torneo anterior.
- ⚠️ Escribir en cada lectura hace que dos consultas a la vez del mismo jugador puedan pisarse.

## `Ranking_FEP` — clasificación de un ranking de la FEP
- Parámetros: `ranking`. Usa `resultado` (no `result`) y `data` en los errores.
- Orden: `Org_id` vacío → `001` (la segunda comprobación, que pretendía devolver `002`, vuelve a mirar `Org_id` y nunca
  se cumple); `ranking` vacío → `003`; credenciales → `001`.
- SQL: `SFEP_RankingFinal` unido a `SFEP_Ranking_Tipos` con `IdFederacion = 0` (sin filtros de visible ni borrado), por
  `Posicion`.
- Respuesta 100: `{"resultado":"100","id_ranking":"…","ranking":"…","fecha_rankeo":"…","deportistas":[{"num_licencia",
  "nombre","apellido1","apellido2","Posicion","Total_Torneos","Total_Puntos","Average_Torneos","Average_Puntos"}]}` —
  **todo texto**, sin `RTRIM` ni `limpiar`; `fecha_rankeo` con el formato de fecha del servidor.
- Sin filas: pretende devolver `005`, pero lee el nombre del ranking sin filas → **error 500**.

## `FCP_Rnk_FEP` (`FCP_RnkUnico.asp`) — ranking único por categoría
- Parámetros: `genero` (`M` = masculino; cualquier otro, femenino) y `cat` (`ABSOLUTO`, `BENJAMIN`, `ALEVIN`,
  `INFANTIL`, `CADETE`, `JUNIOR`), que dan el `TipoRanking` de la federación 0: 10000/10001, 8000/8001, 7000/7001,
  6000/6001, 5000/5001, 4000/4001.
- Orden: `genero` vacío → `"Selecciona el género"`; `cat` vacío → llama a `cat(…)`, que es una variable → **error 500**;
  después las credenciales → `"Fallo de autentificación"`. Categoría desconocida → SQL roto → **error 500**.
- SQL: `SFEP_RankingFinal` (federación 0, `Puntos > 0`) unido a `SFEP_Fichas` **por `IdFicha`**, por `Posicion`; y,
  **por cada jugador** (una consulta por jugador), sus torneos con `EstaSumando='S'` por fecha de fin descendente.
- Respuesta correcta: **un array** (no un objeto): `[{"Posicion":n,"NumlicenciaFEP":n,"NumlicenciaCAT":n,"Jugador":"…",
  "TorneosJugados":n,"PuntosTotales":n,"TorneosAverage":n,"PuntosFEP":n,"Torneos":[{"Torneo","FechaFin","Puntos":n,
  "Obs"}]}]` — `NumlicenciaCAT` = `NumTerritorial` o 0; puntos con `FormatNumber(x, 0)`; `FechaFin` fecha corta;
  `Torneo` con `limpiar` (A); `Jugador` y `Obs` sin escapar.
- Sin filas: `{"result":"Ranking no generado", "RnkUnico": []}`.

## Decisiones

| Tema | Decisión |
|---|---|
| Cara nueva | Bajo `/api/v1/competicion/rankings` (la ruta que ya publicaba la web nueva; los segmentos numéricos no chocan con sus claves de texto): `/tipos?federacion=` (rankings visibles), `/{federacion}/{tipo}` (clasificación paginada, con `provincia` opcional y los rankings agrupados de Madrid), `/{federacion}/{tipo}/torneos/{idTorneo}`, `/{federacion}/{tipo}/jugadores/{licencia}` (historial) y `/jugadores/{licencia}` (rankings del jugador). Datos sin alterar, números como números y **nunca el DNI** |
| Fachada | Las 7 rutas con la misma forma, los mismos datos (con su variante de `limpiar`), los mismos estados y el mismo orden de comprobación. Incluye el `dni` de `RankingFinal`, como hoy: **decisión pendiente** (ver abajo) |
| Diferencias deliberadas en la fachada | Donde hoy hay un error 500 se responde el estado que el ASP pretendía (`002` en `RankingFed`/`RankingTorneo`, `005` en `Ranking_FEP`, `"Selecciona la categoría"` en `FCP_Rnk_FEP`; `OK` con lista vacía en `RankingHistorial` si el jugador no tiene licencia) o un 400 si un número llega como texto o la categoría no existe. `RankingHistorial` **calcula en memoria** sin escribir en la BD. `FCP_Rnk_FEP` hace 2 consultas en vez de una por jugador. Textos siempre con JSON válido (escapados); un número NULL sale como `null` (hoy, JSON roto) |
| Pendiente de verificar | El formato regional del servidor (fecha de `fecha_rankeo`/`FechaFin`, separador de miles de `FormatNumber`, decimales de `Puntos`) se supone **español** (`dd/MM/yyyy`, sin separador de miles en los números JSON). La comparación en sombra (`tools/comparar-api.ps1`) lo confirmará antes de desviar nada |
| Decisión pendiente | ¿Se sigue enviando el **DNI** en `RankingFinal`? Es un dato personal que hoy recibe cualquier integrador. Quitarlo puede romper a quien lo use para identificar jugadores |
