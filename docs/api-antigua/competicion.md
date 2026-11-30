# API antigua · Competición: calendario, torneos y torneos de jugador

> **Estado de la migración (30/11/2026)**
>
> | Operación | Estado |
> |---|---|
> | `Calendario`, `Listado_Torneos`, `Categorias_Torneo`, `TorneosFinalizadosJugador` | ✅ Fachada Legacy + cara nueva `GET /api/v1/competicion/torneos` |
> | `Cat_Visibles`, `CampeonatosJugador` | ✅ Fachada Legacy (cara nueva: cuadros con la web, torneos del jugador en `/me`) |
> | `Datos_Torneo` | ✅ Fachada Legacy + cara nueva `GET /api/v1/competicion/torneos/{id}` |
>
> Cuadros, partidos e inscritos (`Cuadro`, `Enfrentamientos`, `ProximosPartidos`, `Inscritos`, `Listado_Insc`,
> `Listado_Eliminados`, `Coach_Autorizados`) están en [competicion-cuadros.md](competicion-cuadros.md).

## Decisiones de lo ya migrado

| Tema | Decisión |
|---|---|
| Fachada | Las 4 rutas con la misma forma, los mismos datos (variante A de `limpiar`; la F —D sin `ª`/`º`— en `Listado_Torneos`), los mismos estados y el mismo orden de comprobación. `Listado_Torneos` usa la federación de las credenciales si no llega `Fed`; `TorneosFinalizadosJugador` sigue **sin filtrar por el jugador**, como hoy |
| Diferencias deliberadas | Un número que llega como texto (o `limit`/`page` ≤ 0) es un 400, no un 500. Las fechas NULL salen como `""` (hoy, 500). En `Categorias_Torneo`, una fecha de nacimiento NULL cuenta como año 0 también con un solo jugador (hoy, 500; con dos ya era 0) → `005`. Una página de `TorneosFinalizadosJugador` fuera de rango devuelve `100` sin torneos (hoy, error de ADO). Textos siempre con JSON válido |
| Cara nueva | `GET /api/v1/competicion/torneos?federacion=&temporada=&modalidad=&tipo=&liga=&pagina=&limite=`. El **calendario** de cada federación ya tiene su cara nueva en la web (`/api/v1/competicion/calendario` y `/calendario/federaciones/{id}` de `web-fep-002`), que se migrará con las páginas de Competición; las **categorías por licencia** solo tendrán cara nueva en `/me` (bloque D), para no publicar el tramo de edad de cualquier licencia |
| `Cat_Visibles` | Misma descripción de cada cuadro (texto fijo por letra y nivel, nombre personalizado o el **heredado** del cuadro anterior, también entre géneros, como hoy) y mismas consolaciones espejo ocultas. Diferencias: sin `id` responde `002` (hoy, 500); una primera línea oculta ya no deja `[,{…}]` (JSON roto); los nombres de cuadro se leen en la misma consulta (hoy, una por cuadro). Variante G de `limpiar` (la D sin `&`) |
| `CampeonatosJugador` | Los 6 bloques en el mismo orden y con los mismos solapes (un torneo puede salir como inscrito y abierto) y `en_juego` sin filtrar por el jugador, como hoy. **Sigue devolviendo el `codigoInscripcion`** (decisión pendiente). Diferencias: sin licencia de jugador con club, `007` (hoy, 500); sin fecha de nacimiento no sale ningún «abierto» (hoy, 500); `Aleatorio` NULL o inscripción ausente → `""` (hoy, 500); todo en una ida a la BD (hoy, una consulta por torneo) |
| `Datos_Torneo` | Misma ficha campo a campo y en el mismo orden: textos con `limpiar` C, `escape` + `limpia2` (que se come los dígitos «09» y «22», como hoy), cuadros con la descripción heredada del anterior y la visibilidad de los flags `Ver…` del desglose, categorías de inscripción con los nombres cruzados (`EdadMaxima` = año mínimo…), `InfoAdicional` oculta a la federación 14 y torneos no visibles incluidos. **Sigue enviando el móvil de los jueces** (decisión pendiente). Diferencias: sin `IdTorneo`, `002` (hoy, 500); sin fila del desglose o sin la columna `Ver…` de un cuadro, el cuadro no se muestra (hoy, 500 de toda la respuesta); fechas, `Sunpad`, textos largos o ids de territorio NULL dan `""`/`null` (hoy, 500); `Sunpad` sin separador de miles (SUPUESTO); unas 6 consultas en total (hoy, ~10 por cuadro) |
| Cara nueva de la ficha | `GET /api/v1/competicion/torneos/{id}`: solo torneos visibles; textos tal cual, fechas ISO, coordenadas, cuotas y Sunpad numéricos, booleanos; categorías con sus requisitos y territorios por nombre; **jueces solo con nombre y función**; documentos con URL. Sin cuadros (irán con los de la web) |
| SUPUESTO | `SFEP_Calendario.Año` y `SFEP_Torneos.Año` numéricos; `FechaNac` como fecha o texto `dd/mm/aaaa` (se lee con `TRY_CONVERT` estilo 103) |

---


| Ruta | Fichero | Para qué | ¿Solo lectura? |
|---|---|---|---|
| `/API/Produccion/Calendario` | `Calendario.asp` | Calendario (`SFEP_Calendario`) de una federación y un año, opcionalmente de una categoría | Sí |
| `/API/Produccion/Listado_Torneos` | `Torneos.asp` | Torneos visibles de una federación y temporada, con filtros de modalidad y tipo (o ligas) | Sí |
| `/API/Produccion/Datos_Torneo` | `Datos_Torneo.asp` | Ficha completa de un torneo: datos, cuadros, categorías de inscripción, jueces, documentos | Sí (pero ~10 consultas por cuadro) |
| `/API/Produccion/Categorias_Torneo` | `Categorias_Torneo.asp` | Categorías de un torneo en las que encajan por edad 1 o 2 jugadores | Sí |
| `/API/Produccion/Cat_Visibles` | `Cat_Visibles.asp` | Cuadros visibles de un torneo (solo categoría `ABSOLUTO`), por género | Sí |
| `/API/Produccion/TorneosFinalizadosJugador` | `TorneosFinalizadosJugador.asp` | Pretende: torneos finalizados de un jugador. Real: **todos** los torneos finalizados de su federación + nacionales, paginados | Sí |
| `/API/Produccion/CampeonatosJugador` | `TorneosJugador.asp` | Torneos de un jugador: inscrito, compitiendo, abiertos a los que puede apuntarse y «en juego» | Sí |

**Ninguna escribe en la BD** (no hay `INSERT`/`UPDATE`/`DELETE` en ninguno de los 7 ficheros).

## Comunes

- Parámetros por `request("…")` (query string o formulario, GET o POST). Todos pasan por la `limpiar()` del fichero.
- Credenciales: `SELECT SFEP_Federaciones.IdFederacion FROM SFEP_Federaciones WHERE Org_id='…' AND Secret_Key='…'`
  (valores tras `limpiar`, es decir, en **mayúsculas**: la comparación depende de que la intercalación sea CI).
- Las cadenas JSON se escriben a mano con `response.write`; **nada se escapa** (salvo los 4 textos largos de
  `Datos_Torneo`). Una `"` o `\` en un nombre de torneo, club, sede… produce **JSON inválido**.
- En VBScript `texto & Null` = `texto`, así que un **texto NULL sale como `""`** y un **número NULL sin comillas deja
  `"campo":,` → JSON roto**. `RTRIM(Null)` = `Null` (sale `""`). `FormatDateTime(Null)`, `FormatNumber(Null)`,
  `Replace(Null…)` y la `limpiar()` sin control de NULL (variantes A, D…) dan **error 500**. Leer un campo de un
  recordset vacío (EOF) también da **500**.
- Números concatenados **sin comillas** en el SQL: si llega texto → error SQL → **500**. Textos entre comillas tras
  `limpiar` (que cambia `'`→`´`, así que no hay inyección por comillas).
- `response.end` corta la ejecución: el primer `fallo`/`final` que se ejecuta es la respuesta.
- HTTP 200 en todos los casos controlados; `Content-Type: application/json`, `charset=utf-8` (`CODEPAGE=65001`,
  ficheros guardados en UTF-8: las `ª`, `í`… salen en UTF-8).
- **SUPUESTO, verificar en sombra**: el texto que hay entre la directiva `<%@ … %>`, el `#INCLUDE` y el `<%`
  (líneas 1-4: saltos de línea CRLF, más lo que emita el include) se envía **antes** del `{`. El cuerpo empezaría
  por `\r\n\r\n…`. Los parsers JSON lo aceptan (es espacio en blanco), pero no es idéntico byte a byte.
- Error 500 a mitad de respuesta: con el buffer de ASP lo ya escrito puede salir delante del error; en todo caso el
  cliente no recibe JSON válido.
