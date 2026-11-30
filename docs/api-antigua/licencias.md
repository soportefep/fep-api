# API antigua · Licencias (lectura)

> **Estado (30/11/2026)**
>
> | Operación | Estado |
> |---|---|
> | `Datos_Ficha` (`Ficha.asp`) | ✅ Fachada Legacy, igual que hoy pero **sin escribir** en la BD ni llamar a Sunpad |
> | `Info_Jugador`, `Precios_Licencias`, `Tarifas` (`tarifas.asp`), `API_NumFEP_Cat`, `usuarioRegistrado` | ✅ Fachada Legacy |
> | `Jugadores` | ✅ Fachada Legacy, igual que hoy pero **sin inyección SQL** |
>
> ⚠️ **Para sistemas**: `Ficha.asp:69` lleva **escritas en el código las credenciales de un servicio de terceros**
> (Sunpad; no se copian aquí: hay que rotarlas y sacarlas a configuración). `Datos_Ficha` entrega a cualquier integrador
> la **cuenta bancaria (IBAN, banco, oficina, DC, número)**, DNI, domicilio, móvil, email, nacionalidad, licencia de silla
> (dato de salud) y, en la federación 14, la tarjeta sanitaria SIP de **cualquier** licencia, y **escribe** en
> `SFEP_Licencia` (con un número «inyectable» podría reescribir todas las licencias del año, ver l. 172). `Jugadores` lee
> los filtros de un **cuerpo JSON sin `limpiar`** (inyección SQL libre, el filtro de IIS no mira el cuerpo) y devuelve
> hasta 100 000 personas por página con DNI, fecha de nacimiento, domicilio y email. `API_NumFEP_Cat` vuelca nombre y
> licencia de **todas** las fichas con número territorial en cada llamada. `usuarioRegistrado` es un oráculo DNI +
> fecha de nacimiento sin límite de intentos.

## Decisiones de lo ya migrado

| Tema | Decisión |
|---|---|
| Fachada | Las 7 rutas con la misma forma (clave `result`; `resultado` en el error de `API_NumFEP_Cat`, cuyo éxito es un array sin estado; `"data": []`, `"jugador": {}`, `"Jugadores": {}` y `"Tarifas": []` en los errores; `exists` en texto), los mismos estados y el mismo orden de comprobación (en `Datos_Ficha` la licencia antes que las credenciales). Variantes de `limpiar`: D en `Datos_Ficha`, B en `Precios_Licencias` (también sobre la descripción), A en el resto y la nueva **I** sobre los textos de salida de `Jugadores` (nombres y emails mutilados, como hoy). Se reproducen: el `Tipo` que arrastra en `Tarifas`, el «002» inalcanzable y el «001» ambiguo de `Precios_Licencias`, los valores por defecto sin licencia del año, `NumSIP` solo con la federación 14, la federación «-» de `Info_Jugador`, `limit` 100 000 por defecto y los años con un solo extremo que no devuelven nada |
| `Datos_Ficha` | **Decisión (30/11/2026): igual que hoy, sin escribir.** Mismos datos personales, de salud y bancarios. No se reproduce el `UPDATE` de `ClubLicenciaOriginal` (que la primera consulta del año fijaba al club actual) ni la llamada a Sunpad: `NivelJuego` = 0 y `renovadorecreativa` = «» (lo que hoy sale si Sunpad no encuentra al jugador), detrás de `INivelJuego` para conectarlo cuando se sepa de dónde leerlo |
| `Jugadores` | **Decisión (30/11/2026): igual que hoy, sin inyección.** Mismos filtros y datos personales con SQL parametrizado. Provincias, federación, años, `limit` o `page` que no son números: 400 |
| Diferencias deliberadas | Un número en texto: 400 (hoy, 500 o inyección). Cuerpo vacío o no JSON en `Jugadores`: 400 (hoy, 500); clave ausente: como `null`. Ficha duplicada: la de menor id. Números NULL (hoy, JSON roto o 500): `null`; fecha NULL (hoy, 500): vacía. `posicion`/`puntos` sin separador de miles (hoy `1.230` = 1,23 en JSON) e `Importe`/`Precio` con decimales válidos. `Precios_Licencias` sin federación: el «002» que pretendía (hoy, 500). `usuarioRegistrado` con una fecha imposible: «002» (hoy, 500). Orden estable con desempate (paginación de `Jugadores`, federación de `Info_Jugador`: la de la licencia de jugador). Textos siempre con JSON válido |
| Datos personales | Siguen saliendo como hoy (DNI, nacimiento, domicilio, móvil, email, cuenta bancaria, SIP, discapacidad, volcados de `Jugadores` y `API_NumFEP_Cat`, oráculo de `usuarioRegistrado`): **decisión pendiente**, con las de Rankings, Competición y Ligas |
| Cara nueva | Pendiente: con el login (la ficha propia) y las páginas de tarifas de la web |

---

Análisis del comportamiento **real en producción** (código ASP de `TICS\WEB\API\Produccion`, solo lectura, 30/11/2026).
No se ha abierto `include\conexion*.inc`. Lo marcado **SUPUESTO** no se puede confirmar sin ejecutar el ASP ni ver la BD;
hay que comprobarlo con la comparación en sombra.

| Ruta pública | Fichero | Para qué | ¿Solo lectura? |
|---|---|---|---|
| `/API/Produccion/Datos_Ficha` | `Ficha.asp` | Ficha completa de una licencia: datos personales, licencia del año, club, rankings, nivel Sunpad, **datos bancarios** | **No**: `UPDATE SFEP_Licencia` (l. 172) y llamada HTTP a un tercero (l. 69–73) |
| `/API/Produccion/Info_Jugador` | `Info_Jugador.asp` | Nombre, DNI, fecha de nacimiento, email, género y federación de una licencia | Sí |
| `/API/Produccion/Jugadores` | `Jugadores.asp` | Listado paginado y filtrable de personas con licencia (cuerpo JSON) con DNI, domicilio, email… | Sí |
| `/API/Produccion/Precios_Licencias` | `Precios_Licencias.asp` | Tarifas de licencia de una federación y año, agrupadas Jugador → Técnico → Árbitro | Sí |
| `/API/Produccion/Tarifas` | `tarifas.asp` | Las mismas tarifas, en orden de `IdTarifa` y con `Importe` en vez de `Precio` | Sí |
| `/API/Produccion/API_NumFEP_Cat` | `API_NumFEP_Cat.asp` | Correspondencia número territorial ↔ licencia FEP + nombre, de **todas** las fichas | Sí |
| `/API/Produccion/usuarioRegistrado` | `usuarioRegistrado.asp` | ¿Existe una ficha con este DNI y esta fecha de nacimiento? | Sí |

**Reescritura** (`web.config`): `^API/Produccion/Datos_Ficha` → `API/Produccion/Ficha.asp` (l. 544–547),
`^API/Produccion/usuarioRegistrado` (l. 580–583), `^API/Produccion/Tarifas` → `API/Produccion/Tarifas.asp` (l. 620–623;
el fichero se llama `tarifas.asp`, IIS no distingue mayúsculas), `^API/Produccion/Jugadores` (l. 640–643),
`^API/Produccion/Precios_Licencias` (l. 752–755), `^API/Produccion/API_NumFEP_Cat` (l. 760–763),
`^API/Produccion/Info_Jugador` (l. 848–851). Las 7 tienen regla. Todas son **prefijos sin `$`** y sin `stopProcessing`
(`/API/Produccion/Datos_FichaX`, `/API/Produccion/TarifasLoQueSea`, `/API/Produccion/JugadoresX` también llegan al
fichero). No se solapan con otras reglas de `Produccion` (ningún otro prefijo empieza igual). Todas están **antes** de la
regla `https` (l. 1020): en HTTP plano se reescribe y luego se redirige con 303 a la URL `.asp` (SUPUESTO, igual que en
`competicion-cuadros.md`). Hay copias en `/API/Desarrollo/` de `Datos_Ficha`, `usuarioRegistrado`, `Tarifas`, `Jugadores` y
`Precios_Licencias` (l. 421, 457, 497, 517, 757): fuera de alcance.

## Comunes

