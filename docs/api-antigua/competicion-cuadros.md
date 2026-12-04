# API antigua · Competición: cuadros, partidos e inscritos

> **Estado (30/11/2026).** Calendario y torneos están en [competicion.md](competicion.md).
>
> | Operación | Estado |
> |---|---|
> | `Inscritos`, `Listado_Insc`, `Listado_Eliminados`, `Coach_Autorizados` | ✅ Fachada Legacy (sin cara nueva: la lista pública de inscritos irá con la web y el resto, con datos personales y de pago, en `/gestion`) |
> | `Cuadro`, `Enfrentamientos`, `ProximosPartidos` | ✅ Fachada Legacy (sin cara nueva: los cuadros ya tienen ruta en la web, `/competicion/cuadros/…`, y los partidos del jugador irán en `/me`) |
>
> Cuadros y partidos: misma respuesta con los valores que el ASP arrastra de una fila a otra (ronda, letra de previa, pareja de las cabezas de serie, incidencia), el orden de comprobación «gana el último», las jornadas de liguilla y el formato de horario de cada operación. Enfrentamientos sigue enviando el `IdFicha` de cada jugador y, para la federación 1, los horarios ocultos. Diferencias: sin fila del desglose el cuadro se muestra (hoy, 500); categoría de liga inexistente o no numérica en el título → la categoría tal cual (hoy, 500); equipo, día del horario o números NULL → «», `null` o 0 (hoy, 500 o JSON roto); `Observaciones_Cuadro` de Enfrentamientos y los textos siempre con JSON válido; una sola ida a la BD (hoy, hasta 3 consultas por línea). ProximosPartidos sigue devolviendo los partidos de los últimos 48 meses (no solo los próximos) con la fecha como parámetro (hoy, texto según la configuración regional), por día.
>
> Diferencias deliberadas de la fachada: donde hoy hay un error 500 responde el estado que el ASP pretendía (`Coach_Autorizados` llegaba a 500 con credenciales malas, sin torneo o con un torneo inexistente; `Listado_Insc` con un torneo inexistente da la lista vacía), un 400 si un número llega como texto (también una categoría de liga como `VETERANOS` en `Inscritos`), y `Busca Pareja` si la licencia del jugador 2 es NULL. `Listado_Insc` **sigue devolviendo DNI, teléfono, email y fecha de nacimiento** y `Listado_Eliminados` el id de la operación de pago (decisión pendiente). Para la federación 1004 se reproducen el sorteo, la posición que no se reinicia y el cálculo del cuadro con el error de la «Sexta»; sin desglose, el cuadro se hereda (hoy, 500). La federación de cada jugador, en la misma consulta (hoy, dos por fila).
>
> ⚠️ **Urgente para sistemas** (no depende de la migración): `Resultados.asp`, `HorariosAct.asp` y `WPT.asp` no tienen
> regla en `web.config` pero **se pueden llamar directamente** y **escriben en la BD concatenando sin limpiar** lo que
> llega en el cuerpo (inyección SQL para cualquiera con credenciales). `Listado_Insc` publica **DNI, teléfono, email y
> fecha de nacimiento** de los inscritos de cualquier torneo, menores incluidos. Ver los apartados de cada uno.

---

Análisis del comportamiento **real en producción** (código ASP de `TICS\WEB\API\Produccion`, solo lectura, 30/11/2026).
Las 7 operaciones publicadas son de **lectura** (ninguna escribe en la BD). Aparte se describen tres ficheros sin ruta
pública (`Resultados.asp`, `HorariosAct.asp`, `WPT.asp`) que **sí escriben**.

| Ruta pública | Fichero | Para qué | ¿Solo lectura? |
|---|---|---|---|
| `/API/Produccion/Cuadro` | `Cuadro.asp` | Cuadro de un torneo (categoría, género, nivel, fase): líneas, cabezas de serie, clasificación de liguilla, horarios y resultados | Sí |
| `/API/Produccion/Enfrentamientos` | `Partidos.asp` | Lo mismo que `Cuadro` + ids de pareja, `IdFicha` de los jugadores e `IdPartido` (horario con fecha corta) | Sí |
| `/API/Produccion/ProximosPartidos` | `ProximosPartidos.asp` | Partidos programados de un jugador (en realidad, **de los últimos 48 meses**, no solo futuros) | Sí |
| `/API/Produccion/Inscritos` | `Inscritos.asp` | Parejas inscritas en una categoría/género de un torneo (público, con ranking Sunpad) | Sí |
| `/API/Produccion/Listado_Insc` | `Listado_Inscritos.asp` | Listado completo de inscritos de un torneo **con DNI, teléfono, email y fecha de nacimiento** | Sí |
| `/API/Produccion/Listado_Eliminados` | `Listado_Eliminados.asp` | Inscripciones borradas de un torneo, con datos de pago TPV | Sí |
| `/API/Produccion/Coach_Autorizados` | `Coach_Autorizados.asp` | Técnicos (coach) acreditados en las inscripciones de un torneo | Sí |
| *(sin regla)* | `Resultados.asp` | Grabar el resultado de un partido (JSON en el cuerpo) | **No**: `INSERT`/`UPDATE` `SFEP_Torneos_Resultados` |
| *(sin regla)* | `HorariosAct.asp` | Grabar el horario de un partido (JSON en el cuerpo) | **No**: `DELETE` + `INSERT` `SFEP_Torneos_Horarios` |
| *(sin regla)* | `WPT.asp` | Crear una inscripción de pareja (JSON en el cuerpo) | **No**: `INSERT` `SFEP_Inscripciones` |

Comunes a las 7: parámetros por `request()` (query o formulario, GET o POST); `Org_id`/`Secret_Key` (tras `limpiar`)
contra `SFEP_Federaciones` (`SELECT IdFederacion … WHERE Org_id='…' AND Secret_Key='…'`); SQL concatenado, **sin
comillas** en los números (si llega texto donde va un número → error 500 de SQL); JSON escrito a mano con
`response.write`, **sin escapar** comillas ni barras; `Content-Type: application/json; charset=utf-8`; HTTP 200 en los
casos controlados. **Ninguna filtra por la federación de las credenciales**: cualquier integrador ve los cuadros,
inscritos (con DNI) y eliminados de **cualquier** torneo. Las únicas lecturas de `rs_secret("IdFederacion")` son para
*cambiar* el comportamiento (federación 1 en `Enfrentamientos`, 1004 en `Listado_Insc`).

Notas transversales para la fachada (todas **pendientes de verificar** con la comparación en sombra):
- **Bytes antes del `{`**: los 7 ficheros empiezan por `<%@…%>` CRLF, línea vacía, `<!--#INCLUDE…-->` CRLF y `<%`. ASP
  envía ese texto literal, así que el cuerpo empieza probablemente por `\r\n\r\n` + lo que emita el include + `\r\n`
  antes del JSON (y nada después, porque `response.end` corta). Un parser JSON lo ignora; una comparación byte a byte no.
- **Configuración regional**: `formatnumber(x,0)` usa separador de miles (es-ES: `1234` → `1.234`, que en JSON es
  **otro número**; `1234567` → `1.234.567`, JSON **roto**); `formatdatetime(d,2)` = fecha corta (`dd/MM/yyyy` en
  es-ES); `formatdatetime(d,4)` = `HH:mm`; un `Double` concatenado sale con **coma decimal** en es-ES (JSON roto).
  Se supone servidor en **español**.
- **Errores 500**: `web.config` tiene `httpErrors errorMode="Detailed"` (IIS no aplica las páginas personalizadas; la
  redirección del 500 a `bad_request.html` solo valdría con `Custom`). Lo que recibe el cliente en un error de script
  es un 500 con el texto del error ASP (y, si ya se había escrito parte del JSON en el búfer, probablemente ese trozo
  delante). SUPUESTO.
- **Filtrado de peticiones** (`web.config`, `requestFiltering`, regla `SQLInjection2`, `.asp`/`.aspx`, solo query
  string): si la query contiene `create`, `delete`, `drop `, `fetch`, `insert`, `kill `, `sys `, `update`, `iif`,
  `asc(`, `curdir`, `len(`, `ascii`, `substring`, `length`, `@version`, `exists` o `/*` (sin distinguir mayúsculas), IIS
  responde **404.19** antes de llegar al ASP. Falta verificar si se aplica a la URL sin extensión (antes de reescribir).
- **HTTP plano**: las reglas `API/Produccion/*` no tienen `stopProcessing`, así que después se evalúa la regla `https`
  (línea 1020), que redirige con **303** a `https://{host}/{R:1}`; `{R:1}` ya es la URL reescrita
  (`API/Produccion/Cuadro.asp`). SUPUESTO.
- Las reglas de reescritura son **prefijos sin `$`**: `/API/Produccion/CuadroLoQueSea`, `/API/Produccion/InscritosX`,
  `/API/Produccion/Listado_Inscritos` o `/API/Produccion/EnfrentamientosX` también llegan al fichero. La query se
  conserva.