- Fechas: `FormatDateTime(x, 2)` (fecha corta) y `FormatDateTime(x, 4)` (hora corta `HH:mm`) **según la
  configuración regional del servidor**; se supone española: `30/11/2026` y `18:30`. `Now()` se concatena en el SQL
  como texto (`'30/11/2026 10:15:00'`): depende también del idioma/`DATEFORMAT` del login de SQL Server.
- **Ninguna filtra por la federación de las credenciales** (solo `Datos_Torneo` la usa, para ocultar `InfoAdicional` a
  la federación 14; y `Listado_Torneos` la toma como valor por defecto de `Fed`).

### Tablas comunes

| Tabla | Qué es | Usada por |
|---|---|---|
| `SFEP_Federaciones` | Federaciones; credenciales `Org_id`/`Secret_Key`; `Comunidad` | todas |
| `SFEP_Torneos` | Torneo: `IdPrueba` (id público), `IdTorneo` + `IdFederacion` (clave interna de cuadros/jugadores), `Año`, `Torneo`, fechas, `Club`, `Provincia`, `Ciudad`, `TipoTorneo` (`PAREJAS`/`EQUIPOS`), `ModalidadTorneo`, `Liga`, `Visible`, `Borrado`, `VerCuadros`… | todas salvo Calendario |
| `SFEP_Clubes` | Club del torneo (`LEFT JOIN` por `SFEP_Torneos.Club = IdClub`) | Torneos, Datos_Torneo, *Jugador |
| `SFEP_Torneos_Desglose` | Categorías de un torneo «normal» (`Tipo`, `Genero`, edades `AnoMin`/`AnoMax`, restricciones, cuota, flags `Ver…`/`Consola…`) | Datos_Torneo, Categorias_Torneo, Cat_Visibles, TorneosJugador |
| `SFEP_Torneos_Ligas` | Categorías de ligas (`IdCat`, `Categoria`, mismas restricciones, `NivelAsociado`) | Datos_Torneo, TorneosJugador |
| `SFEP_Torneos_Cuadros` | Posiciones de los cuadros (`IdTorneo`, `IdFederacion`, `Genero`, `Categoria`, `Nivel`, `Cuadro`, `Pareja`, `Avance`, `Posicion`) | Datos_Torneo, Cat_Visibles |
| `SFEP_Torneos_OrdenCuadros` | Orden de presentación de cada `(Nivel, Cuadro)` (`Id`) | Datos_Torneo, Cat_Visibles |
| `SFEP_Torneos_Cuadros_Nombres` | Nombre personalizado de un cuadro | Datos_Torneo, Cat_Visibles |
| `SFEP_Inscripciones` | Inscripciones de parejas (`IdPrueba`, `Jug1_Licencia`, `Jug2_Licencia`, `Categoria`, `Genero`, `CatLiga`, `Aleatorio`, `Borrado`) | Datos_Torneo, TorneosJugador |
| `SFEP_Fichas` | Personas (`LicenciaJugador`, `LicenciaArbitro`, `NombreCompleto`, `Movil`, `FechaNac`, `Genero`) | Datos_Torneo, Categorias_Torneo, TorneosJugador |
| `SFEP_Licencia` | Licencias por año (`IdLicencia` = nº licencia, `Año`, `Tipo` `J`, `Federacion`, `ClubLicencia`) | *Jugador |
| `SFEP_Comunidades`, `SFEP_Provincias` | Nombres de comunidad/provincia | Datos_Torneo, TorneosJugador |

## La función `limpiar()`: variantes de este grupo

Comparación con `diff` de la función normalizada (espacios iniciales quitados) contra `provincias.asp` (A), y contra
`Club.asp` (D) y `Clubes_Cercanos.asp` (C).

| Fichero | Variante | Diferencia exacta con la A |
|---|---|---|
| `Calendario.asp` | **A** | ninguna (idéntica) |
| `Categorias_Torneo.asp` | **A** | ninguna |
| `TorneosFinalizadosJugador.asp` | **A** | ninguna |
| `TorneosJugador.asp` | **D** (idéntica a `Club.asp`) | quita `rtrim`/`ltrim` (no recorta) |
| `Datos_Torneo.asp` | **C** (idéntica a `Clubes_Cercanos.asp`) | `if isnull(valor) then limpiar=valor` (NULL→NULL); recorta; la línea final `&`→` AND ` se sustituye por `/`→`:` y `\`→`:` |
| `Torneos.asp` | **F** (D + quitar `ª`/`º`) | D (no recorta, final `&`→` AND `) **más** `replace("ª","")` y `replace("º","")` justo después de `Á`→`A` |
| `Cat_Visibles.asp` | **G** (D sin `&`) | no recorta **y** no tiene la línea `&`→` AND ` (el `&` queda tal cual) |

Recordatorio de lo común a todas: `UCASE`; `Á É Í Ó Ú`→`A E I O U`; `'`→`´`; `=`→`.`; `UPDATE`/`INSERT`/`DELETE`/`DROP`→`.`;
`SELECT`/`UNION`/`TOP`/`GROUP `/`IIF`/`CHR`/`ASC(`/`SHELL`/`SUBSTRING`/`%00`→``; `%`→`&#37;`; `>`→`&#62;`; `<`→`&#60;`;
`;`→`,`; las de minúsculas (`CurDir`, `exists`, `script`, `http`, `style`) nunca coinciden. Las que no controlan NULL
(todas menos C) dan **error 500** con NULL (`Replace(Null)`); en este grupo solo importa en `Datos_Torneo`, que es C.

---

## `Calendario` (`Calendario.asp`)

### 1. Parámetros
| Parámetro | Tratamiento |
|---|---|
| `Org_id`, `Secret_Key` | `limpiar` (A) |
| `anyo` | `limpiar`; obligatorio; va **entre comillas** en el SQL |
| `Fed` | `limpiar`; obligatorio; **sin comillas** |
| `cat` | `limpiar`; vacío → `"-"` (= sin filtro). Pasar literalmente `-` también desactiva el filtro |

### 2. Orden de comprobaciones (cada una hace `response.end`)
1. Credenciales → `{"resultado":"001", "data": []}` (`Calendario.asp:16-18`).
2. `anyo` vacío → `002`.
3. `Fed` vacío → `003`.
4. `SELECT IdFederacion FROM SFEP_Federaciones WHERE IdFederacion=<Fed>` vacío → `004`. `Fed` no numérico → **500**
   (`:32`).
5. Consulta → siempre `100` (también sin filas: `"data": []`).

Forma del error (`sub fallo`, `:78-85`): `{"resultado":"<cód>", "data": []}` (espacio antes de `"data"`).

### 3. SQL
```sql
SELECT SFEP_Calendario.FechaIni, SFEP_Calendario.FechaIni, SFEP_Calendario.FechaFin, SFEP_Calendario.Campeonato,
       SFEP_Calendario.Sede, SFEP_Calendario_Categorias.Categoria
FROM SFEP_Calendario INNER JOIN SFEP_Calendario_Categorias
     ON SFEP_Calendario.Categoria = SFEP_Calendario_Categorias.Idcategoria
WHERE SFEP_Calendario.Año='<anyo>' AND SFEP_Calendario.Federacion=<Fed>
  AND SFEP_Calendario.VIsible='S' AND SFEP_Calendario.FechaIni Is Not Null
  [AND SFEP_Calendario_Categorias.Categoria='<cat>']
ORDER BY SFEP_Calendario.FechaIni
```
- `anyo` con comillas: si `Año` es numérico (SUPUESTO) y llega texto no convertible → error de conversión → **500**.
- `cat` llega en **mayúsculas y sin tildes**: con intercalación sensible a acentos, una categoría con tilde (p. ej.
  «Categoría…») **no se encuentra nunca**.
- Una sola consulta, sin N+1. Empates de `FechaIni` sin desempate (orden no determinista).

### 4. Respuesta 100
```json
{"resultado":"100", "data": [{"fechaini":"05/01/2026","fechafin":"07/01/2026","campeonato":"Campeonato X","sede":"Madrid","categoría":"ABSOLUTO"},{…}]}
```
- Claves: `fechaini`, `fechafin`, `campeonato`, `sede`, **`categoría` (con tilde, UTF-8)**. Todo texto.
- `fechaini`/`fechafin`: `FormatDateTime(…,2)` (regional). `FechaFin` NULL → **500** (`:65`).
- `campeonato`, `sede`, `categoría`: valor bruto, **sin `rtrim`** (si la columna es `char(n)` saldrán espacios), sin
  `limpiar`, sin escapar (`"` → JSON roto); NULL → `""`.
- Separador entre elementos `,{`; sin espacios dentro de cada objeto.

### 6. Bugs y riesgos
- `Fed` texto → 500 (`:32`); `FechaFin` NULL → 500 (`:65`); comillas en `Campeonato`/`Sede` → JSON roto (`:66-67`).
- No filtra por la federación de las credenciales: cualquiera ve el calendario de cualquier federación.
- Sin datos personales.