- Parámetros por `request("…")` (QueryString, Form, Cookies, ClientCertificate, ServerVariables, en ese orden): GET o
  POST indistinto (`Ficha.asp` l. 6–11 tiene un `Select case REQUEST_METHOD` vacío: no hace nada). **Excepción:
  `Jugadores`** lee los filtros del **cuerpo** como JSON (`Request.BinaryRead` + `json2.asp`); las credenciales siguen
  saliendo de `request()`, y como se leen **antes** del `BinaryRead`, tienen que ir en la **query string**: si
  `request()` tuviera que mirar `Form`, el `BinaryRead` posterior fallaría («no se puede llamar a BinaryRead después de
  usar Request.Form») → 500 (SUPUESTO).
- Credenciales: `SELECT SFEP_Federaciones.IdFederacion FROM SFEP_Federaciones WHERE SFEP_Federaciones.Org_id='…' AND
  SFEP_Federaciones.Secret_Key='…'` (tras la `limpiar` del fichero, entre comillas; comparación en mayúsculas → depende de
  intercalación CI). **Ninguna filtra por la federación de las credenciales**: `Ficha.asp:29` guarda `IdFederacion` en
  `Fed` y **no lo usa**; las demás ni lo leen. `Precios_Licencias`, `Tarifas` y `Jugadores` reciben la federación **por
  parámetro**: cualquier integrador consulta cualquier federación.
- SQL concatenado; números **sin comillas** (texto donde va un número → error SQL → **500**).
- JSON escrito a mano con `response.write`, **sin escapar** (salvo lo que quita `limpiar` en `Jugadores`). Texto NULL →
  `""`; número NULL sin comillas → `"campo":,` → **JSON roto**. `FormatDateTime(Null)`, `FormatNumber(Null)`, `CInt(Null)`
  → **500**.
- `Content-Type`: `application/json; charset=utf-8` (`response.Charset="utf-8"`) en 6; **`application/json;
  charset=UTF-8`** en `Jugadores` (`Response.CharSet = "UTF-8"`).
- **Clave de estado**: `result` en 6 de 7 (`Datos_Ficha`, `Info_Jugador`, `Jugadores`, `Precios_Licencias`, `Tarifas`,
  `usuarioRegistrado`); **`resultado`** solo en el error de `API_NumFEP_Cat` (su respuesta correcta es un **array sin
  estado**). Estados: códigos `"001"` (credenciales), `"002"`, `"003"`, `"007"`, `"100"` (correcto) y textos (`"OK"`,
  `"Fallo de autentificación"`, `"Error de autentificación"`…).
- **Bytes antes del JSON**: todos empiezan por `<%@LANGUAGE="VBSCRIPT" CODEPAGE="65001"%>` CRLF; luego **6 tienen una
  línea vacía** CRLF y **`Precios_Licencias` no** (l. 2 es directamente el include); `<!--#INCLUDE
  Virtual="/include/conexionSQL.inc"-->` CRLF; **`Jugadores`** además `<!--#include file="json2.asp"-->` CRLF (`json2.asp`
  es un bloque `<script language="Javascript" runat="server">`, que no emite nada); y `<%`. El cuerpo empieza
  probablemente por esos CRLF + lo que emita el include (SUPUESTO, como en el resto de la API). Nada después
  (`response.end`), salvo en `API_NumFEP_Cat`/`usuarioRegistrado`, que también terminan con `response.end`.
- Ficheros en **UTF-8 sin BOM**, CRLF; los literales `autentificación`, `Técnico`, `Árbitro` salen bien en UTF-8.
- **Configuración regional** (se supone **es-ES**): `formatdatetime(d,2)` = `dd/MM/yyyy`; una fecha concatenada tal
  cual = `dd/MM/yyyy` (y ` H:mm:ss` si tiene hora; SUPUESTO); `formatnumber(x,0)` con separador de miles (`1234` →
  `1.234`, que en JSON es **otro número**; `1234567` → JSON roto); un decimal concatenado sale con **coma** (JSON roto);
  `CDbl("3,50")` = 3,5.
- **Errores 500**: `httpErrors errorMode="Detailed"` (l. 4): 500 con el texto del error ASP, probablemente precedido de lo
  ya escrito en el búfer (SUPUESTO).
- **Filtrado de IIS** (`SQLInjection2`, solo query string): `update`, `delete`, `exists`, `drop `, `/*`… en la query →
  404.19. El cuerpo POST (y por tanto el JSON de `Jugadores` y los parámetros enviados por formulario) **no se filtra**.
- `Option Explicit` no se usa: variables sin asignar valen `Empty` (→ `""` al concatenar).

## Tablas usadas

Columnas confirmadas con `fep-api/docs/bd/catalogo-tablas.csv` (catálogo aproximado, sacado del SQL de la web).

| Tabla | Columnas usadas | Quién |
|---|---|---|
| `SFEP_Federaciones` | `IdFederacion`, `Org_id`, `Secret_Key`, `Abreviatura` | Todas (credenciales); `Info_Jugador` (`Abreviatura`) |
| `SFEP_Fichas` | `LicenciaJugador`, `IdFicha`, `Nombre`, `Apellido1`, `Apellido2`, `NombreCompleto`, `DNI`, `FechaNac`, `Genero`, `Email`, `Movil`, `Domicilio`, `Localidad`, `CP`, `Provincia`, `Nacionalidad`, `SegundaNacionalidad`, `Discapacitado`, `Foto`, `NumSIP`, `IBAN`, `Banco`, `Oficina`, `DC`, `Cuenta`, `NumTerritorial` | Ficha, Info_Jugador, Jugadores, API_NumFEP_Cat, usuarioRegistrado |
| `SFEP_Licencia` | `IdLicencia` (= licencia), `Tipo` (`J` jugador…), `Año`, `Tramitado` (`S`/`N`), `Federacion`, `ClubLicencia`, **`ClubLicenciaOriginal` (se escribe)**, `ClubNacional`, `Precio`, `TorneoAut`, `FechaFinLicencia1` | Ficha, Info_Jugador, Jugadores |
| `SFEP_Clubes` | `IdClub`, `Club` | Ficha |
| `SFEP_RankingFinal` | `NumLicencia`, `TipoRanking`, `IdFederacion`, `Posicion`, `puntos` | Ficha |
| `SFEP_Ranking_Tipos` | `TipoRanking`, `IdFederacion`, `Ranking` (nombre), `SumaDeRankings`, `Visible` | Ficha |
| `SFEP_Provincias` | `IdProvincia`, `Provincia` | Jugadores |
| `JugadorUltimoAno` | `LicenciaJugador`, `Tipo`, `Ano` — **vista** (SUPUESTO): último año con licencia de cada persona y tipo. El catálogo solo recoge `Ano` | Info_Jugador, Jugadores |
| `SFEP_TarifasLicencia` | `IdFederacion`, `Ano`, `Texto`, `Tipo` (`J`/`T`/`A`), `AnoInicial`, `AnoFinal`, `Precio`, `IdTarifa` (**no está en el catálogo**; como `tarifas.asp` ordena por ella y funciona en producción, se supone que existe) | Precios_Licencias, Tarifas |

## La función `limpiar()`: variantes de este grupo

Extraída de cada fichero y comparada con `diff` contra la de `provincias.asp` (y con las de `club.asp`,
`Clubes_Fed.asp` y `Clubes_Cercanos.asp` para nombrar las variantes ya conocidas, ver `clubes.md`):

| Variante | Ficheros | Diferencia con la A |
|---|---|---|
| **A** | `Info_Jugador`, `tarifas`, `API_NumFEP_Cat`, `usuarioRegistrado` | — (**idénticas byte a byte**) |
| **D** (la de `club.asp`) | `Ficha` | **Sin** `rtrim`/`ltrim`: **no recorta** espacios. `NULL` → error |
| **B** (la de `Clubes_Fed`) | `Precios_Licencias` | `NULL` → devuelve `NULL`; **no recorta**; **sin** `&`→` AND `; al final `/`→`:` y `\`→`:` |
| **I** (nueva) | `Jugadores` | Es la **C** (`NULL` → `NULL`, recorta, `/`→`:`, `\`→`:`) **más** `"`→`` (quita las comillas dobles) y `&`→` AND `. Orden de las últimas: `;`→`,`, `script`, `http`, `style`, `"`→``, `&`→` AND `, `/`→`:`, `\`→`:`, `DROP`→`.` |

Recordatorio de la A: `UCASE`, `RTRIM`+`LTRIM`, `Á É Í Ó Ú` → `A E I O U` (las minúsculas ya están en mayúsculas;
`Ñ`, `Ü`, `À` se quedan), `'`→`´`, `=`→`.`, `UPDATE`/`INSERT`/`DELETE`/`DROP`→`.`, `SELECT`/`UNION`/`TOP`/`GROUP `/`IIF`/
`CHR`/`ASC(`/`SHELL`/`SUBSTRING`→``, `%00`→``, `%`→`&#37;`, `>`→`&#62;`, `<`→`&#60;`, `;`→`,`, `&`→` AND `. Las
sustituciones en minúsculas (`CurDir`, `exists`, `script`, `http`, `style`) nunca coinciden.