## Tablas comunes

| Tabla | Qué es (lo que se deduce del uso) |
|---|---|
| `SFEP_Federaciones` | Credenciales de integrador: `IdFederacion`, `Org_id`, `Secret_Key`, `Abreviatura` |
| `SFEP_Torneos` | Torneo: `IdPrueba` (id público), `IdTorneo` + `IdFederacion` (clave interna de cuadros/jugadores), `Torneo`, `Liga` (`S`/`N`), `TipoTorneo` (`PAREJAS`/equipos), `Club`, `FechaInscripcion` (cierre), `FechaFin`, `Año` |
| `SFEP_Torneos_Desglose` | Configuración de cada categoría/género de un torneo (`IdPrueba`, `Tipo` = categoría, `Genero`): visibilidad de cada cuadro (`VerPrimera`…`VerDecima`, `VerLiguilla`…`VerLiguilla5`, `VerPrevia`, `VerPreprevia`), `Consola1…10`, `ConsolaPrevia…`, `Bloqueado`, `TextoCuadros`, tamaños (`Cat1…Cat10`, `Cat1Byes…`, `Cat1Letras`, `CatPrevia`, `CatPreviaByes`, `CatPreviaLetras`, `CatPrePrevia`, `CatPrePreviaByes`) |
| `SFEP_Torneos_Cuadros` | Líneas del cuadro: `IdTorneo`, `IdFederacion`, `Genero`, `Categoria`, `Cuadro` (`Final`, `Consola`, `Liguilla`, `Grupo…`), `Nivel`, `Avance` (ronda: 0 campeón, 1 final, 2 semis…), `Posicion`, `Pareja` (nº de pareja/equipo, 0 = vacía), `CDS` (cabeza de serie), `Letra` (previa), `Exento` (`E` = bye), `IdPartido` |
| `SFEP_Torneos_Cuadros_Nombres` | Nombre personalizado de un cuadro (`IdPrueba`, `Nivel`, `Categoria`, `Genero`, `Cuadro`, `Nombre`) |
| `SFEP_Torneos_Jugadores` | Jugadores de cada pareja en el cuadro: `Torneo` (= `IdTorneo`), `IdFederacion`, `NumPareja`, `Genero`, `Categoria`, `OrdenPareja` (1/2), `Jugador` (nombre), `IdFicha`, `IdInsc`, `Puntos` |
| `SFEP_Torneos_Equipos` | Equipos (torneos no de parejas): `Torneo`, `IdFederacion`, `NumEquipo`, `Equipo` |
| `SFEP_Torneos_Liguilla` | Clasificación de liguilla: `IdPrueba`, `Genero`, **`Categoría`** (con tilde), `Nivel`, `Posicion`, `Pareja` (texto), `Puntos`, `EG`, `EP`, `PG`, `PP`, `SetG`, `SetP`, `JG`, `JP` |
| `SFEP_Torneos_Horarios` | Horario de cada partido: `IdPrueba`, `IdPartido`, `Categoria`, `Cuadro`, `Avance`, `Genero`, `Posicion`, `Nivel`, `Dia` (fecha y hora), `Lugar`, `Pista`, `Visible`, `Obs`, `VS` (streaming), `Pareja1`, `Pareja2` (= `IdInsc`) |
| `SFEP_Torneos_Resultados` | Resultado de cada partido: `IdPrueba`, `IdPartido`, `Categoria`, `Genero`, `Nivel`, `Cuadro`, `Avance`, `Posicion`, `Resultado`, `GanaPareja1`/`GanaPareja2` (`S`/`N`), `ObsEquipo1`/`ObsEquipo2` |
| `SFEP_Torneos_Ligas` | Categorías de liga: `IdCat`, `Categoria` |
| `SFEP_Inscripciones` | Inscripción de pareja: `IdInsc`, `IdPrueba`, `Genero`, `Categoria`, `CatLiga`, `Borrado`, `FechaInscripcion`, `ModFecha`, `aleatorio` (código), `PtJug1/2`, `PtPareja`, `Jug1_/Jug2_` + `Licencia`, `Nombre`, `Apellido1`, `Apellido2`, `DNI`, `Telf`, `Email`, `FechaNac`; `idSunpadJug1/2`, `SunpadJug1/2`, `Wilcard_CS`, `Coach`, `PagoTPV`, `IDTPV` |
| `SFEP_Torneos_SorteoPrevias` | Orden de sorteo (`IdTorneo`, `Posicion`, `IdInsc`, `Genero`, `Categoria`, `Wildcard`, `Aleatorio`, …) |
| `JugadorUltimoAno` (vista), `SFEP_Licencia`, `SFEP_Fichas`, `SFEP_Clubes` | Federación de la licencia más reciente; datos de coach; nombre de club |

## La función `limpiar()`: variantes de este grupo

Comparada línea a línea (`diff`) con la de `provincias.asp` (variante A):