### 7. Esquema de pruebas
| Tabla | Columna | Tipo (SUPUESTO) |
|---|---|---|
| `SFEP_Calendario` | `Año` | int |
| | `Federacion` | int |
| | `Categoria` | int (FK a `Idcategoria`) |
| | `FechaIni`, `FechaFin` | datetime NULL |
| | `Campeonato`, `Sede` | nvarchar NULL |
| | `Visible` | char(1) |
| `SFEP_Calendario_Categorias` | `Idcategoria` | int |
| | `Categoria` | nvarchar |

---

## `Listado_Torneos` (`Torneos.asp`)

### 1. Parámetros
| Parámetro | Tratamiento |
|---|---|
| `Org_id`, `Secret_Key` | `limpiar` (variante F) |
| `temporada` → `anyo` | vacío → `0` (número; luego va **entre comillas**: `Año='0'`) |
| `Fed` | vacío → `IdFederacion` de las credenciales; **sin comillas** |
| `modalidad` | vacío → `"-"` (sin filtro) |
| `tipo` | vacío → `"-"`; **`LIGAS` → `tipo="EQUIPOS"` y `Liga="S"`**; en cualquier otro caso `Liga="N"` |

`limpiar` no recorta aquí: `tipo=" LIGAS"` no se reconoce como `LIGAS`.

### 2. Comprobaciones
1. Credenciales → `{"resultado":"001", "Torneos": []}`.
2. No hay más comprobaciones de parámetros. Sin filas → `{"resultado":"002", "Torneos": []}` (**`002` = «sin
   resultados»**, no «falta parámetro»).
3. Con filas → `100`.
- `Fed` no numérico → **500** (`:46`/`:56`). `temporada` no numérica → conversión de `'…'` a `Año` (int, SUPUESTO) → **500**.

### 3. SQL (una consulta)
```sql
SELECT SFEP_Torneos.IdPrueba, SFEP_Torneos.Torneo, SFEP_Clubes.Club AS Club1, SFEP_Torneos.FechaInicio,
       SFEP_Torneos.FechaFin, SFEP_Torneos.TipoTorneo, SFEP_Torneos.ModalidadTorneo, SFEP_Torneos.TipoTorneo,
       SFEP_Torneos.Ciudad, SFEP_Torneos.FechaInscripcion
FROM SFEP_Torneos LEFT JOIN SFEP_Clubes ON SFEP_Torneos.Club = SFEP_Clubes.IdClub
WHERE SFEP_Torneos.Borrado='N' AND SFEP_Torneos.Visible='S' AND SFEP_Torneos.IdFederacion=<Fed>
  AND SFEP_Torneos.Año='<anyo>' AND SFEP_Torneos.Liga='<S|N>'
  [AND SFEP_Torneos.ModalidadTorneo='<modalidad>'] [AND SFEP_Torneos.TipoTorneo='<tipo>']ORDER BY SFEP_Torneos.FechaInscripcion DESC
```
(sin espacio antes de `ORDER BY`: `'N'ORDER BY` es válido en T-SQL.) `FechaInscripcion` NULL queda al final (DESC).

### 4. Respuesta 100
```json
{"resultado":"100", "Torneos": [{"idprueba":1234,"torneo":"TORNEO X","fechainicio":"05/12/2026","fechafin":"07/12/2026","fechainscripcion":"01/12/2026 23:59","club":"Club Y","ciudad":"Madrid","modalidad":"PADEL","tipotorneo":"PAREJAS"}]}
```
- `idprueba` número; el resto texto.
- `torneo`, `club` (`Club1`), `ciudad`, `modalidad`, `tipotorneo`: `RTRIM`, sin `limpiar`, sin escapar. Club NULL
  (sin club) → `""`.
- `fechainicio`, `fechafin`: `FormatDateTime(…,2)`; `fechainscripcion`: `FormatDateTime(…,2) & " " & FormatDateTime(…,4)`.
  **Cualquiera NULL → 500** (`:81`, `:84`, `:85`).

### 6. Bugs y riesgos
- 500: `Fed`/`temporada` texto; `FechaInscripcion`, `FechaInicio` o `FechaFin` NULL en cualquier torneo listado.
- JSON roto: `"` en `Torneo`, `Club`, `Ciudad`.
- `Fed` permite consultar cualquier federación con credenciales de otra.
- Sin datos personales.

### 7. Esquema de pruebas
`SFEP_Torneos`: `IdPrueba` int, `Torneo` nvarchar, `Club` int NULL, `FechaInicio`/`FechaFin`/`FechaInscripcion`
datetime NULL, `TipoTorneo` nvarchar/char, `ModalidadTorneo` nvarchar, `Ciudad` nvarchar NULL, `Borrado` char(1),
`Visible` char(1), `IdFederacion` int, `Año` int, `Liga` char(1). `SFEP_Clubes`: `IdClub` int, `Club` nvarchar.
(todo SUPUESTO)

---

## `Datos_Torneo` (`Datos_Torneo.asp`)

### 1. Parámetros
| Parámetro | Tratamiento |
|---|---|
| `Org_id`, `Secret_Key` | `limpiar` (C) |
| `IdTorneo` → `Id` | `limpiar` (C: recorta); vacío → `estado="002"`… que se pisa después (ver 2); **sin comillas** en ~10 consultas |

### 2. Comprobaciones (código vs realidad)
1. `IdTorneo` vacío → `estado="002"` (`:9-11`), **sin cortar**.
2. Credenciales incorrectas → `estado="001"` → `{"result":"001", "Torneo": []}`.
3. Credenciales correctas → ejecuta el SQL con `IdPrueba=` vacío → **500**. **El `002` es inalcanzable.**
   `IdTorneo` no numérico → **500** (`:22-24`).
4. Torneo no existe o `Borrado<>'N'` → `{"result":"009", "Torneo": []}`.
5. Si no → `100`. **No filtra `Visible`**: devuelve torneos ocultos.

Forma del error: `{"result":"<cód>", "Torneo": []}` (clave **`result`**, espacio antes de `"Torneo"`).

### 3. SQL
1. **Torneo** (`:22`): `SFEP_Torneos LEFT JOIN SFEP_Clubes ON Torneos.Club = Clubes.IdClub WHERE IdPrueba=<Id> AND
   borrado='N'`. Columnas: `Año` (×2), `IdPrueba`, `IdFederacion`, `Torneo`, `FechaInicio`, `FechaFin`, `Provincia`
   (×2), `Ciudad`, `Visible`, `TipoTorneo`, `ModalidadTorneo`, `Infoadicional`, `FechaInscripcion`,
   `FechaPreInscripcion`, `Club`, `direccion`, `IdClub`, `Latitud`, `Longitud`, `web`, `Liga`, `FotoCartel`, `PagoTPV`,
   `Wildcard`, `infoinscripcion`, `TextoInfoObservaciones`, `TextoInfoImagen`, `TextoInfoSeguridad`, `NumCoach`.
2. **Categorías de inscripción** (`rs_cat`), según el caso:
   - `Torneos.Liga = 'N'`: primero (`:39`) inscripciones no borradas del torneo unidas a `SFEP_Torneos_Ligas` por
     `Inscripciones.CatLiga = Ligas.IdCat`.
     - Sin filas → `Liga="N"` y (`:43`) `SFEP_Torneos_Desglose` (`Tipo AS Categoria`, …) `INNER JOIN SFEP_Categorias ON
       Desglose.Tipo = Categorias.TextoCategoria` con `IdPrueba=<Id>`, `Visible='S'`, `Borrado='N'`, `ORDER BY
       SFEP_Categorias.Categoria`.
     - Con filas → `Liga="S"` y (`:46`) la misma unión `Inscripciones`×`Ligas` agrupada (una fila por categoría de liga
       **con al menos una inscripción**), `HAVING Inscripciones.Borrado='N' AND IdPrueba=<Id>`, `ORDER BY
       Ligas.Categoria`. **Sin filtro `Visible`/`Borrado` de `SFEP_Torneos_Ligas`**.
   - `Liga` distinto de `'N'` (incluido NULL) → `Liga="S"` y (`:50`) `SFEP_Torneos_Ligas.*` con `IdPrueba=<Id>`,
     `Visible='S'`, `Borrado='N'`, `ORDER BY Categoria`.
3. **Jueces** (`:54`): `SFEP_Fichas INNER JOIN (SFEP_Torneos_Jueces INNER JOIN SFEP_Torneos_JuecesTipos ON
   Jueces.Tipo = JuecesTipos.Tipo) ON Fichas.LicenciaArbitro = Jueces.IdLicencia WHERE Jueces.IdPrueba=<Id> AND
   Jueces.Borrado='N'` — sin `ORDER BY`. Columnas: `JuecesTipos.Tipo`, `Fichas.NombreCompleto`, **`Fichas.Movil`**.