**Dónde se aplica**: a los parámetros en todos, **y a datos de salida** en `Jugadores` (`Nombre`, `Apellido1`,
`Apellido2`, `email`, `dni`, `domicilio`, `localidad`, `CP`; l. 226–238) y en `Precios_Licencias` (`Texto`, l. 45/60/75).
En `Jugadores` **no** se aplica a los valores del cuerpo JSON (filtros), solo a `Org_id`/`Secret_Key`.

Consecuencias en salida (hay que reproducirlas):
- `Jugadores` (I): todo en mayúsculas, recortado, sin tildes en vocales con acento agudo; `TOPETE` → `ETE`, `CHRISTIAN`
  → `ISTIAN`, `REUNION` → `RE`, `C/ MAYOR` → `C: MAYOR`, `A&B` → `A AND B`, `x%y` → `X AND #37,Y` (`%`→`&#37;`→`&#37,`→
  ` AND #37,`), `<` → ` AND #60,`, comillas desaparecen, `\` → `:`. Como quita `"` y `\`, **el JSON solo se rompe con
  caracteres de control** (saltos de línea en el domicilio, tabuladores). Email `ana_top@x.es` → `ANA_@X.ES`.
- `Precios_Licencias` (B): mayúsculas, sin tildes, **sin recortar** (espacios de relleno de `char` incluidos), `/` y
  `\` → `:`, `&` se queda; `"` **no** se quita → JSON roto.

---

## `Datos_Ficha` (`Ficha.asp`) — ficha completa de una licencia

### Parámetros
| Parámetro | Tratamiento |
|---|---|
| `Org_id`, `Secret_Key` | `limpiar` (D: mayúsculas, **sin recortar**) |
| `NumLicencia` | `limpiar` (D); obligatorio; va **sin comillas** en SQL (l. 33, 158, 172) y **sin codificar** en la URL del servicio externo (l. 69) |

### Orden de comprobación
Cada `final` hace `response.end`: **gana la primera** (las guardas `fuera` sobran).
1. `NumLicencia` vacío (l. 17) → `002` (**antes** que las credenciales). Un espacio (`" "`) no es vacío (no se recorta)
   → SQL `LicenciaJugador= ` → **500** (l. 33).
2. Credenciales (l. 23–30) → `001`.
3. `NumLicencia` no numérico → **500** (l. 33). Ficha inexistente → `007` (l. 36).
4. Llamada al servicio externo (l. 69–133, ver abajo): varios caminos dan **500**.
5. `correcto("100")` (l. 134).

Error, forma exacta: `{"result":"002", "data": []}` (espacio antes de `"data"` y tras su `:`; mismo formato con `001`
y `007`).

Otros 500 (con `{"result":"100", "data": ` ya en el búfer, l. 153–155):
- `SFEP_Licencia.Federacion` NULL → `CInt(Null)` (l. 241).
- `Posicion` o `puntos` NULL en un ranking → `formatnumber(Null)` (l. 254–255).
- Error en el `UPDATE` (l. 173).

### Servicio externo (Sunpad, l. 69–133)
- `POST` síncrono con `Microsoft.XMLHTTP` a `https://…/api/get_profile/fep.aspx?org_id=<…>&secret_key=<…>&numero_licencia=<NumLicencia>`
  con `Content-Type: text/xml` y cuerpo vacío (`objInputXMLDoc` no existe → `Empty`). **Las credenciales del tercero están
  escritas en el código** (no se reproducen aquí). Sin tiempo de espera: si el servicio no responde, la petición se
  queda colgada hasta el `ScriptTimeout` de ASP (SUPUESTO 90 s) → 500; si falla la conexión → 500.
- Respuesta: se quitan todas las `"` (`TEXTOform`).
  - Si es **exactamente** `{data:null,code:500,description:No se ha podido encontrar el jugador}` → nivel `0`,
    `renovadorecreativa` sin asignar (→ `""`).
  - Cualquier otro texto se trata como éxito y se trocea **por posiciones** (SUPUESTO formato
    `{"data":{"id":…,"estado":…,…,"n":4.25,…,"fecha_validez_acceso":"2026-12-31",…}}`):
    - `idsunpad1` (l. 82–88): lo que hay tras el primer `id:` hasta `,estado`. **No se usa**, pero si no aparece
      `,estado` → `Left(x,-1)` → **500**.
    - Nivel (l. 89–95): los **4 caracteres** tras el primer `n:` de todo el texto; `,`→`0`, `.`→`,`, `CDbl` (es-ES):
      `4.25` → 4,25; `3.5,` → `3.50` → 3,5; `4,ab` (entero seguido de otra clave) o `null` → **500**. Si otra clave
      anterior termina en `n` (`description:`…) se lee el valor equivocado.
    - `fecha_validez_acceso` (l. 97–127): los 10 caracteres tras `fecha_validez_acceso:`; `yyyymmdd` de esa fecha
      `<` `yyyymmdd` de hoy → `renovadorecreativa="N"`, si no `"S"` (hoy incluido → `"S"`). Fecha `null` o clave
      ausente → `Day()` sobre basura → **500**.
  - Cualquier otra respuesta de error del tercero (otro código, otro texto) → casi seguro **500**.
- `NivelJuego` (l. 129–133): `0` si no hay nivel; si no, `Replace(CStr(CDbl), ",", ".")` → `4.25`, `3.5`, `4`.
- `ptsunpad1`, `idsunpad1`, `objOutputXMLDoc` no se usan.

### Escritura en BD (l. 171–174)
**Cuándo**: siempre que la consulta 3 devuelva fila (licencia de jugador `Tipo='J'` del **año en curso** con un club que
existe en `SFEP_Clubes`) y su `ClubLicenciaOriginal` sea NULL o en blanco. Solo se llega aquí si la llamada externa no ha
dado 500.
**Qué**: `UPDATE SFEP_Licencia SET SFEP_Licencia.ClubLicenciaOriginal = '<ClubLicencia>' WHERE
SFEP_Licencia.IdLicencia=<NumLicencia> AND SFEP_Licencia.Tipo='J' AND SFEP_Licencia.Año='<Año de la fila>'`
(`ClubLicencia` tal cual, sin `RTRIM`; afecta a **todas** las filas de esa licencia, tipo y año). Es decir: **la primera
consulta de la ficha en el año fija el «club original» de la licencia** al club actual. Lo dispara cualquier integrador
con un GET. La fachada tiene que decidir si lo reproduce (si no, `ClubLicenciaOriginal` dejará de rellenarse por esta vía).

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 23 | Credenciales | `IdFederacion` → `Fed`, **no se usa** |
| 2 | 33 | `SELECT TOP 1 SFEP_Fichas.* FROM SFEP_Fichas WHERE LicenciaJugador=<NumLicencia>` | **Sin `ORDER BY`**: con fichas duplicadas, una cualquiera |
| 3 | 158 | `SFEP_Licencia` (`Precio`, `ClubLicencia` ×2, `ClubLicenciaOriginal`, `ClubNacional`, `IdLicencia`, `Tipo`, `TorneoAut`, `Año`, `Tramitado`, `Federacion`, `FechaFinLicencia1`) + `SFEP_Clubes.Club`, `INNER JOIN SFEP_Clubes ON ClubLicencia = IdClub`, `IdLicencia=<NumLicencia> AND Tipo='J' AND año='<year(now())>' ORDER BY Año DESC` | El `ORDER BY` no ordena nada (año fijo): con varias filas, **la primera sin desempate**. INNER JOIN: si el club no existe, como si no hubiera licencia |
| 4 | 172 | `UPDATE` (ver arriba) | Condicional |
| 5 | 195 | `SELECT IdClub, Club FROM SFEP_Clubes WHERE IdClub='<ClubNacional>'` | Solo si hay fila en 3. Con comillas; `ClubNacional` NULL → `IdClub=''` (sin fila, SUPUESTO) |
| 6 | 245 | `SFEP_RankingFinal ⋈ SFEP_Ranking_Tipos` (`TipoRanking` + `IdFederacion`), `NumLicencia=<LicenciaJugador de la ficha>`, `SumaDeRankings='N'`, `Visible='S'` | **Sin `ORDER BY`**; rankings de **todas** las federaciones |