| Variante | Ficheros | Diferencia con la A |
|---|---|---|
| A | `ProximosPartidos`, `Inscritos`, `Listado_Inscritos`, `Listado_Eliminados`, `Coach_Autorizados` | — (idénticas) |
| **G** (nueva; la misma que `Cat_Visibles`) | `Cuadro`, `Partidos`, `WPT` | **Sin** `rtrim`/`ltrim` (no recorta espacios) y **sin** `&`→` AND `. Igual que la D pero sin el `&` final |
| **H** (nueva) | `Resultados`, `HorariosAct` | Es la C (recorta, `NULL`→`NULL`, `/` y `\`→`:`) **más** `&`→` AND `, y con los literales de tildes y de `´` **dobles-codificados** (el fichero se guardó mal: `Á` está escrito como 8 bytes basura). Como el fichero se interpreta en 1252, esas sustituciones **nunca coinciden**: no quita tildes, y `'` se cambia por una cadena basura (sigue protegiendo el SQL) |

En todas, las sustituciones en minúsculas (`CurDir`, `exists`, `script`, `http`, `style`) nunca coinciden porque el
texto ya está en mayúsculas. Consecuencia común: **todos los parámetros llegan en mayúsculas** (`Fase=Final` → `FINAL`,
`Genero=m` → `M`), y es lo que se devuelve donde se repite el parámetro (`"Fase"`, `Titulo_Cuadro`).

---

## `Cuadro` (`Cuadro.asp`) — cuadro de una categoría

### Parámetros
`Org_id`, `Secret_Key`, `id` (IdPrueba), `Nivel` (1–10, 21 previa, 31 pre-previa, 201/301/401/501 previas de 2ª–5ª),
`Genero` (`M`/`F`/`X`), `Categoria` (texto, o id de categoría de liga), `Fase` (`FINAL`, `CONSOLA`, `LIGUILLA`,
`GRUPO…`). Todos con `limpiar` (variante G: mayúsculas, sin recortar). Sin valores por defecto.

### Orden de comprobación (líneas 8–35)
Se evalúan **todas** y cada una **sobrescribe** `estado`; **gana la última que falla**:
1. Credenciales (siempre se ejecuta la consulta) → `001`
2. `id` vacío → `002`
3. `Nivel` vacío → `003`
4. `Genero` vacío → `004`
5. `Categoria` vacío → `005`
6. `Fase` vacío → `006`

Ej.: credenciales malas + sin `Fase` → `006`, no `001`. Con todo relleno y credenciales malas → `001`.

Después, solo si `estado="100"`:
7. ¿Existe el cuadro? (`sql_generado`, l. 38: `SFEP_Torneos` ⋈ `SFEP_Torneos_Cuadros` por `IdTorneo`+`IdFederacion`,
   `IdPrueba=id`, `Genero`, `Categoria`, `Cuadro=Fase`, `Nivel`) → sin filas: `046`. `id` o `Nivel` no numéricos →
   **500** (van sin comillas).
8. ¿Es visible? (l. 47–99): lee `SFEP_Torneos_Desglose` (`IdPrueba`, `Tipo=Categoria`, `Genero`). Según `Nivel`:
   1→`VerPrimera` (o `VerLiguilla` si `Fase="LIGUILLA"`), 2→`VerSegunda`/`VerLiguilla2`, 3→`VerTercera`/`VerLiguilla3`,
   4→`VerCuarta`/`VerLiguilla4`, 5→`VerQuinta`/`VerLiguilla5`, 6→`VerSexta`, 7→`VerSeptima`, 8→`VerOctava`,
   9→`VerNovena`, 10→`VerDecima`, 21→`VerPrevia`, 31→`VerPreprevia`. Si vale `"N"` → `047`.
   - Solo `Fase` exactamente `LIGUILLA` usa las columnas de liguilla; `GRUPO…` usa las de cuadro.
   - Niveles 201/301/401/501 (y cualquier otro) **no se comprueban**: siempre visibles.
   - **Sin fila en `Desglose`** → **500** (lee un campo con el recordset vacío).
   - `Nivel` es texto comparado con literales numéricos (`case 1`): VBScript convierte el texto a número al comparar con
     un literal, así que funciona (SUPUESTO; si no, nunca daría `047`).

Error: `{"result":"0NN", "data": []}` (exacto: `{"result":"006",` + espacio + `"data": []}`).

### Consultas (todas con `id`, `Nivel` sin comillas y `Genero`, `Categoria`, `Fase` con comillas)
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 107 | `SFEP_Torneos` por `IdPrueba` → `Liga`, `TipoTorneo` | |
| 2 | 109–179 | Comprobación de «espejo» (`Consola1…`) | **Código muerto**: compara `cuadro` (variable que no existe) con `"Final"` |
| 3 | 182–185 | Si `Liga="S"` y la categoría empieza por `1` o `2`: `SFEP_Torneos_Ligas.Categoria` por `IdCat=Categoria` (sin comillas) | Sin fila → **500**; `Categoria` tipo `1ABC` → **500** |
| 4 | 200 | `SFEP_Torneos_Cuadros_Nombres.Nombre` (`IdPrueba`, `Nivel`, `Categoria`, `Genero`, `Cuadro=Fase`) | |
| 5 | 241 | `SFEP_Torneos_Desglose.TextoCuadros` | Sin fila → **500** (l. 258) |
| 6 | 250 | `NumAvanceMax`: `MAX` de `Avance` (vía `GROUP BY … ORDER BY Avance DESC`, primera fila) en el cuadro `Final` si `Fase` es `FINAL`/`CONSOLA`, si no en `Fase` | Sin filas → 0 |
| 7 | 278/290/292 | Líneas del cuadro (ver abajo) | |
| 8 | 282 | Solo `CONSOLA`: `maxavancefinal` = mayor `Avance` del cuadro `Final` | |
| 9 | 301 | `maxavance` = mayor `Avance` del cuadro `Fase` (para `CONSOLA` mira `Cuadro='CONSOLA'`) | |
| 10 | 329 / 340 | **Por cada línea con pareja** (N+1): jugadores de la pareja (`SFEP_Torneos_Jugadores`, por `OrdenPareja`) o el equipo (`SFEP_Torneos_Equipos`) | Equipo sin fila → **500** |
| 11 | 368 | **Por cada línea** (N+1) en liguilla/grupo: nº de parejas distintas del grupo | Mismo resultado en todas las vueltas |
| 12 | 449 | **Por cada línea** (N+1) en previas: menor `Avance` del cuadro | |
| 13 | 512 | Cabezas de serie: `CDS` y `SUM(SFEP_Torneos_Jugadores.Puntos)` de las líneas con `Avance=maxavance`, `Cuadro=Fase2` (`Final` si `FINAL`/`CONSOLA`), `CDS<>''`, por `CDS` | |
| 14 | 515 | **Por cada cabeza de serie** (N+1): sus jugadores | **No filtra por `Cuadro`**: puede mezclar jugadores de otro cuadro con el mismo `Avance` y `CDS` |
| 15 | 542 | Solo liguilla/grupo: `SFEP_Torneos_Liguilla` (`IdPrueba`, `Genero`, `Categoría`, `Nivel`), por `Posicion` | No filtra por grupo: todas las liguillas del nivel |
| 16 | 571/574/576 | Horarios con `Visible='S'` | |
| 17 | 687/689 | Resultados | |

**Líneas del cuadro** (consulta 7), columnas `Avance, Posicion, Pareja, CDS, Letra, Exento`:
- `Fase` empieza por `LIG` o `GRU`: `Cuadro=Fase`, `ORDER BY Avance, Posicion` (**ascendente**).
- `Fase="CONSOLA"`: (`Cuadro='Consola'`) **o** (`Cuadro='Final'` y `Avance=maxavancefinal`, es decir, la primera ronda
  del cuadro final), `ORDER BY Avance DESC, Posicion`.
- Resto: `Cuadro=Fase`, `ORDER BY Avance DESC, Posicion` (de la primera ronda a la final y el campeón).

### Respuesta 100 — forma exacta
```
{"result":"100","Titulo_Cuadro":"…","Observaciones_Cuadro":"…","NumAvanceMax":n, "cuadro": [ … ],"Cabezas_Serie": [ … ],"Clasificacion": [ … ],"Horarios": [ … ],"Resultados": [ … ]}
```
(ojo a los espacios: `, "cuadro": [`, `"Cabezas_Serie": [`, `"Clasificacion": [`, `"Horarios": [`, `"Resultados": [`;
entre elementos `,{` sin espacio).

**`Titulo_Cuadro`** (texto, sin escapar), concatenación de:
1. Si `Liga="S"` y `Categoria` empieza por `1`/`2` → `RTRIM(SFEP_Torneos_Ligas.Categoria)`; si no → el parámetro
   `Categoria` (en mayúsculas, sin tildes, tal cual tras `limpiar`).
2. `Genero`: `M` → ` - MASCULINO`, `F` → ` - FEMENINO`, `X` → ` - MIXTO`; otro → nada.
3. Si hay fila en `SFEP_Torneos_Cuadros_Nombres` → ` - ` + `RTRIM(Nombre)`; si no, según `Nivel`: 1–10 →
   ` - Nª Categoría` (`1ª`…`10ª`), 21 → ` - CUADRO PREVIA`, 31 → ` - CUADRO PRE-PREVIA`, 201/301/401/501 →
   ` - PREVIA 2ª Categoría` … ` - PREVIA 5ª Categoría`; otro → nada.

**`Observaciones_Cuadro`**: `TextoCuadros` de `Desglose`. Vacío o NULL → `""`. Si no: se quitan las comillas `"`, y
luego `escape()` (propia del fichero, no la de VBScript) cambia **cada carácter de control (0x00–0x1F) y la `\` por sus
2 dígitos hexadecimales** (`\r` → `0D`, `\n` → `0A`, tab → `09`, `\` → `5C`); después `limpia2` borra las secuencias
`0D0A09` y luego `0D0A`. Resultado: los saltos CRLF desaparecen (las líneas quedan pegadas), un LF suelto queda como el
texto `0A`, un tab como `09`, una barra como `5C`; y cualquier `0D0A` escrito literalmente por el usuario también se
borra. JSON siempre válido.

**`NumAvanceMax`**: número (consulta 6).

**`cuadro[]`** — por cada línea, en este orden:
| Campo | Tipo | Cálculo |
|---|---|---|
| `Fase` | texto | `RTRIM(Fase)` del parámetro (MAYÚSCULAS), igual en todas las filas (también en las filas del `Final` que salen en `CONSOLA`) |
| `NumAvance` | número | `CInt(Avance)` |
| `Avance` | texto | Ver abajo |
| `Linea` | número | `Posicion` tal cual (NULL → `"Linea":,` JSON roto) |
| `CS` | texto | `RTRIM(CDS)` (NULL → `""`) |
| `Previa` | texto | Ver abajo |
| `Pareja` | texto | Ver abajo (sin escapar) |

- **`Pareja`**: se inicializa a `""` en cada línea.
  - `Pareja=0`: `"BYE"` si `RTRIM(Exento)="E"`; y si `RTRIM(Letra)<>""` → `"PREVIA " & RTRIM(Letra)` (la letra gana al
    BYE). Si nada, `""`.
  - Torneo `PAREJAS` (`RTRIM(TipoTorneo)="PAREJAS"`): jugadores de `SFEP_Torneos_Jugadores` (`NumPareja=Pareja`,
    `Genero`, `Categoria`) por `OrdenPareja`: el de `OrdenPareja=1` inicia la cadena, los demás se añaden con `/`
    (`"A/B"`, sin espacios, `Jugador` sin `RTRIM`). Si no hay `OrdenPareja=1`, empieza por `/`. Sin jugadores → `""`.
  - Otro tipo: `Equipo` de `SFEP_Torneos_Equipos` (`NumEquipo=Pareja`); **sin fila → 500**.
- **`Avance`** (texto): **no se reinicia entre filas**. `CInt(Avance)`: 0 `Campeón`, 1 `Final`, 2 `Semifinales`,
  3 `Cuartos`, 4 `Octavos`, 5 `16s`, 6 `32s`, 7 `64s`, 8 `128s`; otro valor → **se queda el de la fila anterior** (o el
  anterior a esa; en la primera fila, `""`).
  En liguilla/grupo (`Fase` empieza por `LIG`/`GRU`) se cuenta `cuan` = número de parejas distintas (incluida la 0 si
  la hay) del grupo, y se sobrescribe:
  - `cuan=3` → `"Jornada " & Avance` (cualquier avance).
  - `cuan=4` → avance 1–2 `Jornada 1`, 3–4 `Jornada 2`, 5–6 `Jornada 3`, 7–8 `Jornada 4`, 9–10 `Jornada 5`,
    11–12 `Jornada 6`.
  - `cuan=5` → igual por pares hasta 19–20 `Jornada 10`.
  - `cuan=6` → por tríos: 1–3 `Jornada 1`, 4–6 `Jornada 2`, 7–9 `Jornada 3`, 10–12 `Jornada 4`, 13–15 `Jornada 5`.
  - Otro `cuan`, o avance fuera de esos rangos → se queda el valor de la tabla de rondas (o el arrastrado).
- **`Previa`**: solo si `Nivel` ∈ {21, 31, 201, 301, 401, 501}: si el `Avance` de la línea es el **menor** del cuadro
  (la ronda que da acceso al cuadro final), la letra según `Posicion`: 1 `A`, 2 `B` … 16 `P`; posición > 16 → **se queda
  la letra de la fila anterior**. Si el avance no es el menor → `""`. Otros niveles → `""`.

**`Cabezas_Serie[]`** (consulta 13, por `CDS` texto ascendente — `"10"` va antes que `"2"`):
| Campo | Tipo | Cálculo |
|---|---|---|
| `Num_CS` | número | `CDS` **sin comillas** (es texto en la BD: si no es numérico → JSON roto) |
| `Pareja` | texto | Jugadores con `OrdenPareja=1` primero y `/` (consulta 14). **`pareja` no se reinicia**: si no hay jugador 1, arrastra la de la fila anterior + `/…` |
| `Puntos` | número | `formatnumber(SUM(Puntos),0)` → con separador de miles regional (`1234` → `1.234`); NULL → **500** (SUPUESTO) |

**`Clasificacion[]`** (solo liguilla/grupo; si no, `[]`):
`Posicion` (número tal cual), `Pareja` (texto tal cual, sin `RTRIM`), y con `formatnumber(…,0)`: `Puntos`,
`Partidos_ganados` (`PG`), `Partidos_perdidos` (`PP`), `Sets_ganados` (`SetG`), `Sets_perdidos` (`SetP`), `Dif_sets`
(`SetG-SetP`, puede ser negativo: `-3`), `Juegos_ganados` (`JG`), `Juegos_perdidos` (`JP`), `Dif_juegos` (`JG-JP`).
Cualquier NULL → **500** (SUPUESTO).

**`Horarios[]`** (`Visible='S'`):
- `LIG`/`GRU`: `Cuadro=Fase`, `ORDER BY Cuadro, Avance DESC, Posicion`.
- `CONSOLA`: (`Cuadro='Consola'`) o (`Cuadro='Final'` y `Avance=maxavancefinal`), `ORDER BY Avance DESC, Posicion`.
- Resto: `Cuadro=Fase`, `ORDER BY Cuadro, Avance DESC, Posicion`.

| Campo | Tipo | Cálculo |
|---|---|---|
| `fase` | texto | `RTRIM(Fase)` |
| `NumAvance` | número | `CInt(Avance)` |
| `avance` | texto | 1 `Final`, 2 `Semifinal` (¡no «Semifinales»!), 3 `Cuartos`, 4 `Octavos`, 5 `16s`, 6 `32s`, 7 `64s`, 8 `128s`; otro → arrastra el último valor (incluido el del bucle de `cuadro`). En liguilla/grupo: `"Partido " & CInt(Avance)` |
| `posicion` | número | `Posicion` tal cual |
| `lugar` | texto | `Lugar` sin `RTRIM` ni escapar (NULL → `""`) |
| `horario` | texto | `<díaSemana> <día> <Mes> - <HH:mm>`; si `Obs` no vacío, `<díaSemana> <día> <Mes> - <Obs>`. Día de la semana con `WeekDay` (domingo = 1): `Domingo`, `Lunes`, `Martes`, `Miercoles` (sin tilde), `Jueves`, `Viernes`, `Sábado`; día sin cero; mes: `Enero`…`Diciembre`. Ej.: `Sábado 6 Diciembre - 18:30`. `Dia` NULL → **500** |
| `streaming` | booleano | `true` si `VS="S"`, si no `false` |

**`Resultados[]`**:
- `CONSOLA`: (`Cuadro='Consola'`) o (`Cuadro='Final'` y `Avance='maxavancefinal'`, con comillas), `ORDER BY Avance DESC,
  Posicion`.
- Resto (también liguilla): `Cuadro=Fase`, `ORDER BY Avance, Cuadro, Posicion` (**ascendente**).

| Campo | Tipo | Cálculo |
|---|---|---|
| `fase` | texto | `RTRIM(Fase)` |
| `NumAvance` | número | `CInt(Avance)` |
| `avance` | texto | Igual que en horarios (`Semifinal`, arrastre, `Partido n` en liguilla) |
| `posicion` | número | `Posicion` |
| `gana` | número | 0; 1 si `GanaPareja1="S"`; 2 si `GanaPareja2="S"` (gana el 2 si ambos) |
| `resultado` | texto | `Resultado` quitando las subcadenas `y lesión` y `y abandono` (queda el espacio previo: `"6/4 y lesión"` → `"6/4 "`). NULL → `""` |
| `incidencia` | texto | Si `RTRIM(ObsEquipo1)<>""` → `ObsEquipo1` con `RTRIM` y sin `--`; si `ObsEquipo2` no vacío, lo sobrescribe. **No se reinicia entre filas**: un partido sin observaciones repite la incidencia del anterior. Inicial `""` |

### Ejemplo
```json
{"result":"100","Titulo_Cuadro":"ABSOLUTO - MASCULINO - 1ª Categoría","Observaciones_Cuadro":"","NumAvanceMax":2, "cuadro": [{"Fase":"FINAL","NumAvance":2,"Avance":"Semifinales","Linea":1,"CS":"1","Previa":"","Pareja":"JUGADOR A/JUGADOR B"},{"Fase":"FINAL","NumAvance":2,"Avance":"Semifinales","Linea":2,"CS":"","Previa":"","Pareja":"BYE"},{"Fase":"FINAL","NumAvance":1,"Avance":"Final","Linea":1,"CS":"1","Previa":"","Pareja":"JUGADOR A/JUGADOR B"}],"Cabezas_Serie": [{"Num_CS":1,"Pareja":"JUGADOR A/JUGADOR B","Puntos":1.250}],"Clasificacion": [],"Horarios": [{"fase":"FINAL","NumAvance":1,"avance":"Final","posicion":1,"lugar":"Pista central","horario":"Domingo 7 Diciembre - 18:30","streaming":false}],"Resultados": [{"fase":"FINAL","NumAvance":2,"avance":"Semifinal","posicion":1,"gana":1,"resultado":"6/4-6/3","incidencia":""}]}
```
(`"Puntos":1.250` es como sale `1250` con configuración española.)

### Bugs y riesgos
- 500: `id`/`Nivel` no numéricos (l. 38); sin fila en `Desglose` (l. 53–94 / 258); liga sin categoría (l. 185);
  equipo inexistente (l. 342); `Dia` NULL (l. 589); NULL en sumas/estadísticas (`formatnumber`, l. 532, 552–560).
- JSON roto: comillas o `\` en `Titulo_Cuadro` (`Nombre`), `Pareja`, `lugar`, `horario` (`Obs`), `resultado`,
  `incidencia`, `Clasificacion.Pareja`; NULL en `Linea`/`posicion`/`Posicion`; `Num_CS` no numérico;
  `Puntos` ≥ 1.000.000 con separador de miles.
- Datos arrastrados entre filas: `Avance`/`avance` (l. 346, 633, 698), `Previa` (l. 452), `pareja` de cabezas de serie
  (l. 517), `incidencia` (l. 731–736).
- N+1: hasta 3 consultas por línea del cuadro y 1 por cabeza de serie.
- Datos personales: nombres de jugadores (públicos en un cuadro). Sin DNI.
- Sin escrituras. No filtra por la federación de las credenciales.

---

## `Enfrentamientos` (`Partidos.asp`) — cuadro con ids

Copia de `Cuadro.asp` con estas diferencias (`diff` completo revisado); todo lo demás —parámetros, orden de
comprobación (`001`…`006`, última gana, `046`, `047`), consultas y cálculos— es **idéntico**:

| # | Línea | Diferencia con `Cuadro` |
|---|---|---|
| 1 | 181–187 | Si `Liga="S"`, **siempre** busca `SFEP_Torneos_Ligas` con `IdCat=Categoria` sin comillas: liga con categoría de texto (`ABSOLUTO`) → **500**; sin fila → **500** |
| 2 | 264 | `Observaciones_Cuadro` **sin** `escape`/`limpia2`: solo quita `"`. Un salto de línea o `\` en `TextoCuadros` → **JSON roto** |
| 3 | 304–307, 330–343 | Por línea: `idpareja` (= `NumPareja` del último jugador leído, o `NumEquipo`; 0 si no hay), `Licjug1`/`Licjug2` = `IdFicha` del jugador de `OrdenPareja=1` / del otro (0 si no hay) |
| 4 | 500–502 | En `cuadro[]`, entre `Previa` y `Pareja`: `"IdPareja":n,"Jug1_Lic":n,"Jug2_Lic":n` (números; `IdFicha` NULL → `"Jug1_Lic":,` JSON roto). **Pese al nombre, es el `IdFicha`, no la licencia** |
| 5 | 581–585 | Horarios del cuadro normal (no `LIG`/`GRU`/`CONSOLA`): si la federación de las credenciales es **1**, **no filtra `Visible='S'`** (ve horarios ocultos) |
| 6 | 667–669 | `horario` = `formatdatetime(Dia,2) & " - " & formatdatetime(Dia,4)` (`"07/12/2025 - 18:30"`) o `… & " - " & Obs`; sin día de la semana ni mes en texto (las variables se calculan pero no se usan) |
| 7 | 676–688 | En `Horarios[]`, tras `fase`: `"IdPartido":n` (`SFEP_Torneos_Horarios.IdPartido`, NULL → 0) |
| 8 | 748–762 | En `Resultados[]`, tras `fase`: `"IdPartido":n` (`SFEP_Torneos_Resultados.IdPartido`, NULL → 0) |
| 9 | — | No tiene `escape`/`limpia2`/`clone`…; `limpiar` variante G igual |

Orden de campos:
- `cuadro[]`: `Fase, NumAvance, Avance, Linea, CS, Previa, IdPareja, Jug1_Lic, Jug2_Lic, Pareja`.
- `Horarios[]`: `fase, IdPartido, NumAvance, avance, posicion, lugar, horario, streaming`.
- `Resultados[]`: `fase, IdPartido, NumAvance, avance, posicion, gana, resultado, incidencia`.

Ejemplo de línea: `{"Fase":"FINAL","NumAvance":1,"Avance":"Final","Linea":1,"CS":"1","Previa":"","IdPareja":7,"Jug1_Lic":123456,"Jug2_Lic":234567,"Pareja":"JUGADOR A/JUGADOR B"}`.

Riesgos añadidos: expone el `IdFicha` (identificador interno de persona) de cada jugador; la federación 1 ve horarios
no visibles; JSON roto con observaciones multilínea.

---

## `ProximosPartidos` (`ProximosPartidos.asp`) — partidos de un jugador

### Parámetros y orden
`licjugador` (con `limpiar` A; se compara con `SFEP_Torneos_Jugadores.IdFicha`, **no** con la licencia).
1. Credenciales → `final("001")` (existe y corta).
2. `licjugador` vacío → `final("002")`.
Error: `{"result":"001", "Partidos": []}`. `licjugador` no numérico → **500**.

### Consultas
`fehatope = DateAdd("m", -48, Now())` → **hace 4 años**: pese al nombre, devuelve partidos **pasados y futuros** de los
últimos 48 meses. Se concatena como texto con un **espacio delante** (`Dia>' 30/11/2022 10:15:00'`): el formato
depende de la configuración regional de ASP y la conversión, del idioma/`DATEFORMAT` del login de SQL Server
(si es `mdy`, un día > 12 da error **500** o fechas mal interpretadas).

Dos consultas, mismas columnas, `SFEP_Torneos_Jugadores` ⋈ `SFEP_Torneos_Horarios` ⋈ `SFEP_Torneos`, `TipoTorneo='PAREJAS'`,
`GROUP BY` todas las columnas, `HAVING Dia > fehatope AND Visible='S' AND IdFicha=licjugador`:
1. (l. 26) jugador en `Pareja2` (`IdInsc = Horarios.Pareja2`, `Pareja2>0`).
2. (l. 158) jugador en `Pareja1` (`IdInsc = Horarios.Pareja1`, `Pareja1>0`).
**Sin `ORDER BY`**: el orden es el que devuelva SQL Server. Primero todos los de la consulta 1, luego los de la 2.

Por cada fila (N+1, hasta 2 consultas más):
- `Lugar`: si `RTRIM(Lugar)` vacío o NULL → `SFEP_Clubes.Club` con `IdClub='<SFEP_Torneos.Club>'` (con comillas;
  sin fila → `""`; sin `RTRIM`). Si no → `RTRIM(Lugar)`.
- `Oponente`: la inscripción contraria (`SFEP_Inscripciones` por `IdInsc` = la otra pareja):
  `Jug1_Nombre & " " & Jug1_Apellido1 & "-" & Jug2_Nombre & " " & Jug2_Apellido1` (sin `RTRIM`); sin fila → `""`.

### Respuesta 100
`{"result":"100","Partidos": [{"idCompeticion":n,"Nombre":"…","RondaActual":"…","Fecha":"dd/MM/yyyy","Hora":"HH:mm","Lugar":"…","Pista":"…","Oponente":"…"}]}`
(sin espacio antes de `"Partidos"` en la 100; con espacio en los errores).
- `idCompeticion`: `IdPrueba` (número). `Nombre`: `RTRIM(Torneo)`. `Fecha`/`Hora`: `formatdatetime(Dia,2)` /
  `(Dia,4)`. `Pista`: `RTRIM(Pista)` (NULL → `""`).
- `RondaActual` (**no se reinicia entre filas ni entre las dos consultas**):
  - Si `Cuadro` empieza por `Gru` o `Lig` (**distingue mayúsculas**): `Cuadro` (sin `RTRIM`) + por `Nivel`:
    2–5 → ` Nª Categoría`; otro → nada.
  - Si no: `Avance` 1 `Final`, 2 `Semifinal`, 3 `Cuartos`, 4 `Octavos`, 5 `16s`, 6 `32s`, 7 `64s` (otro → **arrastra el
    texto completo anterior**, que luego se vuelve a sufijar: `"Final 1ª Categoría 1ª Categoría"`); después
    `RTRIM(Cuadro)`: `Final` → nada, `Consola` → ` consolación`, otro → ` ` + cuadro; después `Nivel`: 1–10 →
    ` Nª Categoría`, 21 ` Previa`, 31 ` Pre-Previa`, 201/301/401/501 ` Previa Nª Categoría`.
  - Ej.: `"Cuartos 1ª Categoría"`, `"Final consolación 2ª Categoría"`, `"Grupo A 3ª Categoría"`.

### Riesgos
- Regional/fechas (l. 22, 26, 158); `licjugador` texto → 500; `Avance`/`Nivel` NULL → 500 (`CInt`).
- JSON roto: comillas en `Nombre`, `Lugar`, `Oponente`, `Pista`.
- Cualquier integrador consulta el calendario de cualquier jugador por su `IdFicha` (y los nombres de sus rivales).
- Variable `RondaActual` arrastrada (l. 85, 207).

---

## `Inscritos` (`Inscritos.asp`) — parejas inscritas

### Parámetros y orden
`id`, `Categoria`, `Genero` (`limpiar` A).
1. Credenciales → `fallo("001")`. 2. `id` vacío → `002`. 3. `Categoria` vacía → `002`. 4. `Genero` vacío → `002`.
Error: `{"result":"00N", "Inscritos": []}`.

### Consulta (l. 34–38)
- Si `Categoria` empieza por `A`, `B`, `I`, `C`, `J` o `P` (absoluto, benjamín, infantil, cadete, junior, pre…):
  `SFEP_Inscripciones.*` con `IdPrueba=id`, `Genero='…'`, `Categoria='…'`, `Borrado='N'`, `ORDER BY PtPareja DESC`.
- Si no (categoría de liga): `IdPrueba=id`, `Borrado='N'`, `CatLiga=Categoria` **sin comillas** y **sin filtrar
  `Genero`**. `Categoria` de texto (`VETERANOS`, `SUB23`, `MASTER`…) → **500**.
- Por cada fila (N+1, **2 consultas**): federación de cada jugador = `SFEP_Federaciones.Abreviatura` de la licencia del
  último año (`JugadorUltimoAno` ⋈ `SFEP_Licencia` por `Tipo`, `Año`, `IdLicencia` ⋈ `SFEP_Federaciones`). Sin fila → `"-"`.
  `Jug1_Licencia`/`Jug2_Licencia` NULL → SQL roto → **500**.

### Respuesta 100
`{"result":"100", "Inscritos": [{"Numero":n,"Fecha":"dd/MM/yyyy","Jug1":"…","Jug1_Ranking":x,"Jug1_IdSunpad":n,"Jug1_Fed":"…","Jug2":"…","Jug2_Ranking":x,"Jug2_IdSunpad":n,"Jug2_Fed":"…","Puntos":n}]}`
| Campo | Tipo | Cálculo |
|---|---|---|
| `Numero` | número | `IdInsc` |
| `Fecha` | texto | `formatdatetime(FechaInscripcion,2)` (NULL → 500, SUPUESTO) |
| `Jug1` | texto | `Jug1_Apellido1 & ", " & Jug1_Nombre` (sin `RTRIM`; solo primer apellido) |
| `Jug1_Ranking` | número o `null` | `SunpadJug1` NULL/vacío → `null`; si no `FormatNumber(SunpadJug1/100, 2)` con `,`→`.` (`345` → `3.45`; ≥ 100000 → `1.234.56`, **JSON roto**) |
| `Jug1_IdSunpad` | número o `null` | `idSunpadJug1` tal cual sin comillas (si es texto no numérico → JSON roto) |
| `Jug1_Fed` | texto | Abreviatura o `-` |
| `Jug2` | texto | `"Busca Pareja"` si `CLng(Jug2_Licencia)=0`; si no como `Jug1`. `Jug2_Licencia` NULL → **500** (`CLng(Null)`) |
| `Jug2_Ranking`, `Jug2_IdSunpad` | número o `null` | `null` si `Jug2_Licencia=0`; si no, como el 1 |
| `Jug2_Fed` | texto | Con licencia 0, la consulta no encuentra nada → `-` |
| `Puntos` | número o `null` | `PtPareja` tal cual (decimal → coma en es-ES → JSON roto) |

Riesgos: nombres de menores (categorías infantiles) a cualquier integrador; ids de Sunpad (plataforma externa);
comillas en nombres → JSON roto; N+1.

---

## `Listado_Insc` (`Listado_Inscritos.asp`) — inscritos con datos personales

### Parámetros y orden
`id` (obligatorio), `Categoria`, `Genero` (opcionales: las comprobaciones de vacío están **comentadas**), `limpiar` A.
1. Credenciales → `fallo("001")`. 2. `id` vacío → `002`. Error: `{"result":"00N", "Listado": []}`.
3. `SFEP_Torneos` por `IdPrueba=id`: **no existe → 500** (l. 35). `cerrado` = `"SI"` salvo que
   `FechaInscripcion > Now()` (NULL o vacío → `"SI"`).

### Consultas
- **Federación 1004** (`CInt(rs_secret("IdFederacion"))=1004`):
  - Inscripción cerrada: primero el sorteo (l. 48): `SFEP_Torneos_SorteoPrevias.*` ⋈ `SFEP_Inscripciones` por `IdInsc`,
    `SorteoPrevias.IdTorneo=id`, `ORDER BY Genero, Categoria, Posicion` (sin `Borrado`, **ignora `Categoria`/`Genero`**).
    Si no hay sorteo: `SFEP_Inscripciones.*` con `IdPrueba=id`, `Borrado='N'`, **sin orden y sin filtros**.
  - Abierta: `SFEP_Inscripciones.*` `IdPrueba=id`, `Borrado='N'`, filtros opcionales `Categoria='…'`, `Genero='…'`,
    `ORDER BY ptPareja DESC`.
- **Resto**: `SFEP_Inscripciones.*`, `IdPrueba=id`, `Borrado='N'`, filtros opcionales, `ORDER BY Categoria, Genero, PtPareja DESC`.
- Por fila (N+1): federación de cada jugador (igual que `Inscritos`, 2 consultas); y para 1004, `SFEP_Torneos_Desglose`
  de su género/categoría (o, si no hay, `Tipo='ABSOLUTO'`; si tampoco → **500**).

### Respuesta 100
`{"result":"100", "Listado": [{…}]}` con, por fila y en este orden:
`IdInsc` (número), `Fecha` (texto: `formatdatetime(FechaInscripcion,2) & " " & formatdatetime(…,4)`, `"07/11/2025 10:32"`),
`Jug1_Lic` (texto, licencia **entre comillas**), `Jug1` (`Apellido1, Nombre`), `Jug1_Pt` (número; NULL/vacío → 0),
**`Jug1_dni`**, **`Jug1_telefono`** (`Jug1_Telf`), **`Jug1_email`**, **`Jug1_FechaNac`** (todos texto con `RTRIM`; NULL →
`""`; si `FechaNac` es fecha, `RTRIM` la convierte con el formato regional, SUPUESTO), `Jug1_Fed`, y lo mismo para el 2:
`Jug2_Lic`, `Jug2`, `Jug2_Pt`, `Jug2_dni`, `Jug2_telefono`, `Jug2_email`, **`Jug2_Fechanac`** (`n` minúscula),
`Jug2_Fed`; después `Puntos` (`ptpareja` tal cual: NULL → `"Puntos":,` **JSON roto**), `Categoria` y `Genero` (`RTRIM`), y:
- federación 1004: `CodigoInsc` (`RTRIM(aleatorio)`), `orden` (**texto**: `"1"`, `"2"`…), `cuadro` (texto), `wc`
  (`"SI"` si `RTRIM(Wildcard)="S"`, si no `"NO"`);
- resto: `CodigoInsc` como último campo.

Para `jug2` no hay «Busca Pareja»: sale `", "` si no hay jugador 2.

**Cálculo de `orden` y `cuadro` (solo 1004)**:
- `pos` empieza en 1 y suma 1 por fila. El código intenta reiniciarlo al cambiar de género, pero compara el género
  consigo mismo (l. 96–97): **nunca se reinicia** (cuenta seguida entre géneros y categorías).
- Con la fila de `Desglose`: `p1 = Cat1 − Cat1Byes − Cat1Letras`; `p21 = CatPrevia − CatPreviaByes − CatPreviaLetras`;
  `p31 = CatPrePrevia − CatPrePreviaByes`; `pN = CatN − CatNByes` (N = 2…10). Cualquier NULL → **500** (`CInt`).
- Reglas, aplicadas en orden (cada una sobrescribe `cuadro`; **`cuadro` no se reinicia entre filas**):
  1. `pos ≤ p1` → `"Cuadro Final"` si `p21 > 0`, si no `"Primera"`.
  2. `p1 < pos ≤ p1+p21` → `"Previa"`. `total = p1`, y si `p21 > 0`, `total = p1+p21`.
  3. Si `p31 > 0`: `p1+p21 < pos ≤ p1+p21+p31` → `"Pre-Previa"`; `total = p1+p21+p31`.
  4. `total < pos ≤ total+p2` → `"Segunda"`; `total += p2`. Igual con `p3` `"Tercera"`, `p4` `"Cuarta"`, `p5` `"Quinta"`.
  5. `total < pos ≤ total+p5` (**bug: usa `p5`, no `p6`**) → `"Sexta"`; `total += p6`.
  6. `p7` → `"Séptima"`, `p8` → `"Octava"`. `p9`, `p10` se calculan y no se usan.
  7. Si `pos` supera todo → se queda el `cuadro` de la fila anterior.

### Riesgos
- ⚠️ **Datos personales**: DNI, teléfono, email y fecha de nacimiento de **ambos jugadores** (l. 218–221, 226–229) de
  **cualquier torneo**, a **cualquier** integrador con credenciales (no se comprueba que el torneo sea de su federación).
  Incluye menores.
- 500: torneo inexistente (l. 35); `id` no numérico; licencia NULL (l. 195/202); `Desglose` ausente o con NULL (1004).
- JSON roto: comillas/`\` en nombres, emails, teléfonos; `Puntos` NULL; `Jug1_Pt`/`Puntos` decimales.
- `pos` que no se reinicia y regla «Sexta» mal calculada (l. 97, 164).

---

## `Listado_Eliminados` (`Listado_Eliminados.asp`) — inscripciones borradas

### Parámetros y orden (estados en **texto**)
`idtorneo` (`limpiar` A).
1. Credenciales → `"Error de autentificación"`. 2. `idtorneo` vacío → `"Selecciona un torneo"`.
3. Sin filas → `"No hay inscripciones eliminadas"`. 4. Correcto → `"OK"`.
Error: `{"result":"…", "Eliminados": []}`. `idtorneo` no numérico → **500**.

### Consulta
`SFEP_Inscripciones.*` con `IdPrueba=idtorneo`, `Borrado='S'`, `ORDER BY FechaInscripcion DESC`.

### Respuesta OK
`{"result":"OK", "Eliminados": [{"Numero":n,"aleatorio":"…","FechaInscr":"dd/MM/yyyy","FechaEliminacion":"dd/MM/yyyy","Jug1":"…","Jug2":"…","IdTPV":"…","Pagado":"SI|NO"}]}`
- `Numero` = `IdInsc`; `aleatorio` con `RTRIM`; `FechaInscr` = `formatdatetime(FechaInscripcion,2)`;
  `FechaEliminacion` = `formatdatetime(ModFecha,2)` (la última modificación, no necesariamente el borrado; NULL →
  **500**, SUPUESTO); `Jug1`/`Jug2` = `Apellido1, Nombre`; `IdTPV` = `IDTPV` **sin `RTRIM`** si no está vacío, si no
  `""`; `Pagado` = `"SI"` si `PagoTPV="0000"` (código de respuesta del TPV), si no `"NO"`.

Riesgos: expone identificadores de operación de pago (`IdTPV`) y si se pagó, de cualquier torneo; comillas → JSON roto.

---

## `Coach_Autorizados` (`Coach_Autorizados.asp`) — técnicos acreditados

### Parámetros y orden (lo que pretende / lo que pasa)
`idtorneo` (`limpiar` A).
1. `idtorneo` vacío → prepara `"Código del torneo no seleccionado"` en una variable que **nunca se escribe** y sigue.
2. Credenciales malas → llama a `final("Error de autentificación")`, que escribe `{"result":"Error de autentificación", "Coach": [`
   y recorre `rs_coach`, **que aún no existe** → **error 500**.
3. `SFEP_Torneos` por `IdPrueba=idtorneo` (se ejecuta **siempre**, aunque falle 1): vacío o texto → SQL roto → **500**.
4. Torneo inexistente → `final("No existe el torneo seleccionado")` → mismo problema → **500**.
5. Coaches: sin filas → `{"result":"No hay coach acreditados", "Coach": []}`; con filas → `"OK"`.

En la práctica las únicas respuestas JSON son `OK` y `No hay coach acreditados`; todo lo demás es 500.

### Consulta
`SFEP_Inscripciones` ⋈ `SFEP_Licencia` (`Coach = IdLicencia`) ⋈ `SFEP_Fichas` (`IdFicha`), con `IdPrueba=idtorneo`,
`Coach<>0`, `Tipo='T'`, `Año='<SFEP_Torneos.Año>'` (con comillas; NULL → ninguna fila), `Tramitado='S'`,
`GROUP BY NombreCompleto, IdLicencia ORDER BY IdLicencia`. **No filtra `Borrado`**: salen coaches de inscripciones
eliminadas.

### Respuesta OK
`{"result":"OK", "Coach": [{"numlicencia":n,"coach":"…"}]}` — `numlicencia` número, `coach` = `NombreCompleto` sin
`RTRIM` ni escapar.

---

## Ficheros sin ruta pública: `Resultados.asp`, `HorariosAct.asp`, `WPT.asp`

En `web.config` **no hay** regla `^API/Produccion/Resultados`, `…/HorariosAct` ni `…/WPT` (ni otra cuyo prefijo los
capture). Solo serían accesibles llamando al `.asp` directamente (`/API/Produccion/Resultados.asp`, etc.), si el
fichero está desplegado. Los tres leen un **JSON del cuerpo** (`Request.BinaryRead` + `json2.asp`) y **escriben**:

| Fichero | Para qué | Escritura | Respuesta |
|---|---|---|---|
| `Resultados.asp` | Grabar el resultado de un partido (`idprueba`, `idpartido`, `idpareja1/2`, `ganapareja1/2`, sets, `obspareja1/2`, `obs`). Construye el texto del resultado (`6/4-6/3`, `W.O.`, `W.O. Avisado`…, `y lesión`, `Doble W.O.`…) | `INSERT` (l. 210) o `UPDATE` (l. 212) de `SFEP_Torneos_Resultados`, `QuienMod=48` | `{"result":"100", "data": {}}`; errores `001`/`002` |
| `HorariosAct.asp` | Grabar el horario de un partido (`idprueba`, `categoria`, `nivel`, `genero`, `avance`, `posicion`, `cuadro`, `dia`, `mes`, `ano`, `hora`, `minuto`, `lugar`, `visible`) y el texto del enfrentamiento | `DELETE` (l. 226–227) + `INSERT` (l. 238–240) en `SFEP_Torneos_Horarios` | Igual |
| `WPT.asp` | Crear una inscripción de pareja (comprueba licencias, edad, sanciones, coincidencias de fechas, ranking) | `INSERT` en `SFEP_Inscripciones` (l. 315–316) con nombre, DNI, fecha de nacimiento, teléfono y email | `{"resultado":"100","descripcion":"OK","codigoInscripcion":"…"}` o `{"resultado":"0NN","descripcion":"…"}` |

Problemas: los valores del JSON **no pasan por `limpiar`** y se concatenan en el SQL (**inyección SQL** para cualquier
integrador con credenciales; el filtrado de IIS solo mira la query string). `Resultados.asp` usa `posicion` sin
asignarla, así que el `INSERT` sale con `, ,` → **500** (solo funciona el `UPDATE`). `Resultados.asp` y
`HorariosAct.asp` empiezan con un salto de línea **antes** de `<%@ … %>` y están en 1252 (posible error ASP 0140,
SUPUESTO) y leen `Org_id` con `request()` antes de `BinaryRead`: si las credenciales no van en la query string, ASP
lee `Request.Form` y el `BinaryRead` posterior falla (**500**). `Resultados.asp` línea 15: **comentario con datos
personales reales de ejemplo** (licencia, teléfono, fecha de nacimiento, domicilio, email) — no se copian aquí. No hay
claves escritas en ninguno de los 10 ficheros revisados. Se migrarán con las escrituras, no en esta fachada.

---

## Esquema de pruebas (tipos SUPUESTOS a partir del uso)

| Tabla | Columnas (tipo SUPUESTO) |
|---|---|
| `SFEP_Federaciones` | `IdFederacion int`, `Org_id varchar(50)`, `Secret_Key varchar(100)`, `Abreviatura varchar(10)` |
| `SFEP_Torneos` | `IdPrueba int`, `IdTorneo int`, `IdFederacion int`, `Torneo varchar(200)`, `Liga char(1)`, `TipoTorneo char(20)`, `Club varchar(20)`, `FechaInscripcion datetime NULL`, `FechaFin datetime`, `Año varchar(4)` o `int` |
| `SFEP_Torneos_Desglose` | `IdPrueba int`, `Tipo varchar(50)`, `Genero char(1)`, `VerPrimera`…`VerDecima`, `VerLiguilla`, `VerLiguilla2…5`, `VerPrevia`, `VerPreprevia` `char(1)`, `Bloqueado char(1)`, `TextoCuadros nvarchar(max) NULL`, `Cat1…Cat10`, `Cat1Byes…Cat10Byes`, `Cat1Letras`, `CatPrevia`, `CatPreviaByes`, `CatPreviaLetras`, `CatPrePrevia`, `CatPrePreviaByes` `int` |
| `SFEP_Torneos_Cuadros` | `IdTorneo int`, `IdFederacion int`, `Genero char(1)`, `Categoria varchar(50)`, `Cuadro varchar(30)`, `Nivel int`, `Avance int`, `Posicion int`, `Pareja int`, `CDS varchar(5)`, `Letra char(2) NULL`, `Exento char(1) NULL`, `IdPartido int NULL` |
| `SFEP_Torneos_Cuadros_Nombres` | `IdPrueba int`, `Nivel int`, `Categoria varchar(50)`, `Genero char(1)`, `Cuadro varchar(30)`, `Nombre char(100)` |
| `SFEP_Torneos_Jugadores` | `Torneo int`, `IdFederacion int`, `NumPareja int`, `Genero char(1)`, `Categoria varchar(50)`, `OrdenPareja int`, `Jugador varchar(150)`, `IdFicha int`, `IdInsc int`, `Puntos int` |
| `SFEP_Torneos_Equipos` | `Torneo int`, `IdFederacion int`, `NumEquipo int`, `Equipo varchar(150)` |
| `SFEP_Torneos_Liguilla` | `IdPrueba int`, `Genero char(1)`, `Categoría varchar(50)`, `Nivel int`, `Posicion int`, `Pareja varchar(150)`, `Puntos`, `EG`, `EP`, `PG`, `PP`, `SetG`, `SetP`, `JG`, `JP` `int` |
| `SFEP_Torneos_Horarios` | `IdPrueba int`, `IdPartido int NULL`, `Categoria varchar(50)`, `Cuadro varchar(30)`, `Avance int`, `Genero char(1)`, `Posicion int`, `Nivel int`, `Dia datetime`, `Lugar varchar(100) NULL`, `Pista char(20) NULL`, `Visible char(1)`, `Obs varchar(100) NULL`, `VS char(1)`, `Pareja1 int`, `Pareja2 int` |
| `SFEP_Torneos_Resultados` | `IdPrueba int`, `IdPartido int NULL`, `Categoria varchar(50)`, `Genero char(1)`, `Nivel int`, `Cuadro varchar(30)`, `Avance int`, `Posicion int`, `Resultado varchar(100) NULL`, `GanaPareja1 char(1)`, `GanaPareja2 char(1)`, `ObsEquipo1 char(20) NULL`, `ObsEquipo2 char(20) NULL` |
| `SFEP_Torneos_Ligas` | `IdCat int`, `Categoria char(50)` |
| `SFEP_Inscripciones` | `IdInsc int`, `IdPrueba int`, `Genero char(1)`, `Categoria varchar(50)`, `CatLiga int NULL`, `Borrado char(1)`, `FechaInscripcion datetime`, `ModFecha datetime NULL`, `aleatorio char(40)`, `PtJug1 int NULL`, `PtJug2 int NULL`, `PtPareja int NULL`, `Jug1_Licencia int`, `Jug1_Nombre`, `Jug1_Apellido1`, `Jug1_Apellido2` `varchar(50)`, `Jug1_DNI char(15)`, `Jug1_Telf char(20)`, `Jug1_Email char(100)`, `Jug1_FechaNac datetime` (o texto), ídem `Jug2_*`, `idSunpadJug1 int NULL`, `idSunpadJug2 int NULL`, `SunpadJug1 int NULL`, `SunpadJug2 int NULL`, `Wilcard_CS char(2) NULL`, `Coach int`, `PagoTPV char(4) NULL`, `IDTPV char(20) NULL` |
| `SFEP_Torneos_SorteoPrevias` | `IdTorneo int`, `Posicion int`, `IdInsc int`, `Genero char(1)`, `Categoria varchar(50)`, `Wildcard char(1)`, `Aleatorio char(40)` |
| `SFEP_Licencia` | `IdLicencia int`, `IdFicha int`, `Tipo char(1)`, `Año int`/`char(4)`, `Federacion int`, `Tramitado char(1)` |
| `SFEP_Fichas` | `IdFicha int`, `NombreCompleto varchar(200)` |
| `JugadorUltimoAno` (vista) | `LicenciaJugador int`, `Tipo char(1)`, `Ano int` |
| `SFEP_Clubes` | `IdClub varchar(20)`, `Club varchar(150)` |

Casos de prueba imprescindibles: NULL en `Posicion`/`IdPartido`/`PtPareja`/`TextoCuadros`; avances fuera de 0–8;
liguillas de 3–6 parejas; previas con >16 posiciones; `TextoCuadros` con CRLF, LF, tab, `\` y `"`; sumas ≥ 1000;
`Jug2_Licencia=0`; credencial de federación 1 y 1004; torneo `Liga='S'` con categoría numérica y de texto.

---

## Propuesta de endpoints nuevos (`/api/v1/competicion/…`)

Datos sin `limpiar`, textos escapados, números como números, fechas ISO 8601, `null` para ausentes, sin arrastres
entre filas, una consulta por bloque (sin N+1) y **sin DNI, teléfono, email ni fecha de nacimiento**:

| Endpoint | Cubre |
|---|---|
| `GET /api/v1/competicion/torneos/{idPrueba}/cuadros/{categoria}/{genero}/{nivel}/{fase}` | `Cuadro` + `Enfrentamientos`: título, observaciones, rondas (`avance` numérico + etiqueta), líneas con `idPareja` y jugadores (nombre, sin `IdFicha`), cabezas de serie, clasificación, `partidos` (horario ISO, lugar, pista, streaming, resultado, ganador, incidencia, `idPartido`). Respeta la visibilidad de `Desglose` y `Visible` para todos |
| `GET /api/v1/competicion/torneos/{idPrueba}/inscritos?categoria=&genero=` | `Inscritos` (pública): parejas, puntos, federación de cada jugador, ranking |
| `GET /api/v1/competicion/torneos/{idPrueba}/inscripciones?estado=activas|eliminadas` | `Listado_Insc` y `Listado_Eliminados` **solo para la federación organizadora** (autorización por federación), con código de inscripción, orden y cuadro asignado; pagos como estado, sin `IdTPV`; datos de contacto solo con un permiso explícito |
| `GET /api/v1/competicion/torneos/{idPrueba}/coaches` | `Coach_Autorizados` (solo inscripciones no borradas) |
| `GET /api/v1/competicion/jugadores/{licencia}/partidos?desde=&hasta=` | `ProximosPartidos` por **licencia** (no `IdFicha`), rango explícito (por defecto, desde hoy), ordenado por fecha |

### Hecho (04/12/2026): inscritos y cuadros de la cara nueva

En lugar de un endpoint por cuadro, la web pide de una vez todo lo de un torneo:

- `GET /api/v1/competicion/torneos/{id}/inscritos` → `{ idTorneo, categorias: [{ categoria, genero, nombre, parejas:
  [{ idPareja, puntos, jugadores: [{ nombre, federacion, ranking, puntos }] }] }] }`. Inscripciones no borradas de un
  torneo visible (404 si no existe, está borrado o no es visible). Visibilidad de `Camp_Parejas`: solo los géneros con
  alguna fila del desglose `Visible='S'` y las categorías del desglose no borradas (en modalidad `ABSOLUTO`, todas las
  del género, como `Camp_Parejas_Inscritos`); las de una categoría de liga, con su nombre. Nombre = `Nombre Apellido1
  Apellido2`; licencia del jugador 2 a 0 o NULL → un solo jugador («Busca Pareja»). Parejas de más a menos `PtPareja`
  (luego por fecha de inscripción). `ranking` siempre `null` (la inscripción no guarda la posición; el Sunpad es de una
  plataforma externa y no se publica). La consulta **no lee** DNI, teléfono, email, nacimiento ni pagos.
- `GET /api/v1/competicion/torneos/{id}/cuadros` → `[{ categoria, genero, nivel, fase, titulo, observaciones, rondas:
  [{ avance, nombre, partidos: [{ idPartido, posicion, pareja1, pareja2, ganador, resultado, horario, lugar, pista,
  streamingUrl, streaming, incidencia }] }], campeon, finalista }]`, pareja = `{ idPareja, jugadores, cabezaDeSerie }`.
  - Todos los cuadros (categorías, géneros, niveles, previas, consolaciones y grupos) en el orden de `SFEP_Categorias` y
    `SFEP_Torneos_OrdenCuadros`. Se ocultan: todos si `SFEP_Torneos.VerCuadros='N'`; los de una categoría y género si su
    desglose tiene `VerCuadros='N'`; un cuadro si su columna `Ver…` de nivel (la misma regla que `Cuadro`) o su
    `Ver<Grupo>` vale `N`; las consolaciones espejo (`Consola…=1`, como `Cat_Visibles`). Sin desglose, se muestra.
  - Partido `posicion p` de la ronda `avance a` = líneas `2p-1` y `2p` de esa ronda (así los pintan `Cuadro*.asp`), con el
    horario y el resultado de `(a, p)`. Plaza libre: `jugadores = ["PREVIA A"]` o `["BYE"]` con `idPareja = null`.
  - Eliminatorias: rondas de la primera a la final; `campeon` = línea de avance 0 y `finalista` la otra de la final.
  - Liguillas y grupos: **cada grupo es un cuadro** (`fase` = su nombre, p. ej. `GrupoA`), con una ronda por partido
    (`avance` ascendente) llamada «Jornada n» según la regla de `Cuadro` (3–6 parejas) o «Partido n»; sin campeón. La
    clasificación (`SFEP_Torneos_Liguilla`) no se incluye todavía.
  - Solo horarios `Visible='S'`; `horario` con el desfase de Madrid de ese día; `Obs` del horario no se devuelve.
    `streamingUrl` siempre `null`: la BD solo guarda si se retransmite (`VS`), que sale en `streaming`.
  - `resultado` tal cual (sin quitar «y lesión»); `ganador` 2 si `GanaPareja2='S'`, 1 si `GanaPareja1='S'`;
    `incidencia` = `ObsEquipo2` o `ObsEquipo1` sin `--`. Nada se arrastra de un partido a otro.

**Columnas `Id` que la BD real no tiene.** El esquema de pruebas añadió una clave `Id IDENTITY` a casi todas las tablas
y varias consultas desempatan por ella, pero el SQL de la web y de la API antigua solo usa `Id` en
`SFEP_Torneos_OrdenCuadros` (y en tablas de otros módulos): `SFEP_Torneos_Jueces` usa `IdJuez`, `SFEP_Torneos_Adjuntos`
`IdArchivo` y el resto (`Desglose`, `Cuadros`, `Cuadros_Nombres`, `Jugadores`, `Equipos`, `Liguilla`, `Horarios`,
`Resultados`, `Licencia`…) no tiene ninguna. Era la causa del 500 de `/api/v1/competicion/torneos/{id}` (corregido). Las
consultas nuevas no usan `Id`. **Pendiente** de comprobar con el esquema real las de la fachada Legacy que aún lo usan
(`CuadrosRepository`, `CuadrosJugadorRepository`, `DatosTorneoRepository.CuadrosAsync`/`DesglosesAsync`,
`EliminatoriasLigaRepository`, `LigasRepository`, `PartidosJugadorRepository`, `LicenciasRepository`,
`CompeticionRepository.FederacionDeJugadorAsync`, `RankingsRepository`).

## Compatibilidad de la BD real (4 de diciembre de 2026)

La base de datos de producción está en **nivel de compatibilidad 100 (SQL Server 2008)**: `TRY_CONVERT`, `TRY_CAST` y
`TRY_PARSE` no existen ahí («'TRY_CONVERT' no es un nombre de función integrada reconocido», error 195), aunque el
servidor sí admita `OFFSET/FETCH`. Era la causa real del 500 de la ficha, inscritos y cuadros. Las conversiones
tolerantes se escriben con `CASE` + `LIKE`/`ISDATE` (y la conexión fija `SET DATEFORMAT dmy` para que `ISDATE` valide
igual que el estilo 103). No usar funciones `TRY_*` en SQL nuevo.