4. **Documentos** (`:57`): `SFEP_Torneos_Adjuntos WHERE IdTorneo=<Id>` (¡`IdTorneo` de adjuntos = `IdPrueba`!) — sin
   filtro de borrado, sin `ORDER BY`.
5. **Cuadros** (`:160`): `SFEP_Torneos INNER JOIN SFEP_Torneos_Cuadros ON (IdTorneo, IdFederacion) INNER JOIN
   SFEP_Categorias ON Cuadros.Categoria = Categorias.TextoCategoria`, agrupado por `IdPrueba, Genero, Categoria (AS
   Cat), SFEP_Categorias.Categoria`, `HAVING IdPrueba=<Id>`, `ORDER BY SFEP_Categorias.Categoria`.
   **N+1 anidado** — por cada (género, categoría):
   - `sql_cuadros2` (`:168`): sus `(Nivel, Cuadro)` unidos a `SFEP_Torneos_OrdenCuadros` (**los cuadros sin fila en
     `OrdenCuadros` desaparecen**), `ORDER BY OrdenCuadros.Id, Categorias.Categoria`.
   - Y por cada cuadro, hasta **8 consultas más**: `sql_nombre` (`SFEP_Torneos_Cuadros_Nombres`, `:173`),
     `sql_nombreC` (nombre del cuadro `Final` del mismo nivel, solo si el cuadro es `Consola`, `:180`), `Sql_niveles`
     (`SFEP_Inscripciones` de esa categoría y género, `:268`), `sql_lacat` (`Inscripciones`×`Torneos_Ligas` con
     `NivelAsociado`, si hay `CatLiga`, `:296`), `sql_ver` (`SFEP_Torneos_Desglose.*` de ese género y tipo, `:315`),
     `sql_numparejas` (`Torneos`×`Torneos_Jugadores`×`Torneos_Cuadros`, mayor `NumPareja`, `:407`), `Sql_tam` (mayor
     `Avance`, `:416`), `sql_eltam` (mayor `Posicion` con ese `Avance`, `:424`).
6. **Por cada categoría de inscripción**, hasta 4 consultas (`:483-507`): `SFEP_Comunidades` (×2) y `SFEP_Provincias`
   (×2) para traducir `ResidenciaAutonomia`, `ClubAutonomia`, `ResidenciaProvincia`, `ClubProvincia` cuando ≠ 0.

Un torneo con 3 categorías × 2 géneros × 6 cuadros ≈ 300 consultas por petición.

### 4. Respuesta 100 — orden y forma exactos
Prefijo `{"result":"100", "Torneo": [{` y luego, en este orden (todo en una línea, sin espacios salvo los indicados):

| Campo | Forma | Origen / tratamiento |
|---|---|---|
| `id` | número | `IdPrueba` |
| `federacion` | número | `IdFederacion` |
| `Nombre` | texto | `limpiar(Torneo)` (C) → MAYÚSCULAS, sin tildes, `/`→`:` |
| `Club` | texto | `limpiar(Club)`; sin club → `""` |
| `IdClub` | **texto** | `"123"`; sin club (`Club` NULL o `""`) → `"null"` (la palabra, entre comillas) |
| `direccionClub` | texto | `limpiar(direccion)`; sin club → `"NULL"` (el literal `"null"` pasado por `limpiar`); con club y dirección NULL → `""` |
| `Provincia` | texto | `SFEP_Torneos.Provincia` bruto (el id, p. ej. `"28"`) |
| `webClub` | texto | `limpiar(web)`: `https://www.club.es/` → `HTTPS:::WWW.CLUB.ES:`; sin club → `"NULL"` |
| `FechaIni`, `FechaFin` | texto | `FormatDateTime(…,2)`; NULL → **500** |
| `FechaFinInscripcion` | texto | `dd/MM/yyyy HH:mm` de `FechaInscripcion`, **o de `FechaPreInscripcion` si `RTRIM(TipoTorneo)="EQUIPOS"`**; NULL → **500** |
| `FechaFinJugadores` | texto | **solo si `EQUIPOS`**: `FechaInscripcion` como arriba |
| `Lugar` | texto | `RTRIM(Ciudad)` |
| `Latitud`, `Longitud` | **texto** | `RTRIM(…)` del club; si la columna es `float`, la conversión a texto usa el **separador decimal regional** (`"40,4168"` en español) — SUPUESTO |
| `TipoTorneo`, `Modalidad` | texto | `limpiar(…)` |
| `Cartel` | texto | `"https://padelfederacion.es/Paginas/Torneos/" & Año & "/" & FotoCartel` (sin `www`; `FotoCartel` NULL → termina en `/`) |
| `PagoTPV` | texto | `"SI"` si `PagoTPV="S"`, si no `"NO"` |
| `SolicitaWC` | texto | `"SI"`/`"NO"` según `Wildcard="S"` |
| `SolicitaCoach` | número | `NumCoach`; NULL o `""` → `0` |
| `InfoAdicional` | texto | **condicional**: solo si la federación de las credenciales ≠ 14 **y** `InfoAdicional` no es NULL; `limpia2(escape(…))` |
| `TextoInfoFormulario` | texto | `limpia2(escape(infoinscripcion))`; NULL → `""` |
| `TextoInfoObservaciones` | texto | ídem con `TextoInfoObservaciones` |
| `TextoInfoImagen` | texto | ídem con `TextoInfoImagen`, **pero mira si es NULL `TextoInfoObservaciones`** (`:143`) |
| `TextoInfoSeguridad` | texto | ídem con `TextoInfoSeguridad`, **pero mira `TextoInfoObservaciones`** (`:150`) |
| `CategoriasCuadro` | `null` o array | escrito como `"CategoriasCuadro": null,` o `"CategoriasCuadro": [ … ],` (espacio tras `:`) |
| `CategoriasInscripcion` | array | `"CategoriasInscripcion": [ … ],` |
| `Juez` | array | `"Juez": [ … ],` |
| `DocumentosInteres` | array | `"DocumentosInteres": [ … ]` y cierre `}]}` |