### Respuesta correcta — forma exacta
```
{"result":"100", "data": {"licjugador":n,"nombre":"…","apellido1":"…","apellido2":"…","tipolicencia":"…","renovadojug":"…","renovadorecreativa":"…","idclublicencia":"…","clublicencia":"…","idclubnacional":"…","clubnacional":"…","modificaclub":"…","federacion":n,"dni":"…","fechanac":"…","genero":"…","domicilio":"…","localidad":"…","CP":"…","Provincia":n,"Importe":n,"NumSIP":"…","Ranking": [{"nombre":"…","posicion":n,"puntos":n}],"NivelJuego":x,"Nacionalidad":n,"DobleNacionalidad":n,"LicenciaSilla":false,"DatosPago": {"Iban":"…","Banco":"…","Oficina":"…","DC":"…","NumeroCuenta":"…"},"Movil":"…","Imagen":"…","Email":"…"}}
```
Espacios **solo** en: `, "data": {` (espacio antes de `"data"` y tras `:`), `"Ranking": [` y `"DatosPago": {`. `data` es un
**objeto**, no un array. `NumSIP` solo aparece si la federación de la licencia es 14 (l. 241). Sin rankings:
`"Ranking": [],`.

Variables cuando **no hay fila en la consulta 3** (l. 160–169): `renovadojug="N"`, `club=""`, `idclub=""`,
`idfederacion=0`, `modificaclub="N"`, `idclubnacional=""`, `clubnacional=""`, `tipolicencia="Anual"`, `importe=0`.

| Campo | Tipo | Cálculo |
|---|---|---|
| `licjugador` | número | `SFEP_Fichas.LicenciaJugador` |
| `nombre`, `apellido1`, `apellido2` | texto | `RTRIM` de la ficha (NULL → `""`) |
| `tipolicencia` | texto | `"Anual"` si `FechaFinLicencia1` NULL, vacía o `"01/01/1900"` (fecha convertida a texto regional); si no `"Semanal"` |
| `renovadojug` | texto | `Tramitado` **tal cual** (sin `RTRIM`; NULL → `""`). El `if CInt(Año)=CInt(year(now()))` (l. 178) siempre es cierto por el filtro: rama `else` muerta |
| `renovadorecreativa` | texto | `"S"`/`"N"` según `fecha_validez_acceso` de Sunpad; `""` si Sunpad no encuentra al jugador |
| `idclublicencia` | texto | `RTRIM(ClubLicencia)` |
| `clublicencia` | texto | `RTRIM(SFEP_Clubes.Club)` |
| `idclubnacional` / `clubnacional` | texto | Si `ClubNacional` existe en `SFEP_Clubes`: `RTRIM(ClubNacional)` / `RTRIM(Club)`; si no, los del club de licencia |
| `modificaclub` | texto | `"S"` si `TorneoAut` NULL o `""` (un valor con solo espacios **no** cuenta como vacío → `"N"`); si no `"N"` |
| `federacion` | número | `SFEP_Licencia.Federacion` (0 sin licencia del año). NULL → **500** en l. 241 |
| `dni` | texto | `RTRIM(DNI)` |
| `fechanac` | texto | `FechaNac` **concatenada tal cual** → `dd/MM/yyyy` (es-ES; con hora distinta de 00:00:00 añade ` H:mm:ss`, SUPUESTO). NULL → `""` |
| `genero` | texto | `Genero` tal cual (sin `RTRIM`) |
| `domicilio`, `localidad`, `CP` | texto | `RTRIM` |
| `Provincia` | número | `SFEP_Fichas.Provincia` sin comillas (NULL → JSON roto) |
| `Importe` | número | `SFEP_Licencia.Precio` tal cual (0 sin licencia). Decimal → coma (`25,5`) → **JSON roto**; NULL → JSON roto |
| `NumSIP` | texto | Solo si `CInt(federacion)=14`: `numsip` tal cual (sin `RTRIM`). **Tarjeta sanitaria** |
| `Ranking[].nombre` | texto | `RTRIM(Ranking)` |
| `Ranking[].posicion` | número | `formatnumber(Posicion,0)` → **separador de miles** (`1234` → `1.234`) |
| `Ranking[].puntos` | número | `formatnumber(puntos,0)` → redondeado y con separador de miles |
| `NivelJuego` | número | Ver «Servicio externo» (`0`, `4.25`…) |
| `Nacionalidad`, `DobleNacionalidad` | número | `Nacionalidad`, `SegundaNacionalidad` sin comillas. **NULL → `"DobleNacionalidad":,` JSON roto** (probablemente frecuente en `SegundaNacionalidad`; SUPUESTO columnas numéricas) |
| `LicenciaSilla` | **booleano** | `true` si `Discapacitado="S"`; si no (NULL incluido) `false` |
| `DatosPago.Iban`, `Banco`, `Oficina`, `DC`, `NumeroCuenta` | texto | `RTRIM(IBAN/Banco/Oficina/DC/Cuenta)`; NULL o `""` → `""` |
| `Movil`, `Email` | texto | `RTRIM` |
| `Imagen` | texto | `"https://www.padelfederacion.es/Gestion/Fotos/0.jpg"` si `Foto="N"`; si no (NULL incluido) `"https://www.padelfederacion.es/Gestion/Fotos/<LicenciaJugador>.jpg"` |

Arrastres: ninguno (una sola ficha). `i` se comparte entre el inicio y el bucle de rankings, pero vale 1 al entrar: las
comas salen bien.

### Ejemplo
```json
{"result":"100", "data": {"licjugador":100001,"nombre":"NOMBRE","apellido1":"APELLIDO","apellido2":"APELLIDO","tipolicencia":"Anual","renovadojug":"S","renovadorecreativa":"S","idclublicencia":"1234","clublicencia":"CLUB PADEL EJEMPLO","idclubnacional":"1234","clubnacional":"CLUB PADEL EJEMPLO","modificaclub":"S","federacion":7,"dni":"00000000T","fechanac":"15/03/1990","genero":"M","domicilio":"CALLE FALSA 1","localidad":"LOCALIDAD","CP":"00000","Provincia":28,"Importe":45,"Ranking": [{"nombre":"RANKING ABSOLUTO MASCULINO","posicion":152,"puntos":1.230}],"NivelJuego":4.25,"Nacionalidad":1,"DobleNacionalidad":0,"LicenciaSilla":false,"DatosPago": {"Iban":"ES00","Banco":"0000","Oficina":"0000","DC":"00","NumeroCuenta":"0000000000"},"Movil":"600000000","Imagen":"https://www.padelfederacion.es/Gestion/Fotos/100001.jpg","Email":"correo@example.com"}}
```
(`"puntos":1.230` son 1230 puntos con separador de miles: así lo envía hoy.)

### Bugs y riesgos
- ⚠️ **Datos personales de cualquier licencia** (enumerable) a cualquier integrador: DNI, fecha de nacimiento (menores
  incluidos), domicilio, CP, móvil, email, nacionalidad y doble nacionalidad, **cuenta bancaria completa**
  (l. 266–271), **licencia de silla** (discapacidad: dato de salud, l. 207/265), **tarjeta sanitaria SIP** (fed. 14,
  l. 242) y la URL predecible de la **foto** (SUPUESTO que sea accesible sin sesión).
- ⚠️ **Escritura** en una operación de lectura (l. 172) y **credenciales de tercero en el código** (l. 69). Cada consulta
  envía el número de licencia a un tercero.
- ⚠️ **Inyección en contexto numérico que llega al `UPDATE`**: `NumLicencia` va sin comillas y `limpiar` no lo impide
  (p. ej. `1 OR 1 LIKE 1`). Con eso la consulta 3 devuelve cualquier licencia del año y el `UPDATE` queda
  `WHERE IdLicencia=1 OR 1 LIKE 1 AND Tipo='J' AND Año='2026'` (el `AND` se evalúa antes que el `OR`) → **pondría el
  mismo `ClubLicenciaOriginal` a todas las licencias de jugador del año**, también a las que ya lo tenían (el `UPDATE`
  no filtra por vacío; basta con que la primera fila devuelta lo tenga vacío). Requiere que la
  llamada a Sunpad no dé 500 con ese texto en la URL (SUPUESTO). Por POST se salta el filtro de IIS.
- 500: `NumLicencia` texto o con espacios (l. 33); Sunpad caído, lento o con otro formato (l. 73–109); `Federacion` NULL
  (l. 241); ranking con NULL (l. 254).
- JSON roto: comillas/`\`/saltos en cualquier texto; `Provincia`, `Nacionalidad`, `SegundaNacionalidad`, `Precio` NULL;
  `Precio` decimal; `posicion`/`puntos` ≥ 1 000 000. `posicion`/`puntos` ≥ 1 000 llegan como **otro número**.
- Dependencia regional fuerte: `CDbl` del nivel (con configuración en-US `"4,25"` sería 425).

---

## `Info_Jugador` (`Info_Jugador.asp`) — datos básicos de una licencia

### Parámetros
| Parámetro | Tratamiento |
|---|---|
| `Org_id`, `Secret_Key` | `limpiar` (A) |
| `numlicencia` | `limpiar` (A); obligatorio; sin comillas en SQL (l. 28, 48) y **escrito tal cual en el JSON** (l. 59) |

### Orden de comprobación
`fallo` hace `response.end`: gana la primera.
1. Credenciales (l. 12–17) → `Fallo de autentificación` (con `ó`).
2. `numlicencia` vacío (l. 19) → `Introduce en número de licencia de jugador/a` (sic, «en»).
3. `numlicencia` no numérico → **500** (l. 28).
4. Sin ficha → `No existe este número de licencia` (l. 31).
5. `OK`.

Error, forma exacta: `{"result":"Fallo de autentificación","jugador": {}}` (sin espacio antes de `"jugador"`, con
espacio tras su `:`; objeto vacío).

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 12 | Credenciales | |
| 2 | 28 | `SFEP_Fichas.LicenciaJugador, Nombre, Apellido1, Apellido2, DNI, fechanac, genero, Email` `WHERE LicenciaJugador=<numlicencia>` | Sin `TOP` ni orden: con duplicados, la primera fila |
| 3 | 48 | `SFEP_Federaciones.Abreviatura`: `(JugadorUltimoAno ⋈ SFEP_Licencia ON Tipo, Año=Ano, IdLicencia=LicenciaJugador) ⋈ SFEP_Federaciones ON Federacion=IdFederacion`, `JugadorUltimoAno.LicenciaJugador=<numlicencia>` | **Sin filtro de `Tipo`** ni orden: si la persona tiene licencia de jugador y de técnico/árbitro, sale la federación de una cualquiera |

### Respuesta correcta — forma exacta
```
{"result":"OK","jugador": {"numlicencia":n,"nombre":"…","apellido1":"…","apellido2":"…","DNI":"…","Fechanac":"dd/MM/yyyy","Email":"…","Genero":"…","Federacion":"…"}}
```
| Campo | Tipo | Cálculo |
|---|---|---|
| `numlicencia` | número | **El parámetro** tras `limpiar`, no el de la BD: `0123` → `"numlicencia":0123` (**JSON inválido**); `1E2` encuentra la 100 y sale `1E2` |
| `nombre`, `apellido1`, `apellido2`, `DNI`, `Email` | texto | `RTRIM` (NULL → `""`) |
| `Fechanac` | texto | `formatdatetime(fechanac,2)` → `dd/MM/yyyy`. **NULL → 500** (l. 64) con media respuesta en el búfer |
| `Genero` | texto | Tal cual (sin `RTRIM`) |
| `Federacion` | texto | `Abreviatura` **sin `RTRIM`** (relleno de `char` incluido; NULL → `""`); sin fila → `"-"` |

Ejemplo: `{"result":"OK","jugador": {"numlicencia":100001,"nombre":"NOMBRE","apellido1":"APELLIDO","apellido2":"APELLIDO","DNI":"00000000T","Fechanac":"15/03/2010","Email":"correo@example.com","Genero":"F","Federacion":"FMP"}}`

### Bugs y riesgos
- ⚠️ **DNI, fecha de nacimiento y email** de cualquier licencia (enumerable, **menores incluidos**) a cualquier
  integrador.
- 500: `numlicencia` texto (l. 28); `FechaNac` NULL (l. 64). JSON roto: comillas en nombres/email, ceros a la izquierda en
  el parámetro. Federación ambigua (l. 48). Sin escrituras.

---

## `Jugadores` (`Jugadores.asp`) — listado paginado de personas con licencia

### Parámetros
`Org_id`, `Secret_Key`: `request()` + `limpiar` (I); en la **query string** (ver «Comunes»). El resto en el **cuerpo
JSON** (`Request.BinaryRead` → `binaryToString`, byte a byte con `Chr`: los caracteres no ASCII del cuerpo llegan
corruptos o dan error, SUPUESTO) parseado con `JSON.parse` de `json2.asp` (estricto; JScript). **Ningún valor del cuerpo
pasa por `limpiar`.** Ejemplo del propio código (l. 13, comentario): `{"genero":null,"provincias":null,"idFederacion":14,
"renovadojug":null,"anyoMin":null,"anyoMax":null,"limit":10,"page":1,"orderBy":"licjugador","orderDirection":"DESC",
"Busqueda":84954}`.

Las claves se leen como propiedades de un objeto JScript (`car.genero`…): **distinguen mayúsculas** y, si una falta,
probablemente **500** («El objeto no acepta esta propiedad», SUPUESTO; si devolviera `Empty`, ver la columna «ausente»).
JSON `null` llega como `Null` de VBScript.

| Clave | `null` | Valor | «Ausente» (si fuera `Empty`) |
|---|---|---|---|
| `genero` | sin filtro | `UCase` → `AND SFEP_Fichas.Genero='<v>'` (comillas, **sin `limpiar`**) | `Genero=''` → sin filas → `003` |
| `provincias` | sin filtro | Texto `"28, 8"` → `Split` por `,` → `AND (SFEP_Fichas.Provincia=28 or SFEP_Fichas.Provincia= 8)` (**sin comillas, sin `limpiar`**, solo `LTRIM` a partir del 2.º). Un número JSON (`28`) también vale. Un array JSON → 500 (SUPUESTO) | `Split("")` → `Buscar(0)` fuera de rango → **500** |
| `renovadojug` | sin filtro | `UCase` → `AND JugadorUltimoAno.Ano='<año actual>' and SFEP_Licencia.Tramitado='<v>'` | Igual con `''` → `003` |
| `anyoMin`, `anyoMax` | ver abajo | Años de nacimiento | `Empty>=Empty` → `002` |
| `idFederacion` | sin filtro | `AND SFEP_Licencia.Federacion=<v>` **sin comillas** | `Federacion=` → **500** |
| `Busqueda` | sin filtro y consulta sin la columna `CONCAT` | `AND CONCAT(NombreCompleto, Email, SFEP_Provincias.Provincia, SFEP_Fichas.LicenciaJugador) Like '%<v>%'` (comillas, sin `limpiar`; `%`/`_` del usuario actúan como comodines) | `Like '%%'` → todo |
| `limit` | `100000` | `PageSize` | `PageSize=Empty` → 500 (SUPUESTO) |
| `page` | `1` | `AbsolutePage` | 500 (SUPUESTO) |
| `orderBy` | `ORDER BY Apellido1, Apellido2, Nombre` (y `orderDirection` **se ignora**) | `UCase`: `NOMBRE`, `EMAIL`, `PROVINCIA` (`Prov`), `RENOVADOJUG` (`Tramitado`), `LICJUGADOR`; **otro valor → sin `ORDER BY`** | Como «otro valor» |
| `orderDirection` | ascendente | `UCase="DESC"` → añade ` DESC`; cualquier otro → ascendente. **Con `orderBy` desconocido + `DESC` → ` DESC` pegado al `WHERE` → 500** | — |

Años: `if anyoMin>=anyoMax` (l. 55) → `002` (también si son **iguales**: no se puede pedir un solo año). Si alguno es
`null` la comparación da `Null` → no hay error. Filtro (l. 76–85): si **alguno** no es `null` →
`AND Year(FechaNac) Between '<anyoMin>' And '<anyoMax>'` (con el otro vacío: `Between '2000' And ''` = entre 2000 y 0 →
**sin filas → `003`**). Las ramas `>=`/`<=` (l. 79–84) solo se alcanzan con los dos `null`, donde no añaden nada: **código
muerto**. Filtrar por un solo extremo no funciona.

### Orden de comprobación
1. Cuerpo vacío o JSON inválido → **500** (l. 18), **antes** que las credenciales. `provincias` ausente o array → 500
   (l. 37–44), también antes.
2. Credenciales (l. 48–53) → `001`.
3. `anyoMin>=anyoMax` (l. 55) → `002`.
4. SQL inválido (`idFederacion` texto, `provincias` con texto, `orderBy` desconocido + `DESC`…) → **500** (l. 102).
5. Consulta 2 sin filas → `003` (l. 165).
6. `100`.

Error, forma exacta: `{"result":"001", "Jugadores": {}}` (espacio antes de `"Jugadores"` y tras su `:`; **objeto** vacío,
no array). Igual con `002` y `003`.

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 48 | Credenciales | |
| 2 | 69/71 + 73–98 | `SFEP_Fichas.Genero, Year([FechaNac]) AS Expr1, LicenciaJugador, Nombre, Apellido1, Apellido2, IdFicha, DNI, FechaNac, Domicilio, Localidad, CP, Email, Provincia, SFEP_Provincias.Provincia AS Prov, SFEP_Licencia.Tramitado, Federacion, JugadorUltimoAno.Ano, SFEP_Licencia.ClubLIcencia` [+ `CONCAT(…)` si hay `Busqueda`] `FROM ((SFEP_Fichas ⋈ SFEP_Provincias ON Provincia=IdProvincia) ⋈ JugadorUltimoAno ON LicenciaJugador) ⋈ SFEP_Licencia ON Año=Ano AND Tipo AND IdLicencia=LicenciaJugador WHERE SFEP_Fichas.IdFicha>0` + filtros | **Solo para contar** (`recordsTotal`): recorre **todas** las filas (cursor solo hacia delante). INNER JOIN: fuera quien no tenga provincia válida o licencia. **Sin filtro de `Tipo`**: técnicos y árbitros incluidos, y quien tenga varios tipos **sale repetido** (SUPUESTO, según la vista) |
| 3 | 110/112 + 115–160 | La misma + `ORDER BY` | `rs.Open …,3,1` (estático, solo lectura) → `PageSize=limit`, `AbsolutePage=page`. Órdenes **sin desempate** → con paginación, filas repetidas o perdidas entre páginas. `page` mayor que el número de páginas: 500 o lista vacía (SUPUESTO, comportamiento de ADO) |

### Respuesta correcta — forma exacta
```
{"result":"100","recordsTotal":n,"Jugadores":[{"licjugador":n,"nombre":"…","apellido1":"…","apellido2":"…","email":"…","renovadojug":true,"clubid":"…","federacion":n,"dni":"…","fechanac":"…","genero":"…","domicilio":"…","localidad":"…","cp":"…","provincia":"…"},{…}]}
```
Sin espacios. `recordsTotal` = filas de la consulta 2 (total sin paginar). Página fuera de rango con ADO sin error:
`"Jugadores":[]` (SUPUESTO).

| Campo | Tipo | Cálculo |
|---|---|---|
| `licjugador` | número | `LicenciaJugador` |
| `nombre`, `apellido1`, `apellido2`, `email`, `dni`, `domicilio`, `localidad`, `cp` | texto | `limpiar` **I** (mayúsculas, recortado, sin tildes, palabras SQL quitadas, `/`→`:`, sin `"`; ver arriba). NULL → `""` |
| `renovadojug` | **booleano** | `true` si `CInt(Ano)=año actual` y `Tramitado="S"`; si no `false`. (`Ano` NULL → 500) |
| `clubid` | texto | `ClubLicencia` tal cual (sin `RTRIM`) |
| `federacion` | número | `SFEP_Licencia.Federacion` (NULL → JSON roto) |
| `fechanac` | texto | `FechaNac` concatenada tal cual → `dd/MM/yyyy` (es-ES; ` H:mm:ss` si tiene hora, SUPUESTO); NULL → `""` |
| `genero` | texto | Tal cual |
| `provincia` | texto | `SFEP_Provincias.Provincia` tal cual (sin `RTRIM`, **sin** `limpiar`) |