**`escape()` + `limpia2()`** (`:663-704`; `escape` es una función propia que **oculta** la `Escape` de VBScript):
`escape` cambia cada carácter de control (0x00-0x1F), `"` y `\` por **dos dígitos hexadecimales** (CR→`0D`, LF→`0A`,
TAB→`09`, `"`→`22`, `\`→`5C`); después `limpia2` hace, en orden: `0D0A09`→``, `09`→``, `22`→`'`, `0D0A`→``. Efectos:
el resultado siempre es JSON válido, pero **se comen dígitos reales**: «2022» → «20'», «22:00» → «':00», «09:30» →
«:30»; un LF suelto queda como el texto `0A`; `\` queda como `5C`. La fachada debe reproducir exactamente esta secuencia.

**Elemento de `CategoriasCuadro`** (solo si su línea es visible):
`{"catinscripcion":"…","genero":"M","cat":"…","nivel":1,"cuadro":"FINAL","descripcioncuadro":"…","numparejas":16,"tamano_cuadro":16}`
- `catinscripcion`: `limpiar(...)` de: la categoría del cuadro si no hay inscripciones de esa categoría/género; la
  `Categoria` de la inscripción (orden `CatLiga DESC`) si su `CatLiga` es 0/vacío/NULL; si no, la `Categoria` de
  `SFEP_Torneos_Ligas` con `NivelAsociado` = nivel del cuadro (21/31→1, 201→2, 301→3, 401→4, 501→5) o `"NULL"` si no
  hay. (`idcatinscripcionini` se calcula y **nunca se escribe**.)
- `genero`: bruto. `cat`: `limpiar(Cat)`. `nivel`: número.
- `cuadro`: si `limpiar(Cuadro)` empieza por `GRU` → `RTRIM(Cuadro)` (tal cual, p. ej. `GrupoA`); si no →
  `limpiar(Cuadro)` (`FINAL`, `CONSOLA`, `LIGUILLA`, `3Y4`…).
- `descripcioncuadro` (sin escapar):
  1. si hay fila en `SFEP_Torneos_Cuadros_Nombres` → `RTRIM(Nombre)`;
  2. si no y el cuadro es `Consola`: si el `Final` del mismo nivel tiene nombre → **descripción del cuadro anterior** &
     `" consolación"` (no usa el nombre leído: funciona porque el anterior suele ser el Final); si no →
     `"<n>ª Categoría"` / `"Previa"` / `"Pre-Previa"` / `"Previa <n>ª Categoría"` & `" consolación"` & `" Masculina"|
     " Femenina"|" Mixta"`;
  3. en cualquier otro caso **no se asigna**: arrastra la del cuadro anterior (o `""` en el primero). El resto del
     `select case` de `Cuadro` (Liguilla, 3y4, Grupos…) es código muerto.
- `numparejas`: mayor `NumPareja` del cuadro (0 si no hay). `tamano_cuadro`: mayor `Posicion` entre las filas de mayor
  `Avance` (0 si no hay). Números; NULL → JSON roto.
- Visibilidad: según la primera letra de `Cuadro` (`F`, `C`, `L`, `G`) y el `Nivel`, la columna `Ver…` correspondiente
  de `SFEP_Torneos_Desglose` (`VerPrimera`…`VerDecima`, `VerPrevia`, `verPrePrevia`, `verPrevia2..5`, con sufijo `C`
  para consolación, `VerLiguilla`..`VerLiguilla5`, y `Ver<Cuadro>` para grupos). Solo se escribe si vale `"S"`; otras
  letras o niveles → visible. Si no hay fila en `Desglose` para ese género/categoría → **500** (EOF, `:322…`); si
  `Ver<Cuadro>` no existe como columna → **500** (`:404`).

**Elemento de `CategoriasInscripcion`**:
`{"idcategoria":"…","genero":"M","descripcioninscripcion":"…","cuota":15,"SinLicencia":true,"EdadMaxima":1950,"EdadMinima":2010,"RankingMinimo":0,"RankingMaximo":0,"SunpadMinimo":0.00,"SunpadMaximo":7.00,"ResidenciaAutonomia":"","ClubAutonomia":"","ResidenciaProvincia":"","ClubProvincia":"","Comunitarios":true,"Extranjeros":true,"Residentes":true,"puedeInscribirse":true}`
- `idcategoria` (**texto siempre**): desglose → `RTRIM(Categoria)` (el `Tipo`); ligas → `idcat` (número entre comillas).
- `descripcioninscripcion`: `RTRIM(Categoria)`; en desglose se añade `" MASCULINO"`/`" FEMENINO"`/`" MIXTO"`.
- `cuota`: número bruto sin comillas → si es decimal, la conversión regional da `15,5` → **JSON roto**; NULL → roto.
- `SinLicencia`: `false` si `Renovado="S"`, si no `true` (invertido respecto al nombre de la columna).
- `EdadMaxima` = `AnoMin`, `EdadMinima` = `AnoMax` (son **años de nacimiento**, nombres cruzados). Números; NULL → roto.
- `RankingMinimo`/`RankingMaximo` = `RestriccionRankingIni`/`Fin`; NULL → roto.
- `SunpadMinimo`/`Maximo`: `Replace(FormatNumber(x, 2), ",", ".")` → con configuración española `3,50`→`3.50`, pero
  ≥ 1000 → `1.234,56` → `1.234.56` (**JSON roto**); entre -1 y 1 el 0 inicial depende de la región; NULL → **500**.
- `ResidenciaAutonomia`… `ClubProvincia`: `""` si el id es 0; si no, nombre bruto de la consulta. **Id NULL → SQL
  `IdComunidad=` → 500; id inexistente → EOF → 500.**
- `Comunitarios`, `Extranjeros`, `Residentes`: `false` solo si la columna es `"N"` (NULL → `true`).
  `puedeInscribirse` = **copia de `Residentes`**.

**`Juez`**: `{"nombre":"<limpiar(NombreCompleto)>","telefono":"<limpiar(Movil)>","tipo":"<limpiar(Tipo)>"}`.
**`DocumentosInteres`**: `{"nombre":"<RTRIM(Link)>","enlace":"https://www.padelfederacion.es/Paginas/Torneos/<Año>/<Archivo>"}` (sin codificar la URL).

Ejemplo (torneo de parejas sin cuadros):
```json
{"result":"100", "Torneo": [{"id":1234,"federacion":13,"Nombre":"OPEN NAVIDAD","Club":"CLUB X","IdClub":"55","direccionClub":"C: MAYOR 1","Provincia":"28","webClub":"WWW.CLUBX.ES","FechaIni":"12/12/2026","FechaFin":"14/12/2026","FechaFinInscripcion":"09/12/2026 23:59","Lugar":"Madrid","Latitud":"40,41","Longitud":"-3,70","TipoTorneo":"PAREJAS","Modalidad":"PADEL","Cartel":"https://padelfederacion.es/Paginas/Torneos/2026/cartel.jpg","PagoTPV":"SI","SolicitaWC":"NO","SolicitaCoach":0,"InfoAdicional":"…","TextoInfoFormulario":"","TextoInfoObservaciones":"","TextoInfoImagen":"","TextoInfoSeguridad":"","CategoriasCuadro": null,"CategoriasInscripcion": [{…}],"Juez": [{"nombre":"NOMBRE APELLIDO","telefono":"600000000","tipo":"JUEZ ARBITRO"}],"DocumentosInteres": []}]}
```

### 6. Bugs y riesgos
- **Datos personales**: **teléfono móvil de los jueces** (`Datos_Torneo.asp:579`) y su nombre completo (`:578`), para
  cualquier torneo, a cualquier integrador. Devuelve también torneos **no visibles** (`:22`).
- 500: `IdTorneo` vacío (pretende `002`) o texto (`:22`); fechas NULL (`:71-74`, `:90-91`); `TextoInfoImagen` o
  `TextoInfoSeguridad` NULL con `TextoInfoObservaciones` no NULL → `escape(Null)` → `For i = 1 To Null` (`:146`,
  `:153`); fila de `Desglose` inexistente para un cuadro (`:322-404`); columna `Ver<Cuadro>` inexistente (`:404`);
  `SunpadMin/Max` NULL (`:544-545`); ids de comunidad/provincia NULL o inexistentes (`:483-507`).
- JSON roto: `"` en `Nombre`, `Club`, `direccionClub`, `Lugar`, nombres de cuadro, categorías, comunidades, jueces,
  documentos (`limpiar` no escapa `"`); `cuota`, `EdadMaxima`… `RankingMaximo`, `nivel`, `numparejas`,
  `tamano_cuadro` NULL; `cuota` decimal o `Sunpad` ≥ 1000 con configuración española.
- Datos alterados por `limpiar` en la salida: MAYÚSCULAS, sin tildes, `/`→`:`, `TOP`/`SELECT`… borrados
  («TOPACIO» → «ACIO»), `%`/`<`/`>` como entidades HTML.
- `TextoInfoImagen`/`TextoInfoSeguridad` salen vacíos si `TextoInfoObservaciones` es NULL aunque tengan texto.
- `descripcioncuadro` arrastra el valor del cuadro anterior (`:176-266`).
- N+1 masivo (rendimiento).
- `clone` está definida dos veces (`:702` privada, `:714` pública) y hay funciones muertas (`escapeJSONSquence2`,
  `padLeft2`); VBScript usa la última definición. Sin efecto en la salida.
- Sin escrituras.

### 7. Esquema de pruebas (SUPUESTO)
- `SFEP_Torneos`: `IdPrueba` int, `IdTorneo` int, `IdFederacion` int, `Año` int, `Torneo` nvarchar, `FechaInicio`,
  `FechaFin`, `FechaInscripcion`, `FechaPreInscripcion` datetime NULL, `Provincia` int NULL, `Ciudad` nvarchar,
  `Visible` char(1), `Borrado` char(1), `TipoTorneo` nvarchar, `ModalidadTorneo` nvarchar, `InfoAdicional`,
  `InfoInscripcion`, `TextoInfoObservaciones`, `TextoInfoImagen`, `TextoInfoSeguridad` nvarchar(max) NULL, `Club` int
  NULL, `Liga` char(1) NULL, `FotoCartel` nvarchar NULL, `PagoTPV` char(1), `Wildcard` char(1), `NumCoach` int NULL.
- `SFEP_Clubes`: `IdClub` int, `Club`, `direccion`, `web` nvarchar NULL, `Latitud`, `Longitud` (float o nvarchar).
- `SFEP_Torneos_Desglose`: `IdPrueba` int, `Tipo` nvarchar, `Genero` char(1), `AnoMin`, `AnoMax` int,
  `RestriccionRankingIni`/`Fin` int, `ResidenciaAutonomia`, `ResidenciaProvincia`, `ClubAutonomia`, `ClubProvincia`
  int, `Comunitarios`, `Extranjeros`, `Residentes`, `Renovado` char(1), `SunpadMin`/`Max` decimal, `Cuota` money,
  `Visible`, `Borrado` char(1), y los flags `VerPrimera`…`VerDecima`, `VerPrimeraC`…`VerDecimaC`, `VerPrevia`,
  `VerPreviaC`, `verPrePrevia`, `verPrePreviaC`, `verPrevia2..5`, `verPrevia2C..5C`, `VerLiguilla`,
  `VerLiguilla2..5`, `VerGrupoA..J` char(1).
- `SFEP_Torneos_Ligas`: `IdCat` int, `IdPrueba` int, `Categoria` nvarchar, `Genero`, mismas restricciones que
  desglose, `PuntosGanar`, `PuntosPerder` int, `NivelAsociado` int, `Visible`, `Borrado` char(1).