Filtro dentro del bucle (l. 199–216): con `renovadojug` `"S"` solo se escriben filas con `renovadojug` true; con otro
valor, solo las false. Como el SQL ya filtra lo mismo, en la práctica no oculta nada; si ocultara, la fila **gastaría
hueco de la página** igualmente. Semántica: `renovadojug:"N"` devuelve quien tiene licencia **del año en curso** sin
tramitar, **no** a quien no ha renovado (su último año es anterior y queda fuera por `Ano='<año>'`).

### Ejemplo
Petición: `POST /API/Produccion/Jugadores?Org_id=…&Secret_Key=…` con `{"genero":null,"provincias":"28","idFederacion":7,"renovadojug":null,"anyoMin":null,"anyoMax":null,"limit":2,"page":1,"orderBy":null,"orderDirection":null,"Busqueda":null}`
```json
{"result":"100","recordsTotal":5321,"Jugadores":[{"licjugador":100001,"nombre":"NOMBRE","apellido1":"APELLIDO","apellido2":"APELLIDO","email":"CORREO@EXAMPLE.COM","renovadojug":true,"clubid":"1234","federacion":7,"dni":"00000000T","fechanac":"15/03/1990","genero":"M","domicilio":"C: FALSA 1","localidad":"LOCALIDAD","cp":"00000","provincia":"Madrid"},{"licjugador":100002,"nombre":"NOMBRE","apellido1":"APELLIDO","apellido2":"","email":"","renovadojug":false,"clubid":"1235","federacion":7,"dni":"00000001R","fechanac":"02/11/2012","genero":"F","domicilio":"","localidad":"","cp":"","provincia":"Madrid"}]}
```

### Bugs y riesgos
- ⚠️ **Inyección SQL libre** desde el cuerpo JSON (no pasa por `limpiar` ni por el filtro de IIS): `idFederacion` y
  `provincias` sin comillas, `genero`/`renovadojug`/`anyoMin`/`anyoMax`/`Busqueda` entre comillas sin escapar `'`.
  `Conn.execute` admite **varias sentencias** (SUPUESTO, SQL Server) → lectura y **escritura** arbitraria para cualquier
  integrador.
- ⚠️ **Volcado masivo de datos personales**: DNI, fecha de nacimiento (**menores**), domicilio, CP, email y género de
  todas las personas con licencia, de **cualquier federación** (`idFederacion` lo elige el cliente o `null` = todas),
  hasta 100 000 por página por defecto.
- Rendimiento: la consulta de conteo recorre todas las filas; con `limit` por defecto, respuestas enormes.
- 500: cuerpo vacío/no JSON, claves ausentes (SUPUESTO), `orderBy` desconocido con `DESC`, `limit`/`page` 0 o texto.
- Lógica: un solo extremo de años → nada; años iguales → `002`; sin `Tipo='J'` (duplicados); `orderDirection` ignorado
  con `orderBy` null; ordenaciones sin desempate con paginación.
- Datos mutilados por `limpiar` en la salida (nombres y emails cambiados). JSON roto solo por caracteres de control o
  `Federacion` NULL.

---

## `Precios_Licencias` (`Precios_Licencias.asp`) — tarifas por tipo de licencia