- `SFEP_Inscripciones`: `IdPrueba` int, `CatLiga` int NULL, `Categoria` nvarchar, `Genero` char(1), `Borrado` char(1).
- `SFEP_Categorias`: `TextoCategoria` nvarchar, `Categoria` int (orden).
- `SFEP_Torneos_Cuadros`: `IdTorneo`, `IdFederacion` int, `Genero` char(1), `Categoria` nvarchar, `Nivel` int,
  `Cuadro` nvarchar, `Pareja` int, `Avance` int, `Posicion` int.
- `SFEP_Torneos_OrdenCuadros`: `Id` int, `Nivel` int, `Cuadro` nvarchar.
- `SFEP_Torneos_Cuadros_Nombres`: `IdPrueba`, `Nivel` int, `Categoria`, `Genero`, `Cuadro`, `Nombre` nvarchar.
- `SFEP_Torneos_Jugadores`: `Torneo` int (= `IdTorneo`), `IdFederacion` int, `Genero`, `Categoria`, `NumPareja` int,
  `IdFicha` int (= nº de licencia).
- `SFEP_Torneos_Jueces`: `IdPrueba` int, `Tipo` int, `IdLicencia` int, `Borrado` char(1).
  `SFEP_Torneos_JuecesTipos`: `Tipo` int, … (el texto que se publica como `tipo` sale de la misma columna `Tipo`;
  SUPUESTO nvarchar si es el que se muestra).
- `SFEP_Fichas`: `LicenciaArbitro` int, `NombreCompleto` nvarchar, `Movil` nvarchar (datos ficticios).
- `SFEP_Torneos_Adjuntos`: `IdTorneo` int (= `IdPrueba`), `Archivo`, `Link` nvarchar.
- `SFEP_Comunidades`: `IdComunidad` int, `Comunidad` nvarchar. `SFEP_Provincias`: `IdProvincia` int, `Provincia`
  nvarchar, `IdComunidad` int.

---

## `Categorias_Torneo` (`Categorias_Torneo.asp`)

### 1. Parámetros
| Parámetro | Tratamiento |
|---|---|
| `Org_id`, `Secret_Key` | `limpiar` (A) |
| `id` → `idtorneo` | obligatorio; **sin comillas** |
| `Jug1_lic` | obligatorio; **sin comillas** |
| `Jug2_lic` | opcional; vacío → `0` (número) |

### 2. Orden de comprobaciones
1. Credenciales → `{"resultado":"001", "data": []}`.
2. `id` vacío → `002`.
3. `Jug1_lic` vacío → `003`.
4. Torneo inexistente o borrado (`SFEP_Torneos WHERE IdPrueba=<id> AND Borrado='N'`) → `004`. `id` texto → **500** (`:32`).
5. Año de nacimiento de cada licencia (`SFEP_Fichas.FechaNac`; si no hay ficha o `FechaNac=""` → **1930**).
   `Jug1_lic` texto → **500** (comparación `<>0` o SQL `:42`/`:68`).
6. Sin categorías → `{"resultado":"005", "data": []}`; con categorías → `100`.

Ramas (`:41-94`):
- `Jug1<>0 y Jug2<>0`: categorías con `AnoMin <= '<año1>' AND AnoMin <= '<año2>' AND AnoMax >= '<año1>' AND AnoMax >=
  '<año2>'` (**entre comillas**).
- Si no y `Jug1<>0`: solo el jugador 1 (**sin comillas**).
- Si no (`Jug1 = 0`): solo el jugador 2 (que vale 0 si no se envió → ficha 0 → año 1930).
- `FechaNac` NULL → `Year(Null)` = Null: en rama de 1 jugador SQL `AnoMin<= AND` → **500**; en rama de 2 jugadores
  `<=''` → SQL Server convierte `''` a 0 → casi siempre `005`.

### 3. SQL principal
```sql
SELECT SFEP_Torneos_Desglose.IdPrueba, SFEP_Torneos_Desglose.Tipo, SFEP_Torneos_Desglose.Descripcion,
       SFEP_CategoriasMenores.AnoInicial
FROM SFEP_Torneos_Desglose LEFT JOIN SFEP_CategoriasMenores ON SFEP_Torneos_Desglose.Tipo = SFEP_CategoriasMenores.Texto
WHERE <filtro de años>
GROUP BY IdPrueba, Tipo, Descripcion, AnoInicial
HAVING SFEP_Torneos_Desglose.IdPrueba=<id>   -- (en la rama de 2 jugadores: la misma condición repetida con OR)
ORDER BY SFEP_CategoriasMenores.AnoInicial DESC
```
**Sin filtro de `Visible`, `Borrado` ni `Genero`** en `Desglose`. NULL de `AnoInicial` (categorías absolutas) al final.

### 4. Respuesta 100
```json
{"resultado":"100", "data": [{"categoria":"ALEVIN","Descripcion":"Alevín"},{"categoria":"ABSOLUTO","Descripcion":"ABSOLUTO"}]}
```
- `categoria`: `RTRIM(Tipo)`. `Descripcion`: `RTRIM(Descripcion)` si no está vacía (ni NULL); si no, `RTRIM(Tipo)`.
  Sin `limpiar`, sin escapar. Puede repetir `categoria` si hay dos filas de desglose (M/F) con distinta descripción.

### 6. Bugs y riesgos
- 500: `id`/`Jug1_lic`/`Jug2_lic` texto; `FechaNac` NULL con un solo jugador.
- **Oráculo de fecha de nacimiento**: con credenciales, cualquiera puede deducir el tramo de año de nacimiento de
  cualquier licencia (`:42-92`). No se devuelve directamente.
- Licencia inexistente → se trata como nacido en 1930 (categorías de veteranos).
- JSON roto con `"` en `Descripcion`.
- Sin escrituras.

### 7. Esquema de pruebas (SUPUESTO)
`SFEP_Torneos` (`IdPrueba` int, `Borrado` char(1)); `SFEP_Fichas` (`LicenciaJugador` int, `Genero` char(1),
`FechaNac` datetime NULL); `SFEP_Torneos_Desglose` (`IdPrueba` int, `Tipo` nvarchar, `Descripcion` nvarchar NULL,
`AnoMin`, `AnoMax` int); `SFEP_CategoriasMenores` (`Texto` nvarchar, `AnoInicial` int).

---

## `Cat_Visibles` (`Cat_Visibles.asp`)

### 1. Parámetros
`Org_id`, `Secret_Key`, `id` (torneo, `IdPrueba`; **sin comillas**). `limpiar` variante G (no recorta, pero
`"12 "` sigue siendo SQL válido).

### 2. Comprobaciones (código vs realidad)
1. `id` vacío → `estado="002"`, sin cortar (`:9-11`).
2. Credenciales incorrectas → `{"resultado":"001", "data": []}`.
3. Credenciales correctas: `SELECT * FROM SFEP_Torneos WHERE IdPrueba=<id>` → con `id` vacío o texto **500** (`:22`).
   **El `002` es inalcanzable.**
4. Sin torneo → `003`. **No filtra `Borrado` ni `Visible`.**
5. `SFEP_Torneos.VerCuadros = "N"` → `004` (NULL pasa como visible).
6. Si no → `100`.

Errores: `{"resultado":"<cód>", "data": []}`. El éxito **no tiene `data`** (ver 4).

### 3. SQL
- Tres consultas `SFEP_Torneos_Desglose.* WHERE IdPrueba=<id> AND Genero='M'|'F'|'X'` (`:31`, `:39`, `:47`); se mira
  **solo la primera fila** (sin `ORDER BY`, orden arbitrario) y `HayMasc/HayFem/HayMix = "S"` si su `VerCuadros="S"`.
- Por cada género con `Hay…="S"`: cuadros de `SFEP_Torneos_Desglose × SFEP_Torneos_Cuadros × SFEP_Torneos ×
  SFEP_Torneos_OrdenCuadros`, agrupados, `HAVING IdPrueba=<id> AND Cuadros.Categoria='ABSOLUTO' AND Cuadros.Genero='<g>'`,
  `ORDER BY OrdenCuadros.Id` (`:68`, `:329`, `:590`). **Solo la categoría `ABSOLUTO`** (fija en el código).
- **N+1**: por cada cuadro, `SFEP_Torneos_Cuadros_Nombres` (`:302`, `:563`, `:824`).

### 4. Respuesta 100
```json
{"resultado":"100","Cuadros_Masculinos": [{"Nivel":1,"Genero":"M","Categoria":"ABSOLUTO","Fase":"Final","Descripcion":"1ª Categoría"},{"Nivel":1,"Genero":"M","Categoria":"ABSOLUTO","Fase":"Consola","Descripcion":"Consolación 1ª Categoría"}],"Cuadros_Femeninos": [],"Cuadros_Mixtos": []}
```
- Espacio tras `:` en `"Cuadros_Masculinos": [`, `"Cuadros_Femeninos": [`, `"Cuadros_Mixtos": [`; ninguno tras
  `"resultado":`.