### Parámetros
`Org_id`, `Secret_Key`, `Fed` (`IdFederacion`, sin comillas), `ano` (entre comillas). Todos con `limpiar` **B** (sin
recortar).

### Orden de comprobación — lo que pretende y lo que pasa
No hay `response.end` intermedio: se va asignando `estado` y **la última asignación gana**.
1. `Fed=""` → `estado="002"`; `ano=""` → `estado="002"` (l. 9–14).
2. Credenciales malas → `estado="001"` (**sobrescribe** el `002`).
3. Credenciales buenas → consulta de jugadores (l. 22): `Fed` vacío o texto → **500**; si no, sin filas → `"001"`
   (también sobrescribe el `002`; con `ano` vacío → `Ano=''` → sin filas → `001`), con filas → `"100"`.

Resultado: **`002` no sale nunca**. `001` significa «credenciales malas **o** federación/año sin tarifas de jugador».

Error, forma exacta: `{"result":"001", "Tarifas": []}` (espacio antes de `"Tarifas"` y tras su `:`).

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 17 | Credenciales | |
| 2 | 22 | `SFEP_TarifasLicencia` (`IdFederacion, Ano, Texto, Tipo, AnoInicial, AnoFinal, Precio`) `WHERE IdFederacion=<Fed> AND Ano='<ano>' AND Tipo='J' ORDER BY AnoInicial` | Empates de `AnoInicial` sin desempate |
| 3 | 55 | Igual con `Tipo='T'` | Solo si hubo filas en 2 |
| 4 | 70 | Igual con `Tipo='A'` | |

### Respuesta correcta — forma exacta
```
{"result":"100","Tarifas": [{"Descripcion":"…","Tipo":"Jugador","AnoIni":n,"AnoFin":n,"Precio":n},{…,"Tipo":"Técnico",…},{…,"Tipo":"Árbitro",…}]}
```
Espacio solo en `"Tarifas": [`. Primero todas las de jugador, luego técnico, luego árbitro (las de técnico/árbitro
siempre con `,{`, correcto porque hay al menos una de jugador).

| Campo | Tipo | Cálculo |
|---|---|---|
| `Descripcion` | texto | `limpiar` **B** de `Texto`: mayúsculas, sin tildes, **sin recortar**, `/`→`:`, palabras SQL quitadas; `"` **se queda** (JSON roto). NULL → `""` |
| `Tipo` | texto | Fijo por bloque: `"Jugador"`, `"Técnico"`, `"Árbitro"` (UTF-8) |
| `AnoIni`, `AnoFin` | número | `AnoInicial`, `AnoFinal` tal cual (NULL → JSON roto) |
| `Precio` | número | `Precio` tal cual; decimal → coma es-ES → **JSON roto** (SUPUESTO `money`: `45` sale `45`) |

Ejemplo: `{"result":"100","Tarifas": [{"Descripcion":"LICENCIA ADULTO","Tipo":"Jugador","AnoIni":1900,"AnoFin":2007,"Precio":45},{"Descripcion":"LICENCIA MENOR","Tipo":"Jugador","AnoIni":2008,"AnoFin":2026,"Precio":20},{"Descripcion":"TECNICO NIVEL 1","Tipo":"Técnico","AnoIni":1900,"AnoFin":2026,"Precio":60}]}`

### Bugs y riesgos
`002` inalcanzable; `001` ambiguo; 500 con `Fed` vacío/texto; texto de la tarifa alterado por `limpiar` (`1/2` →
`1:2`, `TOPE` → `E`); JSON roto con `"` o decimales. Sin datos personales, sin escrituras. Cualquier federación.

---

## `Tarifas` (`tarifas.asp`) — tarifas de una federación y año

### Parámetros y orden
`Org_id`, `Secret_Key`, `ano` (entre comillas), `federacion` (sin comillas); `limpiar` A. Con `response.end`, gana la
primera:
1. Credenciales → `001`.
2. `ano` vacío → `002`.
3. `federacion` vacío → `002`.
4. `federacion` texto → **500** (l. 30). Sin filas → **`100` con lista vacía** (no hay estado de «sin datos»).

Error, forma exacta: `{"result":"001", "Tarifas": []}`.

### Consulta
l. 30: `SFEP_TarifasLicencia` (`IdFederacion, Ano, Texto, Tipo, AnoInicial, AnoFinal, Precio`) `WHERE
IdFederacion=<federacion> AND Ano='<ano>' ORDER BY IdTarifa` — todos los tipos mezclados, en orden de alta.

### Respuesta correcta — forma exacta
```
{"result":"100","Tarifas": [{"Descripcion":"…","Tipo":"…","AnoIni":n,"AnoFin":n,"Importe":n},{…}]}
```
(espacio solo en `"Tarifas": [`; vacío → `{"result":"100","Tarifas": []}`.)

| Campo | Tipo | Cálculo |
|---|---|---|
| `Descripcion` | texto | `Texto` **tal cual**: sin `RTRIM`, sin `limpiar`, sin escapar (minúsculas y tildes se conservan) |
| `Tipo` | texto | `tipo` exacto `J` → `Jugador`, `T` → `Técnico`, `A` → `Árbitro`. **Sin `case else` y sin reiniciar**: otro valor (NULL, minúscula, `"J "` con relleno) **repite el de la fila anterior**; en la primera, `""` |
| `AnoIni`, `AnoFin` | número | Tal cual (NULL → JSON roto) |
| `Importe` | número | `Precio` tal cual (decimal → coma → JSON roto). **Clave `Importe`**, no `Precio` |

Ejemplo: `{"result":"100","Tarifas": [{"Descripcion":"Licencia adulto","Tipo":"Jugador","AnoIni":1900,"AnoFin":2007,"Importe":45},{"Descripcion":"Licencia técnico","Tipo":"Técnico","AnoIni":1900,"AnoFin":2026,"Importe":60}]}`

### Bugs y riesgos
Arrastre de `Tipo` (l. 49–56); JSON roto con `"`/saltos en `Texto`, NULL o decimales; 500 con `federacion` texto. Sin
datos personales ni escrituras.

---

## `API_NumFEP_Cat` (`API_NumFEP_Cat.asp`) — número territorial ↔ licencia FEP

### Parámetros y orden
Solo `Org_id`, `Secret_Key` (A).
1. Credenciales malas → `{"resultado":"Error de autentificación", "data": []}` (clave **`resultado`**; espacio antes de
   `"data"` y tras su `:`). `fallo` corta (`response.end`).
2. Si no, siempre la lista.

### Consulta
l. 18: `SELECT LicenciaJugador, Nombre, Apellido1, Apellido2, NumTerritorial FROM SFEP_Fichas WHERE NumTerritorial Is Not
Null` — **toda la tabla** con número territorial, de **todas las federaciones**, **sin `ORDER BY`** ni paginación.

### Respuesta correcta — forma exacta
Un **array** sin objeto ni estado:
```
[{"numCat":n,"numFEP":n,"nombre":"…","apellido1":"…","apellido2":"…"},{…}]
```
Sin filas: `[]`.

| Campo | Tipo | Cálculo |
|---|---|---|
| `numCat` | número | `NumTerritorial` sin comillas (si la columna es texto con letras o ceros a la izquierda → JSON roto; si contiene solo espacios/vacío → `"numCat":,`; SUPUESTO numérica) |
| `numFEP` | número | `LicenciaJugador` |
| `nombre`, `apellido1`, `apellido2` | texto | `RTRIM` (NULL → `""`) |

Ejemplo: `[{"numCat":50001,"numFEP":100001,"nombre":"NOMBRE","apellido1":"APELLIDO","apellido2":"APELLIDO"},{"numCat":50002,"numFEP":100002,"nombre":"NOMBRE","apellido1":"APELLIDO","apellido2":""}]`

### Bugs y riesgos
- ⚠️ **Volcado completo** de nombre, apellidos y licencia (menores incluidos) de todas las fichas con número
  territorial, a cualquier integrador, en cada llamada (pese al nombre «Cat», no filtra federación).
- Rendimiento (sin paginación); orden indefinido; JSON roto con comillas en nombres. Sin escrituras.

---

## `usuarioRegistrado` (`usuarioRegistrado.asp`) — ¿existe DNI + fecha de nacimiento?