- `Nivel`: número. `Genero`: literal `M`/`F`/`X`. `Categoria`, `Fase`: `RTRIM`. Sin `limpiar` en la salida.
- `Descripcion` (`RTRIM`, sin escapar): nombre de `SFEP_Torneos_Cuadros_Nombres` si existe; si no, texto fijo según la
  primera letra de `Cuadro` y `Nivel`:
  - `F`: nivel 1 → `"1ª Categoría"` si `Desglose.Cat2 <> 0`, si no `"Cuadro Final"`; 2-10 → `"<n>ª Categoría"`; 21 →
    `"Cuadro Previa"`; 31 → `"Cuadro Pre-Previa"`; 201/301/401/501 → `"Cuadro Previa <n>ª Cat"`.
  - `C`: `"Consolación "` + lo mismo (nivel 1: `"Consolación 1ª Categoría"`/`"Consolación Cuadro Final"`), **salvo
    31: `"ConsolaciónCuadro Pre-Previa"` (sin espacio)**.
  - `L`: 1 → `"Liguilla"`; 2-5 → `"Liguilla <n>ª Categoría"`. `G`: `RTRIM(Cuadro)`.
  - Otra letra o nivel no previsto: **arrastra la descripción del cuadro anterior** (`""` si es el primero).
- Visibilidad: una consolación (`C`) **no se escribe** si su `Consola<n>`/`ConsolaPrevia…` del desglose vale 1 (es
  «espejo»). Los flags `Ver…` del desglose **no se miran** (a diferencia de `Datos_Torneo`).

### 6. Bugs y riesgos
- 500: `id` vacío (pretende `002`) o texto (`:22`).
- **JSON roto**: el contador `i` se incrementa también con las líneas ocultas (`:321`, `:582`, `:843`); si la
  **primera** fila de un género es una consolación oculta, la siguiente se escribe con `,{` → `[,{…}]`.
- JSON roto con `"` en `Cuadros_Nombres.Nombre`; `Nivel` NULL.
- Solo `ABSOLUTO`; el resto de categorías nunca aparece. Variables sin uso (`OpcionVer`, `consolaespejo`, `Cuadro`).
- Sin datos personales; sin escrituras.

### 7. Esquema de pruebas (SUPUESTO)
`SFEP_Torneos` (`IdPrueba`, `IdTorneo`, `IdFederacion` int, `VerCuadros` char(1) NULL);
`SFEP_Torneos_Desglose` (`IdPrueba` int, `Tipo` nvarchar, `Genero` char(1), `VerCuadros` char(1), `Cat2` int,
`Consola1..Consola10`, `ConsolaPrevia`, `ConsolaPrePrevia`, `ConsolaPrevia2..5` int/bit);
`SFEP_Torneos_Cuadros` (`IdTorneo`, `IdFederacion`, `Categoria`, `Genero`, `Cuadro`, `Nivel`);
`SFEP_Torneos_OrdenCuadros` (`Id`, `Nivel`, `Cuadro`); `SFEP_Torneos_Cuadros_Nombres` (`IdPrueba`, `Nivel`,
`Categoria`, `Genero`, `Cuadro`, `Nombre`).

---

## `TorneosFinalizadosJugador` (`TorneosFinalizadosJugador.asp`)

### 1. Parámetros
`Org_id`, `Secret_Key`, `licjugador`, `limit`, `page` — todos `limpiar` (A). Ninguno tiene valor por defecto.

### 2. Orden de comprobaciones (cada una corta con `response.end`)
1. Credenciales → `{"result":"001", "Torneos": []}`.
2. `licjugador` vacío → `0021`.
3. `limit` vacío → `0022`.
4. `page` vacío → `0023`.
5. `SFEP_Licencia WHERE IdLicencia=<lic> AND Tipo='J' ORDER BY Año DESC` vacío → `007`. `licjugador` texto → **500**
   (`:34`). Federación = la de la licencia **más reciente**.
6. `100`.

### 3. SQL (`:45`)
```sql
SELECT SFEP_Torneos.IdFederacion, SFEP_Torneos.IdPrueba, SFEP_Torneos.Torneo, SFEP_Torneos.FechaInicio,
       SFEP_Torneos.FechaFin, SFEP_Clubes.Club, SFEP_Torneos.Visible, SFEP_Torneos.Borrado
FROM SFEP_Torneos LEFT JOIN SFEP_Clubes ON SFEP_Torneos.Club = SFEP_Clubes.IdClub
WHERE (SFEP_Torneos.IdFederacion=<fed> Or SFEP_Torneos.IdFederacion=0) AND SFEP_Torneos.FechaFin<'<Now()>'
  AND SFEP_Torneos.TipoTorneo='PAREJAS' AND SFEP_Torneos.Visible='S' AND SFEP_Torneos.Borrado='N'
ORDER BY SFEP_Torneos.FechaFin DESC
```
**No filtra por el jugador**: devuelve todos los torneos de parejas terminados de su federación y de la FEP (0).
Paginación ADO (`:47-53`): recordset estático, `PageSize = limit`, `AbsolutePage = page`, y escribe hasta `limit`
filas. `limit`/`page` texto, `limit <= 0` o `page` fuera de rango / recordset vacío → error de ADO → **500**
(SUPUESTO por el comportamiento de ADO; verificar en sombra).

### 4. Respuesta 100
```json
{"result":"100","Torneos": [{"id":1234,"Nombre":"Open X","Club":"Club Y","FechaIni":"01/11/2026","FechaFin":"03/11/2026"}]}
```
(sin espacio tras `"result":` pero con espacio en `"Torneos": [`). `id` número; `Nombre`, `Club` con `RTRIM` (NULL → `""`);
fechas `FormatDateTime(…,2)`, NULL → **500** (`:77`).

### 6. Bugs y riesgos
- El nombre promete los torneos del jugador; **no filtra por jugador** (`:45`).
- 500: `licjugador`/`limit`/`page` texto, página fuera de rango o sin torneos (SUPUESTO), `FechaInicio` NULL.
- `Now()` concatenado como texto (regional). JSON roto con `"` en nombres.
- Revela la federación de una licencia (indirectamente). Sin escrituras.

### 7. Esquema de pruebas (SUPUESTO)
`SFEP_Licencia` (`IdLicencia` int, `Año` int, `Tipo` char(1), `Federacion` int); `SFEP_Torneos` (`IdPrueba`,
`IdFederacion` int, `Torneo`, `FechaInicio`, `FechaFin` datetime, `TipoTorneo`, `Visible`, `Borrado`, `Club`);
`SFEP_Clubes` (`IdClub`, `Club`).

---

## `CampeonatosJugador` (`TorneosJugador.asp`)

### 1. Parámetros
`Org_id`, `Secret_Key`, `licjugador` — `limpiar` variante D (no recorta). `licjugador` **sin comillas** en todas las
consultas.

### 2. Orden de comprobaciones
1. **`licjugador` vacío → `{"result":"002", "Torneos": []}` antes de mirar las credenciales** (`:11-14`).
2. Credenciales → `001`.
3. `SFEP_Fichas WHERE LicenciaJugador=<lic>` vacío → `007`. Texto → **500** (`:25`).
4. Licencia `J` más reciente con su club (`SFEP_Licencia INNER JOIN SFEP_Clubes ON ClubLicencia = IdClub INNER JOIN
   SFEP_Fichas`, agrupado, `ORDER BY Año DESC`, `:31`). **Sin fila (sin licencia de jugador o club inexistente) →
   `Year(rs_fed("fechanac"))` sobre EOF → 500** (`:33`).
5. `100`.

### 3. SQL (todo dentro de `correcto`, en este orden; todas las secciones van en **un único array**)
1. **inscrito** (`:59`): `SFEP_Inscripciones INNER JOIN SFEP_Torneos ON IdPrueba LEFT JOIN SFEP_Clubes` donde el jugador
   es `Jug1_Licencia` o `Jug2_Licencia`, inscripción `Borrado='N'`, torneo `FechaInscripcion > '<Now()>'`,
   `borrado='N'`, `visible='S'`; `ORDER BY FechaInscripcion`. (Sin filtro de `TipoTorneo`.)
2. **compitiendo** (`:84`): `SFEP_Torneos_Jugadores` (por `IdFederacion` + `Torneo = IdTorneo`) con `IdFicha=<lic>`
   (`IdFicha` guarda el nº de licencia), torneo `FechaFin >= '<fecha de hoy>'`, `borrado='N'`, `visible='S'`.
   **N+1**: por cada fila, `SFEP_Inscripciones` del torneo con el jugador como Jug1 o Jug2 y `Borrado='N'` (`:89`) para
   leer `Aleatorio`. **Si no hay inscripción → EOF → 500** (`:97`). Puede repetir torneo (una fila por cuadro/categoría
   en `Torneos_Jugadores`).
3. **abierto — su provincia** (`:111`): torneos `PAREJAS` unidos a `SFEP_Federaciones`, `SFEP_Comunidades`,
   `SFEP_Provincias` (filas multiplicadas que se deshacen con `GROUP BY`), `FechaInscripcion > '<Now()>'`,
   `Provincia = <provincia del club de su licencia>`, `IdFederacion = <su federación>`, visibles y no borrados.
4. **abierto — otras provincias de su federación** (`:152`): igual con `Provincia <> …`. (Torneos con `Provincia` NULL
   no salen en ninguna de las dos.)
5. **abierto — nacionales** (`:195`): `IdFederacion = 0`, `PAREJAS`, inscripción abierta, visibles.
   En 3-5, **N+1** de elegibilidad por torneo (`:118`/`:124`, `:159`/`:165`, `:202`/`:208`): si `Liga="S"`, alguna
   `SFEP_Torneos_Ligas` visible y no borrada con `AnoMin <= <año nac.> <= AnoMax` y género `X` o el del jugador; si
   no, lo mismo en `SFEP_Torneos_Desglose`. Si no hay ninguna → no se escribe.
6. **en_juego** (`:238`): torneos `PAREJAS` con `FechaFin > '<ahora − 1 día>'`, `FechaInscripcion < '<Now()>'`,
   visibles, no borrados, de su federación o de la 0. **No filtra por el jugador**: son todos los torneos en juego.

Las secciones se solapan: un torneo con inscripción abierta en el que el jugador ya está inscrito sale como
`inscrito` **y** como `abierto`; uno en juego en el que compite sale como `compitiendo` **y** `en_juego`.

### 4. Respuesta 100
```json
{"result":"100","Torneos":[{"id":1234,"Nombre":"Open X","Club":"Club Y","FechaIni":"12/12/2026","FechaFin":"14/12/2026","FechaFinInscripcion":"09/12/2026 23:59","codigoInscripcion":"AB12CD","Estado":"inscrito"},{"id":1300,"Nombre":"…","Club":"…","FechaIni":"…","FechaFin":"…","FechaFinInscripcion":"…","codigoInscripcion":null,"Estado":"abierto"}]}
```
- Éxito: `"Torneos":[` **sin espacio**; error: `{"result":"…", "Torneos": []}` con espacios.
- Campos y orden: `id` (número), `Nombre` (`RTRIM`), `Club` (`RTRIM`, NULL → `""`), `FechaIni`, `FechaFin`
  (`FormatDateTime(…,2)`), `FechaFinInscripcion` (`FormatDateTime(…,2) & " " & FormatDateTime(…,4)`),
  `codigoInscripcion`, `Estado`.
- `codigoInscripcion`: en `inscrito` y `compitiendo`, `"<Aleatorio sin espacios>"` (texto); en `abierto` y `en_juego`,
  el literal JSON **`null`** (sin comillas). `Aleatorio` NULL → `Replace(Null)` → **500**.
- `Estado`: `"inscrito"`, `"compitiendo"`, `"abierto"`, `"en_juego"`.
- Orden del array: inscrito → compitiendo → abierto (provincia) → abierto (otras) → abierto (nacionales) → en_juego,
  cada bloque por `FechaInscripcion`.

### 6. Bugs y riesgos
- **Datos personales / sensibles**: `codigoInscripcion` (`TorneosJugador.asp:76`, `:104`) — el código de inscripción
  de cualquier jugador, a cualquier integrador que conozca su licencia. Usa la **fecha de nacimiento** y el género
  para filtrar (`:33`, `:118…`): no se publica, pero los torneos `abierto` permiten deducir el tramo de edad.
- 500: `licjugador` texto (`:25`); jugador sin licencia `J` o con club inexistente (`:33`); `FechaNac` NULL con algún
  torneo abierto (SQL `AnoMin<= AND`, `:118…`); `Provincia` del club NULL (`:111`); `compitiendo` sin inscripción
  (`:97`); `Aleatorio` NULL (`:69`, `:97`); cualquier fecha NULL.
- `002` se comprueba antes que las credenciales (revela la validación sin credenciales).
- `Now()` y `FormatDateTime(now(),2)` concatenados en el SQL como texto (regional).
- `en_juego` y `abierto` no son «del jugador». JSON roto con `"` en nombres.
- Sin escrituras.

### 7. Esquema de pruebas (SUPUESTO)
`SFEP_Fichas` (`LicenciaJugador` int, `FechaNac` datetime NULL, `Genero` char(1)); `SFEP_Licencia` (`IdLicencia`,
`Año`, `Federacion`, `ClubLicencia` int, `Tipo` char(1)); `SFEP_Clubes` (`IdClub`, `Club`, `Provincia` int NULL);
`SFEP_Inscripciones` (`IdPrueba`, `Jug1_Licencia`, `Jug2_Licencia` int, `Aleatorio` nvarchar NULL, `Borrado`);
`SFEP_Torneos` (`IdPrueba`, `IdTorneo`, `IdFederacion`, `Torneo`, `FechaInscripcion`, `FechaInicio`, `FechaFin`,
`Club`, `Provincia`, `Liga`, `TipoTorneo`, `Visible`, `Borrado`); `SFEP_Torneos_Jugadores` (`IdFederacion`, `Torneo`,
`IdFicha` int); `SFEP_Torneos_Ligas` / `SFEP_Torneos_Desglose` (`IdPrueba`, `Genero`, `AnoMin`, `AnoMax`, `Visible`,
`Borrado`); `SFEP_Federaciones` (`IdFederacion`, `Comunidad`); `SFEP_Comunidades` (`IdComunidad`);
`SFEP_Provincias` (`IdComunidad`).

---

## Propuesta para lo que falta (análisis inicial)

| Tema | Propuesta |
|---|---|
| Cara nueva | Bajo `/api/v1/competicion/…`: `GET /calendario?federacion=&anio=&categoria=`; `GET /torneos?federacion=&temporada=&modalidad=&tipo=&liga=&page=&limit=` (solo visibles); `GET /torneos/{idPrueba}` (ficha: datos sin `limpiar`, fechas ISO 8601, coordenadas numéricas, cuota decimal, booleanos de verdad, sin torneos ocultos); `GET /torneos/{idPrueba}/categorias` (inscripción, con restricciones y nombres de comunidad/provincia resueltos en una consulta); `GET /torneos/{idPrueba}/cuadros?genero=` (todas las categorías, no solo `ABSOLUTO`, con la misma regla de visibilidad que use la web); `GET /torneos/{idPrueba}/jueces` (**solo nombre y tipo, nunca el móvil**); `GET /torneos/{idPrueba}/documentos`; `GET /jugadores/{licencia}/torneos?estado=finalizado|inscrito|compitiendo` (**filtrando de verdad por el jugador**, paginado) y `GET /jugadores/{licencia}/torneos-abiertos` (elegibilidad calculada en el servidor; sin `codigoInscripcion` salvo que el jugador esté autenticado). Las categorías elegibles por licencias solo para el propio jugador autenticado (evita el oráculo de nacimiento) |
| Fachada | Las 7 rutas con la misma forma byte a byte (claves con su mayúscula exacta, `categoría` con tilde, espacios tras `:` donde los hay, `"IdClub":"null"`, `"CategoriasCuadro": null`, `codigoInscripcion` `null` sin comillas), los mismos datos (con su variante de `limpiar`, `escape`+`limpia2`, `RTRIM`, `FormatNumber` con `,`→`.`), los mismos estados y el mismo orden de comprobación (`CampeonatosJugador` mira la licencia antes que las credenciales) |
| Diferencias deliberadas en la fachada | Donde hoy hay 500: `002` en `Datos_Torneo`/`Cat_Visibles` sin id; 400 si un número llega como texto; lista vacía en vez de 500 por fechas/campos NULL de un torneo concreto (o se omite ese elemento: **a decidir**); `Cat_Visibles` sin la coma inicial `[,{`; textos escapados (JSON siempre válido); números NULL como `null`; consultas agrupadas en vez de N+1 |
| Pendiente de verificar en sombra | Saltos de línea antes del `{`; formato regional real (fechas, `Latitud`/`Longitud`, `cuota`, `FormatNumber`); comportamiento de ADO con `page` fuera de rango; intercalación (CI/AI) de las comparaciones con valores en mayúsculas |
| Decisión pendiente | ¿Se siguen enviando el **móvil de los jueces** (`Datos_Torneo`) y el **`codigoInscripcion`** (`CampeonatosJugador`)? Hoy los recibe cualquier integrador. ¿Se corrige que `TorneosFinalizadosJugador` y `en_juego` no filtren por el jugador? |