### Parámetros
`Org_id`, `Secret_Key`, `dni`, `fechaNacimiento`; todos `limpiar` A (mayúsculas, recortados). `dni` y `fechaNacimiento`
van **entre comillas**.

### Orden de comprobación
`final` hace `response.end`: gana la primera.
1. Credenciales → `001`.
2. `dni` vacío → `002`.
3. `fechaNacimiento` vacío → `002`.
4. `IsNumeric(Left(fechaNacimiento,2))` falso → `002` (`1/1/2010` → `"1/"` no es número → `002`).
5. `IsNumeric(Right(fechaNacimiento,4))` falso → `002` (ISO `2010-12-25` → `"2-25"` → `002`).
6. Consulta → `100`.

Fecha que pasa las comprobaciones pero no es fecha (`12XX2010`, `31/02/2010`) → error de conversión de SQL → **500**
(l. 41). La conversión texto→fecha depende del `DATEFORMAT`/idioma del login de SQL Server (SUPUESTO `dmy`: `25/12/2010`
funciona; con `mdy` → 500).

### Consulta
l. 40: `SELECT SFEP_Fichas.DNI, SFEP_Fichas.FechaNac FROM SFEP_Fichas WHERE SFEP_Fichas.DNI='<dni>' AND
SFEP_Fichas.FechaNac='<fechaNacimiento>'`. Si `FechaNac` guarda hora distinta de 00:00, no coincide nunca (SUPUESTO).
DNI comparado en mayúsculas (intercalación CI, SUPUESTO).

### Respuesta — forma exacta (la misma en todos los casos)
```
{"result":"100", "exists":"true"}
```
- `exists` es **texto** (`"true"`/`"false"` entre comillas), no booleano; espacio antes de `"exists"`.
- Con estado distinto de `100` → `"false"` (`{"result":"001", "exists":"false"}`, `{"result":"002", "exists":"false"}`).
- `100` + sin fila → `"false"`; con fila → `"true"`.

### Bugs y riesgos
- ⚠️ **Oráculo de identidad** sin límite de intentos: conocido un DNI, se averigua la fecha de nacimiento probando
  ~36 500 fechas (y confirma que esa persona está federada). Cualquier integrador, cualquier federación.
- 500 con fechas no válidas. Sin escrituras.

---

## Hallazgos transversales

- **Ninguna filtra por la federación de las credenciales**; tres reciben la federación como parámetro.
- **Datos personales**: `Datos_Ficha` (todo, incluidos **datos bancarios y de salud**), `Info_Jugador` (DNI, nacimiento,
  email), `Jugadores` (DNI, nacimiento, domicilio, email, en masa), `API_NumFEP_Cat` (nombres y licencias, en masa),
  `usuarioRegistrado` (oráculo DNI + nacimiento). Menores incluidos en todas.
- **Escrituras**: solo `Ficha.asp:172` (`ClubLicenciaOriginal`). Además, llamada a un tercero con credenciales en el
  código (`Ficha.asp:69`).
- **Inyección**: libre en `Jugadores` (cuerpo JSON); en contexto numérico en el resto (`NumLicencia`, `numlicencia`,
  `Fed`, `federacion`), limitada por `limpiar`, pero en `Datos_Ficha` alcanza el `UPDATE`.
- **Arrastres**: `tipo` en `tarifas.asp:49–56`.
- **Clave de estado**: `result` salvo `API_NumFEP_Cat` (`resultado` en el error; array sin estado en el éxito).
- **Formatos**: `"data": []` / `"Jugadores": {}` / `"jugador": {}` / `"Tarifas": []` en los errores, cada uno con su
  espacio; `exists` texto; `LicenciaSilla` y `renovadojug` (de `Jugadores`) booleanos sin comillas; `renovadojug` de
  `Datos_Ficha` texto.

## Esquema de pruebas (tipos SUPUESTOS)

| Tabla | Columnas (tipo supuesto) |
|---|---|
| `SFEP_Federaciones` | `IdFederacion int`, `Org_id nvarchar(50)`, `Secret_Key nvarchar(100)`, `Abreviatura char(10) NULL` |
| `SFEP_Fichas` | `IdFicha int PK`, `LicenciaJugador int`, `Nombre/Apellido1/Apellido2 nvarchar(100) NULL`, `NombreCompleto nvarchar(300) NULL`, `DNI nvarchar(20) NULL`, `FechaNac datetime NULL`, `Genero char(1) NULL`, `Email`, `Movil`, `Domicilio`, `Localidad`, `CP nvarchar NULL`, `Provincia int NULL`, `Nacionalidad int NULL`, `SegundaNacionalidad int NULL`, `Discapacitado char(1) NULL`, `Foto char(1) NULL`, `NumSIP nvarchar NULL`, `IBAN`, `Banco`, `Oficina`, `DC`, `Cuenta nvarchar NULL`, `NumTerritorial int NULL` |
| `SFEP_Licencia` | `IdLicencia int`, `Tipo char(1)`, `Año int`, `Tramitado char(1) NULL`, `Federacion int NULL`, `ClubLicencia nvarchar(20)`, `ClubLicenciaOriginal nvarchar(20) NULL`, `ClubNacional nvarchar(20) NULL`, `Precio money NULL`, `TorneoAut nvarchar NULL`, `FechaFinLicencia1 datetime NULL` |
| `SFEP_Clubes` | `IdClub int` (o texto), `Club nvarchar(200) NULL` |
| `SFEP_RankingFinal` | `NumLicencia int`, `TipoRanking int`, `IdFederacion int`, `Posicion int NULL`, `puntos float NULL` |
| `SFEP_Ranking_Tipos` | `TipoRanking int`, `IdFederacion int`, `Ranking nvarchar(100)`, `SumaDeRankings char(1)`, `Visible char(1)` |
| `SFEP_Provincias` | `IdProvincia int`, `Provincia nvarchar(50)` |
| `JugadorUltimoAno` (vista) | `LicenciaJugador int`, `Tipo char(1)`, `Ano int` |
| `SFEP_TarifasLicencia` | `IdTarifa int PK`, `IdFederacion int`, `Ano nvarchar(4)` o `int`, `Texto nvarchar(200) NULL`, `Tipo char(1)`, `AnoInicial int NULL`, `AnoFinal int NULL`, `Precio money NULL` |

Casos que conviene sembrar: ficha con `SegundaNacionalidad` NULL; licencia del año con `ClubLicenciaOriginal` NULL (para
el `UPDATE`) y otra con club inexistente; `ClubNacional` inexistente; federación 14 (`NumSIP`); ranking con
`Posicion`/`puntos` ≥ 1000; `Precio` decimal; persona con licencia de jugador y de técnico; nombres con `TOP`, `CHR`,
`/`, `&`, `"`, tildes y `Ñ`; tarifa con `Tipo` en minúscula (arrastre); `FechaNac` NULL y con hora; `NumTerritorial`
NULL. Para Sunpad, un doble del servicio con las tres respuestas: no encontrado (texto exacto), éxito y otro error.

## Dudas abiertas / decisiones pendientes

| Tema | Duda |
|---|---|
| `UPDATE` de `Datos_Ficha` | ¿La fachada lo reproduce (y con consulta parametrizada) o se traslada a un proceso de gestión? Hoy otros procesos pueden depender de que `ClubLicenciaOriginal` se rellene al consultar |
| Sunpad | Formato real de la respuesta (posiciones de `id:`, `,estado`, `n:`, `fecha_validez_acceso:`); ¿la fachada llama al servicio (con credenciales en configuración y tiempo de espera) o lee el nivel de la BD (`SFEP_Licencia.cadenasunpad`/`fechasunpad`, `SFEP_Fichas`…)? |
| Datos personales | Cuenta bancaria, SIP, discapacidad, DNI, domicilio, menores: decisión pendiente, junto con las de Rankings, Competición y Ligas |
| `Jugadores` | Claves ausentes del cuerpo (¿500 o `Empty`?), `page` fuera de rango, caracteres no ASCII en `Busqueda`: verificar en sombra |
| Regional | `fechanac` sin formato, `formatnumber` de rankings y `CDbl` del nivel: confirmar es-ES en sombra |
| `IdTarifa` | No aparece en el catálogo; confirmar que existe |
