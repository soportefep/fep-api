# API antigua · Ligas por equipos

> **Estado (30/11/2026)**
>
> | Operación | Estado |
> |---|---|
> | `Ligas_Listado`, `Ligas_Info`, `Ligas_Categorias`, `Ligas_Clasificacion`, `Ligas_DatosEquipo`, `Ligas_DetalleEquipo`, `Ligas_Documentos`, `Equipos_Listado` | ✅ Fachada Legacy |
> | `Ligas_Calendario`, `Ligas_DetalleEliminatoria`, `Ligas_EquiposEliminatoria`, `Ligas_ActaEliminatoria`, `Ligas_AccesoActa` | ✅ Fachada Legacy |
> | `Ligas_ControlAcceso` | **No se reproduce**: comprobación de la clave con inyección SQL (`' OR '1'='1` entra en cualquier equipo); hoy todos sus errores dan 500 |
> | `Ligas_DatosNuevoJugador` (`DatosNuevoJugador.asp`), `Ligas_ActualizarActa`, `Ligas_ModificarEquipo` | Con las escrituras y el login (datos personales de cualquier licencia / escrituras) |
>
> ⚠️ **Para sistemas**: `Ligas_DatosEquipo` publica la clave de cualquier equipo (ids consecutivos) y `Ligas_ControlAcceso`
> deja entrar con inyección SQL; `gestion/Liga_Acta_Pdf.asp` parece accesible sin sesión, concatena parámetros en el SQL y
> escribe PDF en disco. Ver `docs/migracion-produccion.md`.

## Decisiones de lo ya migrado

| Tema | Decisión |
|---|---|
| Fachada | Las 7 rutas con la misma forma (clave `resultado`; `"Calendario"` en los errores de `Ligas_Categorias`; `"Equipo"` en los de `Equipos_Listado` y `Ligas_DetalleEquipo`), los mismos datos (variante A de `limpiar`; `escape` + la `limpia2` de `Ligas_Info`, que borra todo «09» y deja las comillas como «22») y el mismo orden de comprobación. Se reproducen: el género que arrastra el grupo anterior en `Ligas_Categorias`, `JornadasJugadas` sin empates, jugadores borrados en `Ligas_DetalleEquipo`, el equipo de cualquier liga, y `Fechainscripcion` = `IdEquipo` leído como fecha en `Equipos_Listado` |
| Integrador especial de `Ligas_Categorias` | El ASP compara el `Org_id` con un número escrito en el código y le añade `Fase` y `TipoLiga`. Aquí ese `Org_id` es configuración (`Legacy:OrgIdGruposConFase`, fuera del repositorio). `Fase` sale con el NÚMERO de fase (ADO devuelve la primera columna `Fase`): SUPUESTO a confirmar en sombra |
| Diferencias deliberadas | Con credenciales malas, `Ligas_Listado`, `Ligas_Info`, `Ligas_Clasificacion` y `Ligas_Documentos` responden el «Seleccionado la liga» que pretendían (hoy, 500). Liga o equipo inexistente, liga sin grupos o texto NULL (hoy, 500): respuesta vacía. Un número en texto: 400. Orden estable donde el ASP no ordenaba. Los jugadores de cada equipo de `Equipos_Listado`, en la misma consulta (hoy, una por equipo). Textos siempre con JSON válido |
| Clave de los equipos | **Decisión (30/11/2026): `Ligas_DatosEquipo` sigue devolviendo la clave de cualquier equipo, como hoy**, junto con el teléfono y el email del capitán. Riesgo conocido y comunicado (cualquier integrador puede obtener la clave de todos los equipos, con ids consecutivos). La cara nueva no la devolverá nunca |
| Datos personales | `Equipos_Listado` sigue enviando el teléfono y el email del capitán y el DNI, teléfono y email de cada jugador (menores incluidos), como hoy: **decisión pendiente**, junto con las de Rankings y Competición |
| Calendario, eliminatorias y actas (fachada) | Las 5 rutas con la misma forma (clave `result` en `Ligas_AccesoActa`; `"Equipo": []` en los errores del detalle y de los equipos de la eliminatoria; `{"resultado":"…"}` en los del acta), los mismos estados y el mismo orden de comprobación (en `Ligas_AccesoActa`, credenciales primero). Se reproducen: el género que arrastra, `Descansa` mirando solo el último equipo del grupo y solo con 1–19 equipos, nombres sin `RTRIM` donde el ASP no lo hacía, el partido 2 del detalle con otro orden de campos, la clave `JugVisitante` en los partidos 2–6 del acta, `WOLocal`/`WOVisitante` siempre «N», el doble espacio y las entidades HTML de `EstadoActa`, `" vs"` sin espacio en `Ligas_AccesoActa`, el enlace `Plantilla` a `gESTION/Liga_Acta_Pdf.asp` y los partidos que desaparecen del detalle si una licencia no tiene ficha |
| Diferencias deliberadas (calendario y actas) | Los errores de `Ligas_Calendario` («Selecciona la liga», «001») responden la forma que pretendía el ASP (hoy, siempre 500), con `Liga` vacía y grupo/jornada `null` si no son números. Sin grupo: el de menor id; sin jornada: la próxima por fecha (el ASP no ordenaba: comparar en sombra con jornada explícita). Liga, grupo o eliminatoria inexistentes, fechas de jornada o propuestas NULL, actas confirmadas sin fecha (hoy, 500): respuesta vacía o «Pendiente de Asignar». Número de equipo sin fila (hoy, JSON roto): `null`. La jornada se usa como número (hoy, sin `limpiar` y con inyección SQL). Un número en texto: 400. «La primera fila» sin orden del ASP: la de menor id. Lo que el ASP consultaba por eliminatoria o por equipo, en la misma ida a la BD |
| Datos personales (eliminatorias) | `Ligas_DetalleEliminatoria` envía la licencia y el nombre y primer apellido de los jugadores, y `Ligas_ActaEliminatoria` sus licencias, de cualquier liga a cualquier integrador, como hoy: **decisión pendiente**, con las anteriores |
| Cara nueva | Pendiente: con las páginas de ligas de la web (`/api/v1/competicion/ligas/…`, sin datos personales ni claves) |

---

No se ha abierto `include\conexionSQL.inc`. Las 8 operaciones son de **lectura** (ninguna escribe en la BD).

| Ruta pública | Fichero | Para qué |
|---|---|---|
| `/API/Produccion/Ligas_Listado` | `Ligas_Listado.asp` | Equipos inscritos en **un grupo** de una liga (pese al nombre, no lista ligas) |
| `/API/Produccion/Ligas_Info` | `Ligas_Info.asp` | Texto de información de inscripción de la liga (`SFEP_Torneos.InfoInscripcion`) |
| `/API/Produccion/Ligas_Categorias` | `Ligas_Categorias.asp` | Grupos (categorías) visibles de una liga; para un integrador concreto, también la fase |
| `/API/Produccion/Ligas_Clasificacion` | `Ligas_Clasificacion.asp` | Clasificación de un grupo de liga |
| `/API/Produccion/Ligas_DatosEquipo` | `Ligas_DatosEquipo.asp` | Ficha completa de un equipo **con teléfono, email y clave de acceso del equipo** y sus jugadores |
| `/API/Produccion/Ligas_DetalleEquipo` | `Ligas_DetalleEquipo.asp` | Ficha pública de un equipo (nombre, grupo, capitán) y sus jugadores |
| `/API/Produccion/Ligas_Documentos` | `Ligas_Documentos.asp` | Documentos adjuntos de la liga (enlaces) |
| `/API/Produccion/Equipos_Listado` | `Equipos_Listado.asp` | Todos los equipos de un torneo **con teléfono/email del capitán y DNI, teléfono y email de cada jugador** |

## Comunes a las 8

- Parámetros por `request("…")` (busca en QueryString, Form, Cookies, ClientCertificate, ServerVariables, en ese
  orden): GET o POST indistinto. Todos pasan por `limpiar()` (variante **A**, ver abajo) → **en mayúsculas y
  recortados**. Sin valores por defecto salvo el `grupo` de `Ligas_Listado`/`Ligas_Clasificacion`.
- Credenciales: `SELECT SFEP_Federaciones.IdFederacion FROM SFEP_Federaciones WHERE SFEP_Federaciones.Org_id='…' AND
  SFEP_Federaciones.Secret_Key='…'` (tras `limpiar`, con comillas). **Ninguna** usa `rs_secret("IdFederacion")`:
  **ninguna filtra por la federación de las credenciales** (cualquier integrador ve ligas, equipos, teléfonos, DNI y
  claves de **cualquier** federación).
- SQL concatenado, números **sin comillas** → texto donde va un número = **error 500** (y, como `limpiar` no protege un
  contexto numérico, inyección de expresiones sin `SELECT`, `=`, `'`, `;`, `<`, `>`; ver riesgos).
- JSON escrito a mano con `response.write`, **sin escapar** (salvo `Ligas_Info`); `Response.ContentType =
  "application/json"` + `response.Charset="utf-8"` → `Content-Type: application/json; charset=utf-8`; HTTP 200 en los
  casos controlados. La clave de estado es **`resultado`** (no `result`) en las 8.
- Estados: textos (`"OK"`, `"Selecciona la liga"`, `"Selecciona un equipo"`, `"Selecciona un torneo"`,
  `"Seleccionado la liga"`) y `"001"` (credenciales) en algunas.
- Los 8 ficheros empiezan igual que el resto (`<%@LANGUAGE="VBSCRIPT" CODEPAGE="65001"%>` CRLF, línea vacía,
  `<!--#INCLUDE Virtual="/include/conexionSQL.inc"-->` CRLF, `<%`): mismo prefijo de bytes antes del `{` que se describe
  en `competicion-cuadros.md` (SUPUESTO). Ficheros en UTF-8 sin BOM, CRLF; los literales con tilde/ñ (`Á`, `Categoría`,
  `año`) están bien codificados.
- **Reescritura** (`web.config`, l. 892–914, 948–951, 1079–1082): prefijos sin `$` (`/API/Produccion/Ligas_InfoXYZ`
  también llega). No hay solapamientos entre estas reglas. La de `Equipos_Listado` (l. 1080) está **después** de la
  regla `https` (l. 1020, `stopProcessing="true"`): por HTTP plano se redirige con 303 a
  `https://{host}/API/Produccion/Equipos_Listado` (sin `.asp`); el resto se reescribe antes y se redirige a la URL `.asp`
  (SUPUESTO, igual que en cuadros).
- Errores de script: mismo comportamiento que en `competicion-cuadros.md` (`errorMode="Detailed"`: 500 con el texto del
  error, probablemente precedido del trozo de JSON ya escrito en el búfer). SUPUESTO.
- `Option Explicit` no se usa: variables sin declarar valen `Empty`.

## Tablas comunes

Columnas confirmadas con `fep-api/docs/bd/catalogo-tablas.csv`.

| Tabla | Qué es (lo que se deduce del uso) |
|---|---|
| `SFEP_Federaciones` | Credenciales: `IdFederacion`, `Org_id`, `Secret_Key` |
| `SFEP_Torneos` | La liga es un torneo: `IdPrueba`, `Torneo` (nombre), `Año`, `InfoInscripcion`; **también tiene `Categoria` y `Genero`** (relevante para los `ORDER BY`) |
| `SFEP_Torneos_Ligas` | Grupos/categorías de la liga: `IdCat` (id del grupo), `IdPrueba`, `Categoria` (nombre del grupo), `Genero`, `Visible`, `Borrado`, `TipoCuadro`, `Fase` (número de fase = `Orden`), `NumJugMin`, `NumJugMax` |
| `SFEP_Torneos_Ligas_Fases` | Nombre de cada fase: `IdPrueba`, `Orden`, `Fase` (texto) |
| `SFEP_Inscripciones_Equipos` | Equipo inscrito: `IdEquipo`, `IdPrueba`, `Grupo` (= `IdCat`), `Equipo` (id del club), `NombreEquipo`, `Aceptado`, `Borrado`, `Genero`, `FechaInsc`, `Quien`, `Capitan`, `Telefono`, `Email`, **`Aleatorio` (contraseña del equipo)**, `Observaciones`, `Puntos` |
| `SFEP_Inscripciones_Equipos_Jugadores` | Jugadores del equipo: `IdEquipo`, `NumLicencia`, `Nombre`, `Apellido1`, `Apellido2`, `Categoria`, `Puntos`, `DNI`, `Telefono`, `Email`, `FechaNac`, `Borrado` |
| `SFEP_Torneos_Liguilla` | Clasificación: `IdPrueba`, **`Categoría`** (con tilde; aquí guarda el `IdCat`), `Posicion`, `NumPareja` (id de equipo), `Pareja` (nombre), `Puntos`, `EG`, `EE`, `EP`, `PG`, `PP`, `SetG`, `SetP`, `JG`, `JP`, `Sanciones` |
| `SFEP_Torneos_Adjuntos` | Documentos: `IdArchivo`, `IdTorneo` (= `IdPrueba`), `Archivo`, `Icono`, `Link` (descripción) |
| `SFEP_Clubes` | `IdClub`, `Club` |

`Aleatorio` **es la contraseña del equipo**: `LIgas_ControlAcceso.asp:40` valida el acceso del equipo con
`IdEquipo=… AND Aleatorio='<password>'`, y `Ligas_ModificarEquipo.asp:71` la actualiza como `clave`.

## La función `limpiar()`: variantes de este grupo

Extraída de cada fichero y comparada con `diff` contra la de `provincias.asp`:

| Variante | Ficheros | Diferencia con la A |
|---|---|---|
| A | Los 8 | — (**idénticas** byte a byte: `UCASE`, `rtrim`, `ltrim`, tildes de mayúsculas, `'`→`´`, `=`→`.`, …, `;`→`,`, `&`→` AND `, `DROP`→`.`) |

Como en el resto de ficheros, las sustituciones en minúsculas (`CurDir`, `exists`, `script`, `http`, `style`) nunca
coinciden. Consecuencia: todos los parámetros llegan en **mayúsculas** y sin espacios en los extremos (`grupo=abc` →
`ABC`). `%` → `&#37;`, `<` → `&#60;`, `>` → `&#62;`, `&` → ` AND ` (el `&` de las entidades anteriores también: `>` acaba
como ` AND #62,`).

Funciones auxiliares que llevan algunos ficheros (`Ligas_Listado`, `Ligas_Info`, `Ligas_Clasificacion`,
`Ligas_Documentos`): `limpia2`, `escape`, `escapeSequence`, `padLeft`, `clone` (**definida dos veces**, `private` y
`public`; igual que en `Cuadro.asp`, que funciona en producción → VBScript lo acepta y vale la última), y
`escapeJSONSquence2`/`padLeft2` (código muerto, asignan a nombres equivocados). **Solo `Ligas_Info` las usa.**
- `escape(val)` (propia, tapa a la `Escape` de VBScript): cada carácter 0x00–0x1F, `"` (0x22) y `\` (0x5C) se cambia por
  sus **2 dígitos hex en mayúsculas** (`\r`→`0D`, `\n`→`0A`, tab→`09`, `"`→`22`, `\`→`5C`). `escape("")` → `Empty` (→ `""`).
- `limpia2` de **`Ligas_Info`** (distinta de la de los otros 3 y de `Cuadro.asp`):
  ```diff
   elvalor=replace(valor,"0D0A09","")
  +elvalor=replace(elvalor,"09","")
   limpia2=replace(elvalor,"0D0A","")
  ```
  La línea extra **borra todo `09`**, también los del texto del usuario (`"hasta el 09/03/2026"` → `"hasta el /03/2026"`,
  `"2009"` → `"20"`).

---

## `Ligas_Listado` (`Ligas_Listado.asp`) — equipos de un grupo

### Parámetros
`Org_id`, `Secret_Key`, `Liga` (IdPrueba), `grupo` (IdCat; opcional). Todos con `limpiar`. **Ojo**: la consulta de grupos
(l. 25) usa `request("Liga")` **en crudo**, sin `limpiar`.

### Orden de comprobación
1. Credenciales (l. 13–18) → `call final("Seleccionado la liga")`. Pretende devolver ese estado, pero `final` recorre
   `rs_equipos`, que no existe (`Empty`) → **error 500** (l. 47, «Object required»), tras escribir
   `{"resultado":"Seleccionado la liga","Equipos": [`. **Con credenciales malas siempre hay 500.**
2. No hay comprobación de `Liga` vacía: `Liga` vacío o no numérico → SQL roto en l. 22 → **500**.
3. `grupo` vacío → se toma el `IdCat` de la **primera fila** de los grupos (l. 28–29); si la liga no tiene grupos visibles
   → **500** (EOF). `grupo` no numérico → **500** (l. 35, sin comillas). No se valida que el grupo sea de la liga (pero
   la consulta filtra por `IdPrueba`).

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 13 | Credenciales | |
| 2 | 22 | `SELECT * FROM SFEP_Torneos WHERE IdPrueba=<Liga>` | **No se usa** (solo provoca el 500 si `Liga` no es numérico) |
| 3 | 25 | `SFEP_Torneos_Ligas.*` ⋈ `SFEP_Torneos` por `IdPrueba`, `IdPrueba=<request("Liga") crudo>`, `Borrado='N'`, `Visible='S'`, `ORDER BY Genero, Categoria` | Siempre se ejecuta. `Genero`/`Categoria` existen en ambas tablas; SQL Server las resuelve contra la lista `SFEP_Torneos_Ligas.*` (SUPUESTO; si no, «ambiguous column» → 500 siempre). Empates (mismo género y nombre) sin desempate → el grupo por defecto puede variar |
| 4 | 35 | `SFEP_Inscripciones_Equipos.*` con `IdPrueba=<Liga>`, `Grupo=<grupo>`, `Borrado='N'` | **Sin `ORDER BY`**: orden indefinido. Incluye equipos no aceptados |

### Respuesta OK — forma exacta
```
{"resultado":"OK","Equipos": [{"idequipo":n,"idclub":"…","nombreequipo":"…","aceptado":"SI|NO"},{…}]}
```
(espacio solo en `"Equipos": [`; entre elementos `,{`.)

| Campo | Tipo | Cálculo |
|---|---|---|
| `idequipo` | número | `IdEquipo` tal cual (NULL → `"idequipo":,` JSON roto) |
| `idclub` | texto | `RTRIM(Equipo)` (NULL → `""`) |
| `nombreequipo` | texto | `RTRIM(NombreEquipo)` (NULL → `""`) |
| `aceptado` | texto | `"SI"` si `Aceptado="S"` exacto; si no (incluido NULL o `"S "` con relleno) `"NO"` |

Sin equipos: `{"resultado":"OK","Equipos": []}`.

Ejemplo: `{"resultado":"OK","Equipos": [{"idequipo":5012,"idclub":"123","nombreequipo":"CLUB PADEL A","aceptado":"SI"},{"idequipo":5013,"idclub":"124","nombreequipo":"CLUB PADEL B","aceptado":"NO"}]}`

### Bugs y riesgos
- 500: credenciales malas (l. 16 → 47); `Liga` vacío/texto (l. 22); liga sin grupos y sin `grupo` (l. 29); `grupo` texto (l. 35).
- **Inyección SQL** (l. 25): `request("Liga")` sin `limpiar`. Para llegar a l. 25 la versión «limpiada» tiene que ser
  SQL válido en l. 22, lo que restringe el ataque, pero expresiones como `1 OR 1 LIKE 1` pasan las dos (devuelve los
  grupos de todas las ligas) y sirven de oráculo booleano.
- JSON roto: comillas o `\` en `Equipo`/`NombreEquipo`; `IdEquipo` NULL.
- Sin datos personales.

---

## `Ligas_Info` (`Ligas_Info.asp`) — texto de información

### Parámetros y orden
`Liga` (`limpiar`).
1. Credenciales → `final("Seleccionado la liga")`, pero `final` lee `rs_torneo("infoinscripcion")` sin recordset →
   **500** (l. 32) tras escribir `{"resultado":"Seleccionado la liga",`. **Credenciales malas → siempre 500.**
2. `Liga` vacío o texto → **500** (l. 22). Liga inexistente → **500** (l. 32, EOF).

### Consulta
`SELECT * FROM SFEP_Torneos WHERE SFEP_Torneos.IdPrueba=<Liga>` (l. 22). Sin filtros de visible/borrado.

### Respuesta OK
```
{"resultado":"OK","info":"…"}
```
`info` = `limpia2(escape(InfoInscripcion))` (variante de `limpia2` con borrado de `09`):
- `"` → `22`, `\` → `5C`, CRLF desaparece (líneas pegadas sin espacio), CR+LF+TAB desaparece, **tab y cualquier `09`
  del texto desaparecen**, LF suelto → `0A`, CR suelto → `0D`; un `0D0A` escrito por el usuario también se borra. El
  borrado de `09` puede formar nuevos `0D0A` (CR, TAB, LF → `0D090A` → `0D0A` → borrado).
- HTML (`<a href="x">`) sale como `<a href=22x22>`. JSON siempre válido.
- `InfoInscripcion` vacío → `""`. **NULL → 500** (`len(Null)` → `for i = 1 to Null`, «Invalid use of Null»; SUPUESTO,
  y `Datos_Torneo.asp:130` comprueba `isnull` antes de llamar a `escape`, lo que apunta a lo mismo).

Ejemplo: `{"resultado":"OK","info":"Inscripción hasta el /12/2026.Pago en 22secretaría22."}` (origen:
`Inscripción hasta el 09/12/2026.\r\nPago en "secretaría".`).

### Riesgos
500 con credenciales malas, liga inexistente o sin texto; texto mutilado (`09`, comillas como `22`).

---

## `Ligas_Categorias` (`Ligas_Categorias.asp`) — grupos de la liga

### Parámetros y orden
`liga` (`limpiar`). Cada `final` termina con `response.end` → **gana la primera** que falla:
1. `liga` vacío → `{"resultado":"Selecciona la liga","Calendario": []}` (antes de mirar las credenciales).
2. Credenciales → `{"resultado":"001","Calendario": []}`.
3. `liga` no numérico → **500** (l. 26). Liga inexistente o sin grupos → OK con lista vacía.

Forma de error exacta: `{"resultado":"…",` + `"Calendario": []}` (espacio tras `:`; la clave es `Calendario`, no `Grupos`).

### Consultas
- l. 26: `SELECT * FROM SFEP_Torneos WHERE IdPrueba=<liga>` (**no se usa**).
- **Rama especial** (l. 28): `if Org_id=<número>` — hay un `Org_id` literal en las líneas 28 y 73 (identificador de
  integrador; no se reproduce aquí). `Org_id` es texto (tras `limpiar`) comparado con un literal numérico: VBScript
  convierte el texto a número, así que funciona si coincide (SUPUESTO; con un `Org_id` no numérico podría dar falso o
  «Type mismatch» → 500; a verificar). Para ese integrador (l. 29):
  `SFEP_Torneos_Ligas.*, SFEP_Torneos_Ligas_Fases.Orden, SFEP_Torneos_Ligas_Fases.Fase FROM (SFEP_Torneos ⋈
  SFEP_Torneos_Ligas por IdPrueba) ⋈ SFEP_Torneos_Ligas_Fases ON IdPrueba AND SFEP_Torneos_Ligas.Fase = Fases.Orden`,
  `IdPrueba=<liga>`, `Borrado='N'`, `Visible='S'`, `ORDER BY SFEP_Torneos.Categoria, SFEP_Torneos_Ligas_Fases.Orden`.
  - `SFEP_Torneos.Categoria` es la del **torneo** (igual en todas las filas): en la práctica ordena solo por `Orden`;
    los grupos de la misma fase salen **sin desempate**.
  - INNER JOIN: los grupos sin fase en `Ligas_Fases` **no salen**.
- Resto (l. 32): `SFEP_Torneos_Ligas.*` ⋈ `SFEP_Torneos`, mismos filtros, `ORDER BY Genero, Categoria` (columnas de
  `SFEP_Torneos_Ligas`, SUPUESTO como en `Ligas_Listado`; empates de género+nombre sin desempate).

### Respuesta OK — forma exacta
Normal:
```
{"resultado":"OK","Grupos":[{"Genero":"Masculino","Idgrupo":n,"Grupo":"…"},{…}]}
```
Integrador especial:
```
{"resultado":"OK","Grupos":[{"Fase":"…","TipoLiga":"Cuadro|Liga","Genero":"…","Idgrupo":n,"Grupo":"…"}]}
```
(sin espacio en `"Grupos":[`; vacío → `{"resultado":"OK","Grupos":[]}`.)

| Campo | Tipo | Cálculo |
|---|---|---|
| `Fase` | texto | `rs("Fase")`: hay **dos columnas `Fase`** (`SFEP_Torneos_Ligas.Fase`, numérica, que llega antes por el `.*`, y `SFEP_Torneos_Ligas_Fases.Fase`, el nombre). ADO devuelve la **primera** → sale el **número de fase entre comillas** (`"2"`), no el nombre (SUPUESTO fuerte). Sin `RTRIM` |
| `TipoLiga` | texto | `"Cuadro"` si `RTRIM(TipoCuadro)="S"`; si no (también NULL) `"Liga"` |
| `Genero` | texto | `M` → `Masculino`, `F` → `Femenino`, `X` → `Mixto`. **Sin `case else` y la variable no se reinicia**: cualquier otro valor (NULL, minúscula, `"M "` con relleno) **arrastra el de la fila anterior**; en la primera fila, `""` |
| `Idgrupo` | número | `IdCat` |
| `Grupo` | texto | `RTRIM(Categoria)` (NULL → `""`) |

Ejemplo: `{"resultado":"OK","Grupos":[{"Genero":"Femenino","Idgrupo":301,"Grupo":"1ª FEMENINA"},{"Genero":"Masculino","Idgrupo":300,"Grupo":"1ª MASCULINA"}]}`

### Riesgos
500 con `liga` texto; `Genero` arrastrado (l. 60–67); `Fase` con el número en vez del nombre (l. 29/79); comillas en
`Categoria`/`Fase` → JSON roto; comportamiento distinto según el integrador (lógica de un cliente en el código).

---

## `Ligas_Clasificacion` (`Ligas_Clasificacion.asp`) — clasificación de un grupo

### Parámetros y orden
`Liga`, `grupo` (`limpiar`; l. 25 usa `request("Liga")` **crudo**, como `Ligas_Listado`).
1. Credenciales → `final("Seleccionado la liga")` → lee `rs_torneo("torneo")` sin recordset → **500** (l. 45) tras
   `{"resultado":"Seleccionado la liga",`. **Credenciales malas → siempre 500.**
2. `Liga` vacío/texto → **500** (l. 22). `grupo` vacío → primer `IdCat` de los grupos (l. 29; sin grupos → **500**).
3. Liga inexistente con `grupo` informado → **500** (l. 45, EOF de `rs_torneo`).
`grupo` va **entre comillas** (l. 35): un texto no da 500, da clasificación vacía.

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 22 | `SELECT * FROM SFEP_Torneos WHERE IdPrueba=<Liga>` | Solo se usa `Torneo` |
| 2 | 25 | Grupos (igual que `Ligas_Listado` #3) | Siempre se ejecuta; inyección con el valor crudo |
| 3 | 35 | `SELECT SFEP_Torneos_Liguilla.Posicion, SFEP_Torneos_Liguilla.* FROM SFEP_Torneos_Liguilla WHERE IdPrueba=<Liga> AND Categoría='<grupo>' ORDER BY Posicion` | No filtra `Genero`, `Nivel` ni `Cuadro`. `Posicion` duplicada (misma columna, inocuo). Empates de `Posicion` sin desempate |

### Respuesta OK — forma exacta
```
{"resultado":"OK","Liga":"…","Clasificacion": [{"Posicion":n,"idEquipo":n,"Equipo":"…","JornadasJugadas":n,"Puntos":n,"JornadasGanadas":n,"JornadasPerdidas":n,"PartidosGanados":n,"PartidosPerdidos":n,"SetsGanados":n,"SetsPerdidos":n,"JuegosGanados":n,"JuegosPerdidos":n}]}
```
- `Liga`: `RTRIM(SFEP_Torneos.Torneo)`, sin escapar.
- `Equipo`: `RTRIM(Pareja)`. El resto, números **tal cual** (sin `formatnumber`): `Posicion`, `idEquipo` (`NumPareja`),
  `Puntos`, `EG`, `EP`, `PG`, `PP`, `SetG`, `SetP`, `JG`, `JP`.
- `JornadasJugadas` = `EG + EP`: **no suma los empates (`EE`)**, que existen en la tabla. Si alguno es NULL → `Null` →
  `"JornadasJugadas":,`. (Si fueran columnas de texto, `+` concatenaría; se suponen numéricas.)
- Cualquier número NULL → `"Campo":,` **JSON roto**; un decimal → coma en es-ES → JSON roto (SUPUESTO).
- Sin filas: `{"resultado":"OK","Liga":"…","Clasificacion": []}`.

Ejemplo: `{"resultado":"OK","Liga":"LIGA AUTONOMICA 2026","Clasificacion": [{"Posicion":1,"idEquipo":5012,"Equipo":"CLUB PADEL A","JornadasJugadas":5,"Puntos":13,"JornadasGanadas":4,"JornadasPerdidas":1,"PartidosGanados":12,"PartidosPerdidos":3,"SetsGanados":25,"SetsPerdidos":9,"JuegosGanados":160,"JuegosPerdidos":110}]}`

### Riesgos
500 (l. 16→45, 22, 29, 45); inyección (l. 25); JSON roto (NULL, comillas en `Torneo`/`Pareja`); jornadas jugadas sin
empates (l. 54); no distingue liguillas de distinto género/nivel con el mismo `Categoría`.

---

## `Ligas_DatosEquipo` (`Ligas_DatosEquipo.asp`) — ficha completa de un equipo

### Parámetros y orden (gana la primera, `response.end`)
`liga`, `IdEquipo` (`limpiar`).
1. `liga` vacío → `{"resultado":"Selecciona la liga","Equipo": []}`.
2. `IdEquipo` vacío → `{"resultado":"Selecciona un equipo","Equipo": []}`.
3. Credenciales → `{"resultado":"001","Equipo": []}`.
4. `liga` texto → **500** (l. 31, consulta que **no se usa**); `IdEquipo` texto → **500** (l. 34).
5. Equipo inexistente → **500** (l. 37, `rs_grupo("Grupo")` en EOF). `Grupo` NULL → SQL `IdCat=` roto → **500**.
6. **No comprueba que el equipo pertenezca a `liga`**: cualquier `IdEquipo` de cualquier liga.

### Consultas
| # | Línea | Consulta |
|---|---|---|
| 1 | 31 | `SFEP_Torneos` por `IdPrueba=<liga>` (no se usa) |
| 2 | 34 | `IdEquipo, Grupo` de `SFEP_Inscripciones_Equipos` por `IdEquipo` (sin `Borrado`) |
| 3 | 37 | `IdCat, NumJugMin, NumJugMax` de `SFEP_Torneos_Ligas` por `IdCat=<Grupo>` (sin `Borrado`/`Visible`) |
| 4 | 41 | `Capitan, Equipo, NombreEquipo, Grupo, IdEquipo, Telefono, Email, Aleatorio, Observaciones` + `SFEP_Torneos_Ligas.Categoria` + `SFEP_Torneos.Torneo`: `(SFEP_Torneos_Ligas ⋈ SFEP_Inscripciones_Equipos ON IdCat=Grupo) ⋈ SFEP_Torneos ON IdPrueba`, por `IdEquipo` (sin `Borrado`) |
| 5 | 44 | Jugadores (`IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Puntos, Categoria`) por `IdEquipo`, **sin `Borrado` ni `ORDER BY`** |
| 5b | 54 | Cuenta las filas y hace `rs_jug.movefirst`: con el cursor por defecto (solo hacia delante) ADO **vuelve a ejecutar** la consulta (SUPUESTO); sin `ORDER BY`, el orden de la segunda ejecución tampoco está garantizado |

### Respuesta OK — forma exacta
```
{"resultado":"OK","Datos":{"NombreEquipo":"…","Grupo":"…","Capitan":"…","Telefono":"…","Email":"…","Clave":"…","Obs":"…","NumJugMin":n,"NumJugMax":n,"NumJugInscritos":n},"Equipo":[{"Num":1,"Licencia":n,"Nombre":"…","Apellido1":"…","Apellido2":"…","Categoria":"…","Puntos":"…"}]}
```
(sin espacios; `"Equipo":[` sin espacio en la OK, `"Equipo": []` con espacio en los errores.)

| Campo | Tipo | Cálculo |
|---|---|---|
| `NombreEquipo`, `Capitan`, `Telefono`, `Email`, `Obs` | texto | `RTRIM` (NULL → `""`); `Obs` = `Observaciones` (saltos de línea → JSON roto) |
| `Grupo` | texto | `RTRIM(SFEP_Torneos_Ligas.Categoria)` |
| **`Clave`** | texto | `RTRIM(Aleatorio)` = **contraseña de acceso del equipo** |
| `NumJugMin`, `NumJugMax` | número | tal cual (NULL → JSON roto; grupo borrado → `rs_num` EOF → **500** a mitad de respuesta, l. 85) |
| `NumJugInscritos` | número | nº de filas de jugadores (**incluye borrados**) |
| `Num` | número | 1, 2, 3… |
| `Licencia` | número | `NumLicencia` sin comillas (NULL → JSON roto) |
| `Nombre`, `Apellido1`, `Apellido2`, `Categoria` | texto | `RTRIM` |
| `Puntos` | **texto** | `Puntos` tal cual **entre comillas** (decimal → `"3,5"` en es-ES; NULL → `""`) |

Si la consulta 4 no devuelve fila (equipo cuyo grupo no está en `SFEP_Torneos_Ligas` o sin torneo) → **500** en l. 78,
tras escribir `{"resultado":"OK","Datos":{`.

### Riesgos
- ⚠️ **Clave del equipo** (l. 83) de **cualquier** equipo a cualquier integrador: con ella se entra en
  `Ligas_ControlAcceso` y se modifica el equipo (`Ligas_ModificarEquipo`). `IdEquipo` es secuencial → enumerable.
- ⚠️ **Teléfono y email del capitán** (l. 81–82), nombre del capitán, nombres y licencias de los jugadores (pueden ser
  menores: `Categoria`).
- 500 (l. 31, 34, 37, 78, 85); JSON roto (comillas, saltos en `Observaciones`, NULL numéricos).

---

## `Ligas_DetalleEquipo` (`Ligas_DetalleEquipo.asp`) — ficha pública de un equipo

Misma estructura que `Ligas_DatosEquipo` con menos datos.

### Parámetros y orden
Idéntico: `liga` vacío → `"Selecciona la liga"`; `IdEquipo` vacío → `"Selecciona un equipo"`; credenciales → `"001"`;
todos con `{"resultado":"…","Equipo": []}`. `liga`/`IdEquipo` texto → **500** (l. 31/34). Tampoco comprueba que el
equipo sea de la liga.

### Consultas
- l. 31: `SFEP_Torneos` (no se usa).
- l. 34: igual que la #4 de `DatosEquipo` pero solo `Capitan, Equipo, NombreEquipo, Grupo, IdEquipo, Categoria, Torneo`.
- l. 37: jugadores (`IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Puntos`), **sin `Borrado` ni `ORDER BY`**.
  (No hay `movefirst` ni consulta de `NumJugMin/Max`.)

### Respuesta OK
```
{"resultado":"OK","Datos":{"NombreEquipo":"…","Grupo":"…","Capitan":"…"},"Equipo":[{"Num":1,"Licencia":n,"Nombre":"…","Apellido1":"…","Apellido2":"…","Puntos":"…"}]}
```
Mismas reglas de tipos que `DatosEquipo` (`Puntos` entre comillas, `Licencia` sin comillas). Equipo inexistente →
**500** en l. 61 tras `{"resultado":"OK","Datos":{`.

Ejemplo: `{"resultado":"OK","Datos":{"NombreEquipo":"CLUB PADEL A","Grupo":"1ª MASCULINA","Capitan":"NOMBRE APELLIDO"},"Equipo":[{"Num":1,"Licencia":123456,"Nombre":"NOMBRE","Apellido1":"APELLIDO","Apellido2":"APELLIDO","Puntos":"12"}]}`

### Riesgos
500 (l. 31, 34, 61); JSON roto (comillas, `NumLicencia` NULL); jugadores borrados incluidos; nombres + licencia de
jugadores (posibles menores) y nombre del capitán.

---

## `Ligas_Documentos` (`Ligas_Documentos.asp`) — documentos de la liga

### Parámetros y orden
`Liga` (`limpiar`).
1. Credenciales → `final("Seleccionado la liga")` → `rs_adjuntos.eof` sin recordset → **500** (l. 36) tras
   `{"resultado":"Seleccionado la liga","Documentos": [`. **Credenciales malas → siempre 500.**
2. `Liga` vacío/texto → **500** (l. 22).

### Consultas
- l. 22: `SELECT * FROM SFEP_Torneos WHERE IdPrueba=<Liga>` (para `Año`).
- l. 24: `SELECT * FROM SFEP_Torneos_Adjuntos WHERE IdTorneo=<Liga>` — **sin `ORDER BY`** (orden indefinido), sin
  filtro de visibilidad.

### Respuesta OK
```
{"resultado":"OK","Documentos": [{"icono":"…","LinkArchivo":"https://padelfederacion.es/Paginas/Torneos/<Año>/<Archivo>","Descripcion":"…"}]}
```
- `icono`: `Icono` tal cual (sin `RTRIM`; NULL → `""`).
- `LinkArchivo`: dominio fijo + `SFEP_Torneos.Año` + `/` + `Archivo` (sin `RTRIM`, **sin codificar** espacios ni
  caracteres especiales; `Año` NULL → `…/Torneos//archivo`).
- `Descripcion`: `Link` tal cual.
- Liga inexistente sin adjuntos → `{"resultado":"OK","Documentos": []}`; liga inexistente **con** adjuntos → **500**
  (l. 42, `rs_torneo("año")` en EOF).

Ejemplo: `{"resultado":"OK","Documentos": [{"icono":"pdf.png","LinkArchivo":"https://padelfederacion.es/Paginas/Torneos/2026/Normativa liga.pdf","Descripcion":"Normativa"}]}`

### Riesgos
500 (l. 16→36, 22, 42); comillas/`\` en `Archivo`/`Link`/`Icono` → JSON roto; URL con espacios; dominio fijo.

---

## `Equipos_Listado` (`Equipos_Listado.asp`) — equipos de un torneo con datos de contacto

### Parámetros y orden (gana la primera)
`IdTorneo` (= `IdPrueba`; `limpiar`).
1. `IdTorneo` vacío → `{"resultado":"Selecciona un torneo","Equipo": []}`.
2. Credenciales → `{"resultado":"001","Equipo": []}`.
3. `IdTorneo` texto → **500** (l. 27).

### Consultas
- l. 27: `IdPrueba, Genero, IdEquipo, Equipo, FechaInsc, Quien, Capitan, Telefono, Email, Puntos, NombreEquipo` de
  `SFEP_Inscripciones_Equipos` + `SFEP_Clubes.Club`, `SFEP_Clubes INNER JOIN SFEP_Inscripciones_Equipos ON IdClub =
  Equipo`, `IdPrueba=<IdTorneo>`, `Borrado='N'`, `ORDER BY Genero, IdEquipo` (sin empates). INNER JOIN: los equipos cuyo
  `Equipo` no es un club existente **no salen**; si los tipos difieren (`IdClub` numérico y `Equipo` texto no numérico)
  → error de conversión → **500** (SUPUESTO). No filtra `Aceptado` ni grupo.
- l. 74 (**N+1**, una por equipo): jugadores `IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, FechaNac, DNI,
  Telefono, Email, Puntos, Borrado` con `Borrado='N'`, `ORDER BY Apellido1, Apellido2` (empates de apellidos sin
  desempate). `FechaNac` se lee y no se envía.

### Respuesta OK — forma exacta
```
{"resultado":"OK","Equipos":[{"Genero":"…","Fechainscripcion":"dd/MM/yyyy 00:00","idequipo":n,"NombreEquipo":"…","Capitan":"…","Telefono":"…","Email":"…","Puntos":n,"Jugadores":[{"Num":1,"Licencia":n,"Nombre":"…","Apellido1":"…","Apellido2":"…","DNI":"…","Telefono_Jug":"…","Email_Jug":"…","Puntos_Jug":n}]},{…}]}
```
| Campo | Tipo | Cálculo |
|---|---|---|
| `Genero` | texto | `Genero` tal cual (sin `RTRIM`) |
| `Fechainscripcion` | texto | **Bug**: `formatdatetime(IdEquipo,2) & " " & formatdatetime(IdEquipo,4)` — usa el **`IdEquipo` como fecha** (número de días desde 30/12/1899), no `FechaInsc`. `1234` → `"18/05/1903 00:00"`, `45000` → `"15/03/2023 00:00"`. Hora siempre `00:00`. Formato regional (SUPUESTO es-ES) |
| `idequipo` | número | `IdEquipo` |
| `NombreEquipo` | texto | `RTRIM(NombreEquipo)`; si vacío o NULL → `RTRIM(Club)` |
| `Capitan`, `Telefono`, `Email` | texto | `RTRIM` (NULL → `""`) |
| `Puntos` | número | `SFEP_Inscripciones_Equipos.Puntos` tal cual (NULL → JSON roto; decimal → coma) |
| `Jugadores[].Num` | número | 1, 2… (se reinicia por equipo) |
| `Licencia` | número | `NumLicencia` (NULL → JSON roto) |
| `Nombre`, `Apellido1`, `Apellido2`, `DNI`, `Telefono_Jug`, `Email_Jug` | texto | `RTRIM` (NULL → `""`) |
| `Puntos_Jug` | número | `Puntos` tal cual (NULL → JSON roto) |

Sin equipos: `{"resultado":"OK","Equipos":[]}`. Equipo sin jugadores: `"Jugadores":[]`.

### Riesgos
- ⚠️ **DNI, teléfono y email de cada jugador** (l. 88–90) y **teléfono y email del capitán** (l. 70–71) de **todos los
  equipos de cualquier torneo**, a cualquier integrador. Incluye menores (ligas de categorías de edad).
- `Fechainscripcion` falsa (l. 59).
- N+1 (l. 74); JSON roto (comillas en nombres/emails, NULL numéricos).

---

## Hallazgos transversales

- **Credenciales malas → 500** en `Ligas_Listado`, `Ligas_Info`, `Ligas_Clasificacion`, `Ligas_Documentos` (el estado
  `"Seleccionado la liga"` que pretendían nunca llega entero).
- **Ningún filtro por federación** ni comprobación de que el equipo pertenezca a la liga indicada.
- **Inyección**: `request("Liga")` crudo en `Ligas_Listado.asp:25` y `Ligas_Clasificacion.asp:25`; además, en todos los
  ficheros los ids numéricos van sin comillas y `limpiar` no lo impide (expresiones sin `SELECT`/`=`/`'`/`;`/`<`/`>`,
  p. ej. `1 AND UNICODE(DB_NAME()) BETWEEN 100 AND 120`). Si ASP envía el error de SQL al navegador (errorMode
  Detailed), un `CONVERT(INT, DB_NAME())` revela datos en el mensaje (SUPUESTO).
- **Arrastres**: solo `Genero` en `Ligas_Categorias.asp:60–67`.
- **Datos personales/claves**: `Ligas_DatosEquipo` (clave, teléfono, email), `Equipos_Listado` (DNI, teléfono, email de
  jugadores y capitán), nombres y licencias en `DatosEquipo`/`DetalleEquipo`/`Equipos_Listado`.

## Esquema de pruebas (tipos SUPUESTOS)

| Tabla | Columnas (tipo SUPUESTO) |
|---|---|
| `SFEP_Federaciones` | `IdFederacion int`, `Org_id nvarchar(50)`, `Secret_Key nvarchar(100)` |
| `SFEP_Torneos` | `IdPrueba int PK`, `Torneo nvarchar(200)`, `Año int NULL`, `InfoInscripcion nvarchar(max) NULL`, `Categoria nvarchar(50) NULL`, `Genero char(1) NULL` (para reproducir la posible ambigüedad del `ORDER BY`) |
| `SFEP_Torneos_Ligas` | `IdCat int PK`, `IdPrueba int`, `Categoria nvarchar(100) NULL`, `Genero char(1) NULL`, `Borrado char(1)`, `Visible char(1)`, `TipoCuadro char(1) NULL`, `Fase int NULL`, `NumJugMin int NULL`, `NumJugMax int NULL` |
| `SFEP_Torneos_Ligas_Fases` | `IdPrueba int`, `Orden int`, `Fase nvarchar(100)` |
| `SFEP_Inscripciones_Equipos` | `IdEquipo int PK`, `IdPrueba int`, `Grupo int NULL`, `Equipo nvarchar(20) NULL` (id de club como texto), `NombreEquipo nvarchar(200) NULL`, `Aceptado char(1) NULL`, `Borrado char(1)`, `Genero char(1) NULL`, `FechaInsc datetime NULL`, `Quien nvarchar(100) NULL`, `Capitan nvarchar(200) NULL`, `Telefono nvarchar(50) NULL`, `Email nvarchar(200) NULL`, `Aleatorio nvarchar(50) NULL`, `Observaciones nvarchar(max) NULL`, `Puntos int NULL` (o `float`) |
| `SFEP_Inscripciones_Equipos_Jugadores` | `IdEquipo int`, `NumLicencia int NULL`, `Nombre/Apellido1/Apellido2 nvarchar(100) NULL`, `Categoria nvarchar(50) NULL`, `Puntos float NULL`, `DNI nvarchar(20) NULL`, `Telefono nvarchar(50) NULL`, `Email nvarchar(200) NULL`, `FechaNac datetime NULL`, `Borrado char(1)` |
| `SFEP_Torneos_Liguilla` | `IdPrueba int`, `[Categoría] nvarchar(50)`, `Genero char(1)`, `Nivel int`, `Cuadro nvarchar(50)`, `Posicion int NULL`, `NumPareja int NULL`, `Pareja nvarchar(200) NULL`, `Puntos int NULL`, `EG/EE/EP/PG/PP/SetG/SetP/JG/JP int NULL`, `Sanciones int NULL` |
| `SFEP_Torneos_Adjuntos` | `IdArchivo int PK`, `IdTorneo int`, `Archivo nvarchar(255)`, `Icono nvarchar(100) NULL`, `Link nvarchar(255) NULL` |
| `SFEP_Clubes` | `IdClub int` (o `nvarchar`), `Club nvarchar(200) NULL` |

Casos que conviene sembrar: liga sin grupos; grupo con `Genero` NULL o `"m"` (arrastre); dos grupos con el mismo
género+nombre; fase sin fila en `Ligas_Fases`; `InfoInscripcion` NULL, con CRLF, tab, `"`, `\` y `09`; equipo con
`Grupo` inexistente; jugador borrado; NULL en `EG`/`EP`/`NumLicencia`/`Puntos`; adjunto con espacios; `IdEquipo` 45000.

## Propuesta de endpoints nuevos (`/api/v1/competicion/ligas/…`)

Solo lectura, datos sin alterar (sin `limpiar`, JSON siempre válido, números como números, `null` donde no hay dato),
**sin DNI, teléfono, email, fecha de nacimiento ni claves**; los datos de contacto, si se necesitan, en `/gestion` y
solo para la federación propietaria.

| Endpoint | Sustituye a | Devuelve |
|---|---|---|
| `GET /api/v1/competicion/ligas/{idPrueba}` | `Ligas_Info` | Nombre, año e información de inscripción (texto tal cual) |
| `GET /api/v1/competicion/ligas/{idPrueba}/grupos` | `Ligas_Categorias` | `id`, `nombre`, `genero` (`M/F/X`), `tipo` (`cuadro`/`liga`), `fase {orden, nombre}` (el nombre real) |
| `GET /api/v1/competicion/ligas/{idPrueba}/grupos/{idGrupo}/equipos` | `Ligas_Listado` | `id`, `nombre`, `idClub`, `aceptado` (bool), orden estable |
| `GET /api/v1/competicion/ligas/{idPrueba}/grupos/{idGrupo}/clasificacion` | `Ligas_Clasificacion` | Filas con todas las columnas, incluidas empatadas y sanciones |
| `GET /api/v1/competicion/ligas/{idPrueba}/equipos` | `Equipos_Listado` | Equipos (id, nombre, club, género, grupo, fecha de inscripción **real**) sin contacto |
| `GET /api/v1/competicion/ligas/{idPrueba}/equipos/{idEquipo}` | `Ligas_DetalleEquipo` / `Ligas_DatosEquipo` | Nombre, grupo, mínimo/máximo de jugadores y jugadores no borrados (nombre; licencia a decidir); 404 si el equipo no es de esa liga |
| `GET /api/v1/competicion/ligas/{idPrueba}/documentos` | `Ligas_Documentos` | `descripcion`, `icono`, `url` (codificada) |

Fachada (decisión pendiente): reproducir formas y estados; decidir si se siguen enviando `Clave`, `Telefono`, `Email`
(`Ligas_DatosEquipo`) y DNI/contacto (`Equipos_Listado`). **Recomendación: dejar de enviar `Clave` ya** (no hay uso
legítimo de un integrador que la necesite y permite tomar el control de cualquier equipo). Donde hoy hay 500 (credenciales
malas, liga inexistente) responder el estado que el ASP pretendía.

---

# Calendario, eliminatorias y actas

Análisis del comportamiento **real en producción** (código ASP de `TICS\WEB\API\Produccion`, solo lectura, 30/11/2026).
No se ha abierto `include\conexion*.inc`. En los ficheros analizados **no hay credenciales ni claves escritas en el
código** (los `Org_id`/`Secret_Key` llegan siempre por parámetro). Lo marcado **SUPUESTO** no se puede confirmar sin
ejecutar el ASP ni ver la BD; hay que comprobarlo con la comparación en sombra.

| Ruta pública | Fichero | Para qué | ¿Solo lectura? |
|---|---|---|---|
| `/API/Produccion/Ligas_Calendario` | `Ligas_Calendario.asp` | Grupos de una liga, jornadas de un grupo y eliminatorias (encuentros equipo contra equipo) de una jornada con resultado y fecha; equipo que descansa | Sí |
| `/API/Produccion/Ligas_DetalleEliminatoria` | `Ligas_DetalleEliminatoria.asp` | Una eliminatoria: equipos, resultado global, fecha y cada partido (licencias y nombres de los 4 jugadores, sets) | Sí |
| `/API/Produccion/Ligas_EquiposEliminatoria` | `Ligas_EquiposEliminatoria.asp` | Los dos equipos (id y nombre) de una eliminatoria | Sí |
| `/API/Produccion/Ligas_ActaEliminatoria` | `Ligas_ActaEliminatoria.asp` | Acta de una eliminatoria vista por un equipo: estado de verificación, enlace al PDF, victorias, licencias y sets de cada partido | Sí (pero enlaza a un PDF que **escribe en disco**, ver riesgos) |
| `/API/Produccion/Ligas_AccesoActa` | `Ligas_AccesoActa.asp` | Los dos equipos de una eliminatoria (otro formato) | Sí |
| `/API/Produccion/Ligas_ControlAcceso` | `Ligas_ControlAcceso.asp` | Comprobar la **clave de un equipo** (POST JSON `idequipo` + `password`) | Sí (oráculo de claves, **inyección SQL**) |
| `/API/Produccion/Ligas_DatosNuevoJugador` | `DatosNuevoJugador.asp` | Dada una licencia, nombre y apellidos del jugador, su categoría de edad y si puede jugar en el equipo | Sí (expone datos personales de cualquier licencia) |

Reglas de reescritura: `web.config` líneas 889–990 (`^API/Produccion/Ligas_Calendario` → `Ligas_Calendario.asp`,
`^API/Produccion/Ligas_DatosNuevoJugador` → `DatosNuevoJugador.asp`, etc.). Son **prefijos sin `$`** y sin
`stopProcessing` (como en el resto del grupo: `/API/Produccion/Ligas_CalendarioX` también llega al fichero, y en HTTP
plano después se aplica la redirección 303 a HTTPS; SUPUESTO, ver `competicion-cuadros.md`).

## Comunes

- Parámetros por `request()` (query o formulario, GET o POST; `request("Grupo")` y `request("grupo")` son lo mismo).
  Excepción: `Ligas_ControlAcceso` lee el **cuerpo** como JSON.
- Credenciales: `Org_id`/`Secret_Key` tras `limpiar` contra `SFEP_Federaciones`
  (`SELECT IdFederacion … WHERE Org_id='…' AND Secret_Key='…'`). **Ninguna filtra por la federación de las
  credenciales**: cualquier integrador ve cualquier liga. `rs_secret("IdFederacion")` no se lee nunca.
- SQL concatenado; los números **sin comillas** (texto donde va un número → error 500 de SQL).
- JSON escrito a mano con `response.write`, **sin escapar** comillas, `\` ni saltos de línea.
- `Content-Type`: `application/json; charset=utf-8` en las 4 principales y en `DatosNuevoJugador`
  (`response.Charset="utf-8"`); `application/json; charset=UTF-8` en `AccesoActa` y `ControlAcceso`
  (`Response.CharSet = "UTF-8"`).
- Ficheros guardados en **UTF-8 sin BOM** con `CODEPAGE="65001"`: los literales con tilde (`autentificación`,
  `categoría`, `ó`) salen bien codificados en UTF-8.
- **Bytes antes del `{`**: los 7 empiezan por `<%@…%>` CRLF, línea vacía CRLF, `<!--#INCLUDE …conexionSQL.inc-->` CRLF
  (y en `AccesoActa`/`ControlAcceso` otra línea `<!--#include file="json2.asp"-->` CRLF) y `<%`. Probablemente el cuerpo
  empieza por `\r\n\r\n` + lo que emita el include + `\r\n` (+ lo que emita `json2.asp`) antes del JSON. Nada después
  (`response.end`). SUPUESTO, igual que en el resto de la API.
- **Configuración regional** (se supone es-ES; lo confirma el ejemplo de la documentación oficial de
  `Ligas_DetalleEliminatoria`, `"domingo, 9 de febrero de 2020 - 12:00"`): `formatdatetime(d,1)` = fecha larga
  (`domingo, 9 de febrero de 2020`), `(d,2)` = `dd/MM/yyyy`, `(d,4)` = `HH:mm`; `now()` concatenado en SQL sale como
  `30/11/2026 10:15:00` y depende del `DATEFORMAT` del login de SQL Server.
- **Errores 500**: `httpErrors errorMode="Detailed"`; el cliente recibe 500 con el texto del error ASP, probablemente
  precedido de lo que ya estuviera en el búfer (SUPUESTO, como en `competicion-cuadros.md`).
- **Filtrado de peticiones** (`requestFiltering`, regla `SQLInjection2`, solo query string): palabras como `update`,
  `delete`, `exists`… en la query → 404.19 antes del ASP. El cuerpo POST no se filtra.
- En la liga, la **«categoría»** de los cuadros es el **grupo**: `SFEP_Torneos_Cuadros.Categoria` (y la de
  `Resultados`, `Horarios`, `ResultadosEquipos`) guarda el `IdCat` de `SFEP_Torneos_Ligas` **como texto**; una
  **eliminatoria** es un `Avance` (de ahí `partido`/`idPartido` = `Avance`), y la `Posicion` 1 es el equipo local.

## Tablas comunes

| Tabla | Qué es (lo que se deduce del uso) |
|---|---|
| `SFEP_Federaciones` | Credenciales de integrador: `IdFederacion`, `Org_id`, `Secret_Key` |
| `SFEP_Torneos` | La liga: `IdPrueba` (= parámetro `liga`), `IdTorneo` + `IdFederacion` (clave interna), `Torneo` (nombre) |
| `SFEP_Torneos_Adjuntos` | Documentos de un torneo (`IdTorneo` = `IdPrueba`). Se consulta y **no se usa** |
| `SFEP_Torneos_Ligas` | Grupos (categorías) de la liga: `IdCat` (id del grupo), `IdPrueba`, `Categoria` (nombre del grupo), `Genero` (`M`/`F`/`X`), `Borrado`, `Visible`, `PartidosElim` (partidos por eliminatoria, 1–6), `NumJugMin`, `NumJugMax`; y reglas de elegibilidad (ver `DatosNuevoJugador`) |
| `SFEP_Torneos_Ligas_Jornadas` | Fechas de cada jornada: `IdPrueba`, `Categoria` (= `IdCat`, numérico), `Jornada`, `FechaIni`, `FechaFin` |
| `SFEP_Torneos_Cuadros` | Emparejamientos: `IdTorneo`, `IdFederacion`, `Categoria` (texto = `IdCat`), `Genero`, `Jornada`, `Avance` (eliminatoria), `Posicion` (1 local, 2 visitante), `Pareja` (= `NumEquipo`) |
| `SFEP_Torneos_Equipos` | Equipos de la liga: `Torneo` (= `IdTorneo`), `IdFederacion`, `NumEquipo`, `Equipo` (nombre), `Genero`, `Categoria` (= `IdCat`) |
| `SFEP_Torneos_Resultados` | Resultado global de la eliminatoria: `IdPrueba`, `Categoria`, `Avance`, `PartidosEquipo1`/`PartidosEquipo2` (partidos ganados), `GanaPareja1` (`S`/`N`), `Resultado` (`W.O.`…), `Verificado_Estado` (`A`/`D`/`P`), `Verificado_Fecha`, `Verificado_Quien` (48 = sistema) |
| `SFEP_Torneos_ResultadosEquipos` | Cada partido de la eliminatoria: `IdPrueba`, `Categoria`, `Cuadro` (`Liga`), `Avance`, `Partido` (1–6), `Equipo1_Lic1`, `Equipo1_Lic2`, `Equipo2_Lic1`, `Equipo2_Lic2` (licencias), `Set1_Equipo1`…`Set3_Equipo2`, `Obs_Equipo1/2`, `GanaPareja1` (comparado con `1`) |
| `SFEP_Torneos_Horarios` | Horario: `IdPrueba`, `Categoria`, `Avance`, `Dia` (fecha y hora), `opcion1`, `opcion2` (dos propuestas de fecha) |
| `SFEP_Fichas` | Persona: `LicenciaJugador`, `Nombre`, `Apellido1` |
| `SFEP_Inscripciones_Equipos`, `…_Jugadores`, `…_Filiales` | Inscripción de equipo (`IdEquipo` = `NumEquipo`, **`Aleatorio` = clave del equipo**, `Grupo`), su plantilla (`NumLicencia`, `Nombre`, `Apellido1/2`, `Borrado`) y sus filiales (`FilialDe`) |

## La función `limpiar()`: variantes de este grupo

Extraída de los 7 ficheros y comparada con `diff` contra la de `provincias.asp`:

| Variante | Ficheros | Diferencia con la A |
|---|---|---|
| **A** | Los 7: `Ligas_Calendario`, `Ligas_DetalleEliminatoria`, `Ligas_EquiposEliminatoria`, `Ligas_ActaEliminatoria`, `Ligas_AccesoActa`, `Ligas_ControlAcceso`, `DatosNuevoJugador` | — (`diff` vacío en los 7) |

Es decir: `UCASE`, `RTRIM`+`LTRIM`, quita tildes de mayúsculas, `'`→`´`, `=`→`.`, palabras SQL, `%`→`&#37;`,
`>`/`<` → entidades, `;`→`,` y `&` → ` AND `. Las sustituciones en minúsculas (`CurDir`, `exists`, `script`, `http`,
`style`) nunca coinciden. **Todos los parámetros llegan en mayúsculas y recortados** (importa en `Grupo`, `Jornada` y en la
URL `Plantilla` del acta). Ojo: `Ligas_Calendario` vuelve a leer `jornada` **sin `limpiar`** (l. 59);
`Ligas_ControlAcceso` no pasa por `limpiar` el cuerpo JSON; `DatosNuevoJugador` usa una vez `request("IdEquipo")` crudo
(l. 101).

---

## `Ligas_Calendario` (`Ligas_Calendario.asp`) — calendario de un grupo

### Parámetros
| Parámetro | Tratamiento |
|---|---|
| `Org_id`, `Secret_Key` | `limpiar` |
| `liga` | `limpiar`; obligatorio; va sin comillas en SQL |
| `grupo` | `limpiar`; opcional: vacío → `IdCat` de la **primera fila** de `sql_grupos` (l. 39–43, **sin `ORDER BY`**: no determinista, y no tiene por qué ser el primero de la lista `Grupos`) |
| `jornada` | `limpiar` (l. 9) solo para decidir: si vacío o `--` → se calcula (ver abajo); si no, **`jornada=request("jornada")` en crudo** (l. 59): sin mayúsculas, sin recortar, **sin `limpiar`** |

### Orden de comprobación — lo que pretende y lo que pasa
1. `liga` vacío (l. 13) → `call final("Selecciona la liga")`.
2. Credenciales (l. 20–25) → `call final("001")`.

Pretende devolver `{"resultado":"…","Liga":"…","Grupo_Seleccionado":…,"Jornada_Seleccionada":…,"Calendario": []}`.
**Realmente siempre da 500**: `final` (l. 181) lee `rs_torneo("torneo")`, y `rs_torneo` solo se asigna en l. 29, después
de las dos comprobaciones. `rs_torneo` está vacío (`Empty`) → «Type mismatch: 'rs_torneo'» → **500**, con
`{"resultado":"Selecciona la liga",` o `{"resultado":"001",` ya escrito en el búfer (SUPUESTO que el include no defina
`rs_torneo`). Como la primera ya corta, sin `liga` ni siquiera se comprueban las credenciales.

Con `liga` y credenciales correctas no hay más estados controlados: lo único que no es 500 es el `"100"`.
Otros 500:
- `liga` no numérico (l. 28).
- Liga inexistente: si no llega `grupo` → l. 40 (`rs_grupos` vacío); si llega → l. 193 (`rs_torneo` vacío).
- Liga sin grupos visibles y sin `grupo` → l. 40.
- `grupo` no numérico → l. 68 (y l. 48 si se calcula la jornada): va sin comillas.
- `jornada` no numérica → l. 65 / l. 80.
- `FechaIni`/`FechaFin` NULL en la jornada (l. 87: `CInt(Month(Null))`), `opcion1`/`opcion2` NULL con `Dia` vacío
  (l. 280/306).
- `now()` en l. 48 con un login SQL `mdy` (SUPUESTO que en producción es `dmy`).

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 28 | `SFEP_Torneos.*` `WHERE IdPrueba=liga` | Solo se usa `Torneo` |
| 2 | 30 | `SFEP_Torneos_Adjuntos.*` `WHERE IdTorneo=liga` | **No se usa** |
| 3 | 33 | `SFEP_Torneos ⋈ SFEP_Torneos_Ligas` (por `IdPrueba`), `IdPrueba=liga`, `Borrado='N'`, `Visible='S'` | Sin orden; solo para el grupo por defecto |
| 4 | 36 | Igual que 3 con `ORDER BY Genero, Categoria` | Lista `Grupos`. Empates `Genero`+`Categoria` sin desempate |
| 5 | 48 | Solo si `jornada` vacía o `--`: `SFEP_Torneos_Ligas_Jornadas` (`IdPrueba=liga`, `Categoria=grupo` **sin comillas**, `FechaIni>'<now()>'`) | **Sin `ORDER BY`**: pretende «la jornada más próxima» pero toma la primera fila que devuelva SQL Server entre todas las futuras. Sin filas → `jornada=1`. `Jornada` NULL → 500 después |
| 6 | 62 | `SFEP_Torneos ⋈ SFEP_Torneos_Cuadros` (`IdTorneo`+`IdFederacion`), `IdPrueba=liga`, `RTRIM(Cuadros.Categoria)='grupo'`, `GROUP BY Jornada ORDER BY Jornada` | Lista `Jornadas` |
| 7 | 65 | Mismo JOIN, `Cuadros.Categoria='grupo'`, `Jornada=jornada` (sin comillas), `IdPrueba=liga`, `GROUP BY Avance ORDER BY Avance` | Una fila por eliminatoria |
| 8 | 68 | `COUNT(SFEP_Torneos.IdPrueba)` de `SFEP_Torneos_Equipos ⋈ SFEP_Torneos` (`Torneo=IdTorneo`, `IdFederacion`), `IdPrueba=liga`, `Equipos.Categoria=grupo` (sin comillas) | `impar="S"` si el número de equipos es 1, 3, 5 … **19**; con 21, 23… → `"N"` (bug) |
| 9 | 80 | `SFEP_Torneos_Ligas_Jornadas` `WHERE Categoria=grupo AND Jornada=jornada` (ambos sin comillas) | **Sin `IdPrueba`** (vale porque `IdCat` es único). Sin orden: primera fila |
| 10 | 241 | **Por cada eliminatoria** (N+1): `SFEP_Torneos ⋈ SFEP_Torneos_Cuadros ⋈ SFEP_Torneos_Equipos` (`Genero`, `NumEquipo=Pareja`, `Torneo`, `IdFederacion`), `Categoria='grupo'`, `Jornada=jornada`, `Avance=<avance>`, `IdPrueba=liga`, `ORDER BY Avance, Posicion` | Equipos |
| 11 | 259 | **Por cada eliminatoria**: `SFEP_Torneos_Resultados` (`IdPrueba`, `Categoria='grupo'`, `Avance`) | Sin `Jornada`; sin orden (primera fila). Falta el espacio antes de `AND` (`'13483'AND`): SQL Server lo acepta |
| 12 | 270 | **Por cada eliminatoria**: `SFEP_Torneos_Horarios.*` (`IdPrueba`, `Categoria='grupo'`, `Avance`) | Sin orden: primera fila |
| 13 | 364 | Solo si `impar="S"`: equipos del grupo (`SFEP_Torneos_Equipos ⋈ SFEP_Torneos`, `Equipos.Categoria=grupo` sin comillas) | **Sin orden** |
| 14 | 367 | **Por cada equipo** (N+1): ¿juega esta jornada? `SFEP_Torneos_Cuadros` con `Cuadros.Categoria=grupo` **sin comillas** (la columna es texto) | Conversión implícita: si el plan evalúa filas de otros torneos con `Categoria` no numérica (`ABSOLUTO`…) → **500** (SUPUESTO, depende del plan) |

En total: 9 fijas + 3 por eliminatoria + (1 + 1 por equipo) si el número de equipos es impar.

### Respuesta 100 — forma exacta
```
{"resultado":"100","Liga":"…","Grupo_Seleccionado":n,"Jornada_Seleccionada":n,"Grupos":[…],"Jornadas": […],"Calendario": […],"Descansa":"…"}
```
Espacios: **sin** espacio en `"Grupos":[`; **con** espacio en `"Jornadas": [` y `"Calendario": [`. Elementos separados por
`,{` sin espacio. Clave de estado `resultado` (no `result`) con `"100"` (la documentación oficial coincide).

| Campo | Tipo | Cálculo |
|---|---|---|
| `Liga` | texto | `RTRIM(SFEP_Torneos.Torneo)` sin escapar (NULL → `""`) |
| `Grupo_Seleccionado` | número **sin comillas** | El parámetro `grupo` tras `limpiar` tal cual (`0013483` → `0013483`, JSON inválido; `1E3` pasa el SQL y sale tal cual) o el `IdCat` por defecto |
| `Jornada_Seleccionada` | número sin comillas | `1` (no hay jornada futura), `Jornada` de la BD, o **el parámetro crudo** (`" 3"` → `"Jornada_Seleccionada": 3,`; `01` → JSON inválido) |

**`Grupos[]`** (consulta 4) — `{"Genero":"…","Idgrupo":n,"Grupo":"…"}`:
- `Genero`: `M` → `Masculino`, `F` → `Femenino`, `X` → `Mixto`. **La variable `genero` no se reinicia**: otro valor (o
  NULL) **repite el de la fila anterior** (en la primera, `""`). Si la columna fuese `char(n>1)` con relleno, nunca
  coincidiría (SUPUESTO `char(1)`).
- `Idgrupo` (¡`g` minúscula! la documentación dice `IdGrupo`): `IdCat`, número sin comillas.
- `Grupo`: `RTRIM(Categoria)`, sin escapar.
- Sin grupos → `"Grupos":[]`.

**`Jornadas[]`** (consulta 6) — `{"Jornada":n}` (número sin comillas; NULL → `{"Jornada":}`, JSON roto).

**`Calendario[]`** (consulta 7, por `Avance` ascendente) —
`{"idPartido":n,"idEquipoLocal":n,"EquipoLocal":"…","Resultado":"…","idEquipoVisitante":n,"EquipoVisitante":"…","Fecha":"…"}`:

| Campo | Cálculo |
|---|---|
| `idPartido` | `Avance` (número) |
| `idEquipoLocal` / `EquipoLocal` | Se reinician en cada fila a `0` / `"-"`. Fila de la consulta 10 con `Posicion=1` → `NumEquipo` / `Equipo` (**sin `RTRIM`**). |
| `idEquipoVisitante` / `EquipoVisitante` | Igual (`0` / `"-"`), con cualquier `Posicion<>1`; si hay varias, **gana la última** |
| `Resultado` | `PartidosEquipo1 & "/" & PartidosEquipo2` (sin espacios: `"3/0"`); sin fila → `"--/--"`; NULL → vacío (`"/"`, `"2/"`) |
| `Fecha` | Ver abajo |

`Fecha` (variable `horario`, se asigna en todas las ramas: no arrastra):
1. Sin fila de horario → `fechasjornadas` si no está vacía; si no, `"Pendiente de Asignar"`.
   `fechasjornadas` (consulta 9, l. 82–170): sin fila → `""`. Mismo mes → `día(ini) & " - " & día(fin) & " " & mes`
   (`"7 - 9 Nov"`); distinto → `día(ini) & " " & mesIni & " - " & día(fin) & " " & mesFin` (`"30 Nov - 2 Dic"`).
   Días sin cero; meses `Ene Feb Mar Abr May Jun Jul Ago Sep Oct Nov Dic`.
2. Con fila y `Dia` NULL (o `Dia=""`, SUPUESTO que comparar una fecha con `""` da falso sin error) →
   `CInt(Day(opcion1)) & " " & mes1 & " " & HH:mm(opcion1) & " ó " & CInt(Day(opcion2)) & " " & mes2 & " " & HH:mm(opcion2)`
   (`"7 Nov 18:30 ó 8 Nov 10:00"`, con `ó` en UTF-8). `opcion1`/`opcion2` NULL → **500**.
3. Con `Dia` → `formatdatetime(Dia,2) & " - " & formatdatetime(Dia,4)` (`"07/11/2026 - 18:30"`).
4. l. 337: `if lugar<>"" then horario=horario&"<br>"&lugar`: **`lugar` no se asigna nunca** → código muerto (SUPUESTO
   que el include no define `lugar`).

**`Descansa`** (texto): pretende dar el equipo que no juega esta jornada cuando el número de equipos es impar.
**Realmente** `descansa` se **sobrescribe en cada vuelta** del bucle (l. 366–375): queda el resultado del **último** equipo
de la consulta 13 (sin orden): su nombre (sin `RTRIM`) si no juega, `""` si juega. Solo acierta si el que descansa es el
último de la lista; con otro orden, `""`. Con número par de equipos (o 21+) → `""`.

### Ejemplo
```json
{"resultado":"100","Liga":"LIGA PROVINCIAL 2026","Grupo_Seleccionado":13483,"Jornada_Seleccionada":2,"Grupos":[{"Genero":"Masculino","Idgrupo":13483,"Grupo":"ABSOLUTA 1ª DIVISIÓN"},{"Genero":"Femenino","Idgrupo":13490,"Grupo":"ABSOLUTA 1ª DIVISIÓN"}],"Jornadas": [{"Jornada":1},{"Jornada":2}],"Calendario": [{"idPartido":3,"idEquipoLocal":114323,"EquipoLocal":"CLUB A","Resultado":"2/1","idEquipoVisitante":115639,"EquipoVisitante":"CLUB B","Fecha":"07/11/2026 - 18:30"},{"idPartido":4,"idEquipoLocal":114330,"EquipoLocal":"CLUB C","Resultado":"--/--","idEquipoVisitante":0,"EquipoVisitante":"-","Fecha":"7 - 9 Nov"}],"Descansa":""}
```

### Bugs y riesgos
- **500 en todos los errores controlados** (l. 14, 23 → l. 181).
- **`jornada` sin `limpiar`** (l. 59) concatenada sin comillas en l. 65, 80, 241, 367: **inyección SQL** para cualquiera
  con credenciales (por POST se salta el filtro de IIS); y se escribe tal cual en el JSON (l. 183/195).
- `grupo` concatenado sin comillas tras `limpiar` (l. 48, 68, 80, 364, 367): inyección limitada por `limpiar`.
- JSON roto: comillas o `\` en `Torneo`, `Categoria`, `Equipo`; `Jornada` NULL; `grupo`/`jornada` con ceros a la
  izquierda o texto que pase el SQL.
- Arrastres: `genero` en `Grupos` (l. 200–207); `descansa` (l. 366–375, «gana la última»); `Visitante` (última fila).
- Consultas sin `ORDER BY` donde importa: grupo por defecto (l. 33), «jornada más próxima» (l. 48), resultado/horario
  (l. 259/270), lista de equipos de `Descansa` (l. 364).
- Regional: `now()` en SQL (l. 48), `formatdatetime` (l. 332, 334).
- Datos personales: ninguno (nombres de equipos). Sin claves. Sin escrituras.

---

## `Ligas_DetalleEliminatoria` (`Ligas_DetalleEliminatoria.asp`) — detalle de una eliminatoria

### Parámetros
`liga`, `jornada`, `partido` (= `Avance` de la eliminatoria), `Grupo` (= `IdCat`). Todos con `limpiar` (A). Sin valores
por defecto.

### Orden de comprobación
Cada una llama a `final`, que hace `response.end`: **gana la primera** (las guardas `fuera` sobran).
1. `liga` vacío → `Selecciona la liga`
2. `jornada` vacío → `Selecciona una Jornada`
3. `partido` vacío → `Selecciona una Eliminatoria`
4. `Grupo` vacío → `Selecciona un grupo`
5. Credenciales → `Error de autentificación` (con `ó` UTF-8). Solo se comprueban si los 4 parámetros llegan.

Error, forma exacta: `{"resultado":"Selecciona la liga","Equipo": []}` (espacio tras `"Equipo":`).

Después no hay más estados: la respuesta correcta es `"OK"` (la documentación oficial dice `"100"`: es falso). 500:
- `liga`, `jornada`, `partido` o `Grupo` no numéricos (l. 41, 47, 50 — `Grupo` va sin comillas en l. 47).
- **Grupo inexistente** → l. 242 (`rs_grupo` vacío), con `{"resultado":"OK","Datos":{` ya en el búfer.
- Liga inexistente o eliminatoria inexistente **no** dan error: salen nombres vacíos.

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 41 | `SFEP_Torneos.*` `IdPrueba=liga` | **No se usa** |
| 2 | 43 | `SFEP_Torneos_Adjuntos.*` | **No se usa** |
| 3 | 47 | `SFEP_Torneos_Ligas.*` `WHERE IdCat=Grupo` (sin comillas) | **No comprueba que el grupo sea de esa liga**. Da `Categoria` y `PartidosElim` |
| 4 | 50 | `SFEP_Torneos_Equipos ⋈ SFEP_Torneos_Cuadros` (`NumEquipo=Pareja`, `Genero`, `Torneo=IdTorneo`, `IdFederacion`) `⋈ SFEP_Torneos`, `IdPrueba=liga`, `Jornada=jornada`, `Avance=partido`, `Cuadros.Categoria='Grupo'`, `ORDER BY Posicion` | `Posicion=1` → `Local`; otra → `Visitante` (gana la última). No se inicializan |
| 5 | 65 | `SFEP_Torneos_Resultados` (`IdPrueba`, `Categoria='Grupo'`, `Avance=partido`) | Sin `Jornada`, sin orden. `PGana` se calcula y **no se usa** |
| 6 | 81 | `SFEP_Torneos_ResultadosEquipos` **INNER JOIN** `SFEP_Fichas` ×4 (`Equipo1_Lic1`, `Equipo1_Lic2`, `Equipo2_Lic1`, `Equipo2_Lic2` = `LicenciaJugador`), `IdPrueba=liga`, `Categoria='Grupo'`, `Cuadro='Liga'`, `Avance=partido`, `ORDER BY Partido` | **Si una de las 4 licencias no tiene ficha (p. ej. 0 en un W.O.), el partido entero desaparece** y sale vacío. Si hay dos fichas con la misma licencia, filas duplicadas (la última gana; mismos valores) |
| 7 | 209 | `SFEP_Torneos_Horarios` (`IdPrueba`, `Categoria='Grupo'`, `Avance=partido`) | Sin orden |

Sin N+1 (7 consultas fijas).

### Respuesta OK — forma exacta
```
{"resultado":"OK","Datos":{"Grupo":"…","Fecha":"…"},"ResultadoEliminatoria":{"EquipoLocal":"…","EquipoVisitante":"…","Resultado":"…"},"Partidos":[{…}]}
```
Sin espacios en ningún separador.

| Campo | Cálculo |
|---|---|
| `Datos.Grupo` | `RTRIM(SFEP_Torneos_Ligas.Categoria)` |
| `Datos.Fecha` | Sin fila de horario o `Dia` NULL → `"Pendiente de Asignar"`; si no `formatdatetime(Dia,1) & " - " & formatdatetime(Dia,4)` → **fecha larga regional**: `"domingo, 9 de febrero de 2020 - 12:00"` (día de la semana y mes en minúscula, en español) |
| `EquipoLocal` / `EquipoVisitante` | `RTRIM(Equipo)`; sin fila → `""` |
| `ResultadoEliminatoria.Resultado` | `PartidosEquipo1 & " / " & PartidosEquipo2` (**con espacios**: `"2 / 1"`); sin fila → `"-- / --"` |

**`Partidos[]`**: el primero (`Num` 1) **siempre**; el `n` (2…6) solo si `PartidosElim > n-1` (l. 268, 287, 306, 325,
344). `PartidosElim` NULL → solo el 1. Más de 6 → se quedan en 6.

Orden de campos — **el partido 2 tiene otro orden** (l. 271–278):
- `Num` 1, 3, 4, 5, 6: `Num, Pareja1_jug1, Pareja1_jug2, Pareja1, Pareja2_jug1, Pareja2_jug2, Pareja2, Resultado`
- `Num` 2: `Num, Pareja1_jug1, Pareja1_jug2, Pareja2_jug1, Pareja2_jug2, Pareja1, Pareja2, Resultado`

| Campo | Tipo | Cálculo |
|---|---|---|
| `Num` | número | 1…6 fijo |
| `Pareja1_jug1`, `Pareja1_jug2`, `Pareja2_jug1`, `Pareja2_jug2` | texto | **Licencia** (`Equipo1_Lic1`… tal cual, entre comillas: `"123456"`). Sin fila → `""` |
| `Pareja1` / `Pareja2` | texto | `Nombre & " " & Apellido1` del jugador 1 + `" - "` + lo mismo del 2 (sin `RTRIM`, sin escapar: `"ANA PEREZ - EVA RUIZ"`). Sin fila → `" - "` |
| `Resultado` | texto | `S1E1 & "-" & S1E2 & "/" & S2E1 & "-" & S2E2`, y `& "/" & S3E1 & "-" & S3E2` solo si algún set 3 es `<>0` (`"6-4/6-3"`, `"4-6/6-3/7-5"`). Sin fila → `"-/-"`. Set 3 NULL → no se añade; sets 1–2 NULL → vacío (`"-/6-3"`) |

Las variables `P1…P6` no se reinician, pero solo se asignan una vez por petición: no hay arrastre salvo duplicados de
`Partido` (gana la última fila). El quién gana de cada partido (`P{n}gana`) se calcula y **no se escribe**.

### Ejemplo
```json
{"resultado":"OK","Datos":{"Grupo":"ABSOLUTA 1ª DIVISIÓN","Fecha":"domingo, 9 de febrero de 2020 - 12:00"},"ResultadoEliminatoria":{"EquipoLocal":"CLUB A","EquipoVisitante":"CLUB B","Resultado":"2 / 1"},"Partidos":[{"Num":1,"Pareja1_jug1":"100001","Pareja1_jug2":"100002","Pareja1":"NOMBRE1 APELLIDO1 - NOMBRE2 APELLIDO2","Pareja2_jug1":"100003","Pareja2_jug2":"100004","Pareja2":"NOMBRE3 APELLIDO3 - NOMBRE4 APELLIDO4","Resultado":"6-4/6-3"},{"Num":2,"Pareja1_jug1":"100005","Pareja1_jug2":"100006","Pareja2_jug1":"100007","Pareja2_jug2":"100008","Pareja1":"NOMBRE5 APELLIDO5 - NOMBRE6 APELLIDO6","Pareja2":"NOMBRE7 APELLIDO7 - NOMBRE8 APELLIDO8","Resultado":"4-6/6-3/7-5"},{"Num":3,"Pareja1_jug1":"","Pareja1_jug2":"","Pareja1":" - ","Pareja2_jug1":"","Pareja2_jug2":"","Pareja2":" - ","Resultado":"-/-"}]}
```

### Bugs y riesgos
- 500: parámetros no numéricos (l. 41, 47, 50); grupo inexistente (l. 242).
- Partidos que desaparecen por el INNER JOIN con `SFEP_Fichas` (l. 81).
- Orden de campos distinto en el partido 2 (l. 271–278).
- JSON roto: comillas/`\` en `Categoria`, `Equipo`, nombres.
- **Datos personales**: número de **licencia** + nombre y primer apellido de los 8–24 jugadores, de cualquier liga, a
  cualquier integrador (puede haber menores en ligas de menores).
- El grupo no se valida contra la liga (l. 47). Regional: fecha larga (l. 217).
- Sin escrituras ni claves.

---

## `Ligas_EquiposEliminatoria` (`Ligas_EquiposEliminatoria.asp`) — equipos de una eliminatoria

### Parámetros y orden
Idénticos a `Ligas_DetalleEliminatoria` (`liga`, `jornada`, `partido`, `Grupo`; mismos 4 textos, «gana la primera», y
después credenciales → `Error de autentificación`). Error: `{"resultado":"…","Equipo": []}`.

### Consultas
- l. 41 `SFEP_Torneos.*` y l. 43 `SFEP_Torneos_Adjuntos.*`: **no se usan** (pero `liga` no numérico → 500).
- l. 47: la misma consulta 4 de `DetalleEliminatoria` (`Equipos ⋈ Cuadros ⋈ Torneos`, `IdPrueba`, `Jornada`, `Avance`,
  `Categoria='Grupo'` con comillas, `ORDER BY Posicion`). `Posicion=1` → local; otra → visitante (gana la última).
  Variables **sin inicializar**. `jornada`/`partido` no numéricos → 500; `Grupo` va con comillas → cualquier texto pasa.

### Respuesta OK — forma exacta
```
{"resultado":"OK","Local":{"NumLocal":n,"EquipoLocal":"…"},"Visitante":{"NumVisitante":n,"EquipoVisitante":"…"}}
```
- `NumLocal`/`NumVisitante`: `NumEquipo`, número sin comillas. **Sin fila → `"NumLocal":,`: JSON roto** (eliminatoria
  inexistente, liga inexistente, `Grupo` de texto, o equipo sin rival → solo uno de los dos roto).
- `EquipoLocal`/`EquipoVisitante`: `Equipo` **sin `RTRIM`** y sin escapar; sin fila → `""`.

Ejemplo: `{"resultado":"OK","Local":{"NumLocal":114323,"EquipoLocal":"CLUB A"},"Visitante":{"NumVisitante":115639,"EquipoVisitante":"CLUB B"}}`

### Bugs y riesgos
- JSON roto sin filas (l. 81, 85). 500 con números de texto (l. 41, 47).
- Sin datos personales, sin claves, sin escrituras.

---

## `Ligas_ActaEliminatoria` (`Ligas_ActaEliminatoria.asp`) — acta de una eliminatoria

### Parámetros
`liga`, `IdEquipo` (el equipo que mira el acta), `Grupo`, `Partido` (= `Avance`), `Jornada`. Todos con `limpiar` (A).

### Orden de comprobación
Con `response.end`: **gana la primera**.
1. `liga` vacío → `Selecciona la liga`
2. `IdEquipo` vacío → `Selecciona un equipo`
3. `Grupo` vacío → `Selecciona una categoría`
4. `Jornada` vacío → `Selecciona una Jornada` (**antes** que `Partido`, al revés que la lectura de parámetros)
5. `Partido` vacío → `Selecciona un Partido`
6. Credenciales → `001`

Error, forma exacta: `{"resultado":"001"}` (sin array).

Estado correcto: `"OK"`. No hay más estados controlados; 500:
- `liga`, `Grupo`, `Partido` no numéricos (l. 47, 51, 57).
- Eliminatoria inexistente / sin equipos en el cuadro: `NumLocal` vacío → `…NumEquipo=` → SQL roto (l. 69/72).
- `Posicion` NULL → `CInt(Null)` (l. 60).
- `IdEquipo` no numérico → `CLng` (l. 76).
- Equipo rival sin fila en `SFEP_Torneos_Equipos` (l. 78/81), o el otro equipo (l. 361).
- Liga inexistente (l. 358), grupo inexistente (l. 359 / 364).
- Acta en estado `A` o `D` con `Verificado_Fecha` NULL (`formatdatetime(Null)`, l. 369/371/377).
- `Categoria=grupo` **sin comillas** contra una columna de texto (l. 117): conversión implícita; si el plan toca filas con
  `Categoria` no numérica → 500 (SUPUESTO).
- `Jornada` **no se usa en ninguna consulta**: no se valida nada; texto → JSON roto, no 500.

### Consultas
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 47 | `SFEP_Torneos.*` `IdPrueba=liga` | `Torneo` |
| 2 | 51 | `SFEP_Torneos_Ligas.*` `IdCat=grupo` | `PartidosElim` |
| 3 | 54 | `SFEP_Torneos_Ligas` (`IdCat`, `NumJugMin`, `NumJugMax`, `Categoria`) `IdCat=grupo` | Repetida; solo `Categoria` |
| 4 | 57 | `SFEP_Torneos ⋈ SFEP_Torneos_Cuadros`, `IdPrueba=Liga`, `Categoria='Grupo'`, `Avance=Partido`, `ORDER BY Posicion` | **Sin `Jornada`**. `CInt(Posicion)=1` → `NumLocal=Pareja`; otra → `NumVisitante` (gana la última) |
| 5 | 69 / 72 | `SFEP_Torneos ⋈ SFEP_Torneos_Equipos`, `IdPrueba=liga`, `NumEquipo=NumLocal` / `NumVisitante` | |
| 6 | 85 / 101 | Plantilla de cada equipo: `SFEP_Inscripciones_Equipos_Jugadores` (`NumLicencia`, `Nombre`, `Apellido1`, `Apellido2`) `IdEquipo=Num…`, `Borrado='N'` | **No se usan** (solo fijan `hayjugadores1/2`, que nadie lee) |
| 7 | 92 / 108 | Filiales: `SFEP_Inscripciones_Equipos_Filiales ⋈ …_Jugadores`, `FilialDe=Num…`, `Borrado='N'` | **No se usan** |
| 8 | 117 | `SFEP_Torneos_Resultados.*`, `IdPrueba=liga`, `Avance=partido`, `Categoria=grupo` **sin comillas** | Sin orden |
| 9 | 154 | `SFEP_Torneos_ResultadosEquipos.IdPrueba, SFEP_Torneos_ResultadosEquipos.*`, `IdPrueba`, `Categoria='grupo'`, `Avance=partido` | **Sin `Cuadro='Liga'`** (a diferencia del detalle) y **sin JOIN** a fichas; sin orden: con `Partido` repetido gana la última fila que devuelva SQL Server |

12 consultas fijas, 4 de ellas inútiles. Sin N+1.

### Cálculos
- **Equipo contrario** (l. 76–82): si `CLng(IdEquipo)=CLng(NumLocal)` → contrario = visitante; **en cualquier otro caso**
  (incluido un `IdEquipo` que no juega esta eliminatoria) → contrario = local. `equipocontrario` = `Equipo` sin `RTRIM`.
  No se comprueba que `IdEquipo` pertenezca a la eliminatoria ni ninguna clave del equipo.
- **Resultado global** (l. 119–151):
  - Sin fila: `set1jug1`/`set1jug2` = `"--"`, `obsjug1/2` = `"--"`, `ganajug1/2` sin asignar.
  - Con fila: `set1jug1`/`set1jug2` = `PartidosEquipo1`/`PartidosEquipo2`; `ganajug1`/`ganajug2` = `"N"`; si
    `GanaPareja1="S"` → `ganajug1="S"` (y si `RTRIM(Resultado)="W.O."`: `obsjug1="0"`, `obsjug2="WO"`); **si no** (también
    `"N"` o NULL sin ganador decidido) → `ganajug2="S"` (y con W.O.: `obsjug2="0"`, `obsjug1="WO"`).
- **W.O.** (l. 389–398): compara `obsjug1="wo"` en **minúsculas** con un valor que vale `"WO"` → la comparación de
  VBScript distingue mayúsculas → **`WOLocal`/`WOVisitante` siempre `"N"`**.
- **Partidos** (l. 156–337): se inicializan `P{n}gana=0`, `P{n}Lic1…4="-"`, sets `0`; `P{n}obs1/2` **no** se inicializan
  (→ `""`). Por fila según `Partido` 1–6: licencias, sets, `RTRIM(Obs_Equipo1/2)`, y `P{n}gana` = 1 si
  `GanaPareja1=1`, si no 2. Si `GanaPareja1` fuese `bit`, ADO da `True` (= −1) y `True=1` es falso → **siempre gana el
  visitante**; si fuese `'S'/'N'`, `'S'=1` → **500** (Type mismatch). Por tanto en producción debe de ser entero
  (SUPUESTO `tinyint`/`int` con 1/0).

### Respuesta OK — forma exacta
```
{"resultado":"OK","Liga":"…","Grupo":"…","Jornada":n,"Enfrentamiento":"…","NumPartidosEliminatoria":n,"Plantilla":"…","EstadoActa":"…","Eliminatoria":{…},"Partidos":[{…}]}
```
Sin espacios en los separadores (la documentación oficial muestra `" NumPartidosEliminatoria"` con un espacio: el código
no lo tiene).

| Campo | Tipo | Cálculo |
|---|---|---|
| `Liga` | texto | `RTRIM(SFEP_Torneos.Torneo)` |
| `Grupo` | texto | `RTRIM(SFEP_Torneos_Ligas.Categoria)` (consulta 3) |
| `Jornada` | número **sin comillas** | El parámetro tras `limpiar` tal cual (no se valida: `ABC` → JSON roto) |
| `Enfrentamiento` | texto | `Equipo(local) & " vs " & Equipo(visitante)` **sin `RTRIM`** |
| `NumPartidosEliminatoria` | número | `PartidosElim` (NULL → JSON roto) |
| `Plantilla` | texto | `"https://www.padelfederacion.es/gESTION/Liga_Acta_Pdf.asp?Liga=" & liga & "&Grupo=" & grupo & "&NumLocal=" & NumLocal & "&NumVisitante=" & NumVisitante & "&Partido=" & partido & "&Jornada=" & jornada` — valores tras `limpiar` (mayúsculas), sin codificar; `gESTION` tal cual |
| `EstadoActa` | texto | Ver abajo |

`EstadoActa` (l. 366–385; empieza vacío y cada regla sobrescribe — los tres estados son excluyentes):
- Sin resultado, o `Verificado_Estado` distinto de `A`/`D`/`P` (o NULL) → `""`.
- `A` y `Verificado_Quien=48` → `El acta ha sido confirmada por el sistema el <fecha larga> a las <HH:mm>`.
- `A` y otro → `El acta ha sido confirmada el <fecha larga> a las <HH:mm>`.
- `D` → `El acta ha sido  denegada el <fecha larga> a las <HH:mm>. La Federaci&oacute;n se pondr&aacute; en contacto con vosotros para aclarar el acta.`
  (**dos espacios** antes de `denegada`; **entidades HTML** dentro del JSON).
- `P` → `El equipo <equipocontrario> a&uacute;n no ha confirmado el acta` (nombre sin `RTRIM`).
- `<fecha larga>` = `formatdatetime(Verificado_Fecha,1)` (`lunes, 10 de noviembre de 2026`).

**`Eliminatoria`** — orden: `EquipoLocal` (`RTRIM`), `VictoriasLocal` (texto: `"2"` o `"--"`; NULL → `""`), `WOLocal`
(siempre `"N"`), `GanaLocal` (`"S"`/`"N"`), `EquipoVisitante`, `VictoriasVisitante`, `WOVisitante` (siempre `"N"`),
`GanaVisitante`. Sin resultado: `"--"`, `"N"`, `"N"`.

**`Partidos[]`** — el 1 siempre; el `n` si `PartidosElim > n-1`. Campos:
`NumPartido` (número), `Jug1Local`, `Jug2Local` (texto: **licencia** o `"-"`), `Set1Local`, `Set2Local`, `Set3Local`
(números **sin comillas**: NULL → `"Set3Local":,` **JSON roto**), `ObsLocal` (texto, `RTRIM`, sin escapar), `GanaLocal`
(`"S"` si `P{n}gana=1`, si no `"-"`), `Jug1Visitante`, `Jug2Visitante`, `Set1Visitante`…`Set3Visitante`, `ObsVisitante`,
`GanaVisitante` (`"S"` si `P{n}gana=2`, si no `"-"`).
- **En los partidos 2 a 6 la clave es `JugVisitante`, no `Jug1Visitante`** (l. 460, 490, 520, 550, 580).
- Partido sin fila: licencias `"-"`, sets `0`, obs `""`, gana `"-"`/`"-"`.
- `GanaLocal`/`GanaVisitante` son variables globales reutilizadas, pero se asignan en todas las ramas: sin arrastre.

### Ejemplo
```json
{"resultado":"OK","Liga":"LIGA PROVINCIAL 2026","Grupo":"ABSOLUTA 2ª DIVISIÓN","Jornada":6,"Enfrentamiento":"CLUB A vs CLUB B","NumPartidosEliminatoria":3,"Plantilla":"https://www.padelfederacion.es/gESTION/Liga_Acta_Pdf.asp?Liga=17183&Grupo=13484&NumLocal=114323&NumVisitante=115639&Partido=26&Jornada=6","EstadoActa":"El equipo CLUB A aún no ha confirmado el acta","Eliminatoria":{"EquipoLocal":"CLUB A","VictoriasLocal":"2","WOLocal":"N","GanaLocal":"S","EquipoVisitante":"CLUB B","VictoriasVisitante":"1","WOVisitante":"N","GanaVisitante":"N"},"Partidos":[{"NumPartido":1,"Jug1Local":"100001","Jug2Local":"100002","Set1Local":6,"Set2Local":6,"Set3Local":0,"ObsLocal":"","GanaLocal":"S","Jug1Visitante":"100003","Jug2Visitante":"100004","Set1Visitante":4,"Set2Visitante":3,"Set3Visitante":0,"ObsVisitante":"","GanaVisitante":"-"},{"NumPartido":2,"Jug1Local":"-","Jug2Local":"-","Set1Local":0,"Set2Local":0,"Set3Local":0,"ObsLocal":"","GanaLocal":"-","JugVisitante":"-","Jug2Visitante":"-","Set1Visitante":0,"Set2Visitante":0,"Set3Visitante":0,"ObsVisitante":"","GanaVisitante":"-"}]}
```
(En el ejemplo `aún` está escrito como lo verá un parser HTML; en los bytes reales es `a&uacute;n`.)

### Bugs y riesgos
- **Enlace `Plantilla`** a `gestion/Liga_Acta_Pdf.asp`: no se ha visto comprobación de sesión en ese fichero (SUPUESTO:
  quizá la carpeta tenga otra protección); concatena `request()` **sin limpiar** en SQL (l. 18, 21, 24, 27, 30) y **escribe
  un PDF en disco** con un nombre construido con parámetros (`Actas/ActaPdf<liga>-<Grupo>-<Partido>.pdf`, l. 487) y
  redirige a él (l. 491). Fuera del alcance de la fachada, pero es un riesgo serio y la API lo publicita.
- **Datos personales**: **licencias** de los 4 jugadores por partido (sin nombres), de cualquier liga.
- Cualquier integrador ve el acta de cualquier equipo; `IdEquipo` no se valida (l. 76) y solo decide qué nombre sale en
  `EstadoActa` (`P`).
- JSON roto: `Jornada` de texto, sets NULL, `PartidosElim` NULL, comillas en nombres/observaciones.
- `WOLocal`/`WOVisitante` siempre `"N"` (l. 389/394); clave `JugVisitante` (l. 460…); entidades HTML y doble espacio en
  `EstadoActa` (l. 377, 382).
- Sin `Jornada` en la consulta del cuadro (l. 57): si el mismo `Avance` se repitiera en otra jornada, mezclaría equipos.
- 4 consultas inútiles (l. 85–114). Sin escrituras.

---

## Operaciones breves

### `Ligas_AccesoActa` (`Ligas_AccesoActa.asp`)
- **Para qué**: devuelve los dos equipos de una eliminatoria (`Liga`, `Jornada`, `Partido`, `Grupo`), probablemente para
  la pantalla previa a rellenar el acta. Pese al nombre **no comprueba ningún acceso ni clave**.
- **Escrituras**: ninguna. Incluye `json2.asp` y define `binaryToString` sin usarlos.
- **Comprobaciones**: asignan `estado` con guarda `fuera` (gana la **primera**): credenciales (`Error de Autentificación`,
  con `A` mayúscula), `Liga`, `Jornada`, `Partido` (`Selecciona un número de Partido`), `Grupo`
  (`Selecciona una categoría`). **No corta**: siempre escribe el mismo JSON
  `{"result":"<estado>","enfrentamiento":"…","idLocal":n,"EquipoLocal":"…","idVisitante":n,"EquipoVisitante":"…"}`
  (clave `result`, no `resultado`). En todos los errores `NumLocal` está vacío → `"idLocal":,` → **JSON roto**.
  También roto con `OK` si la eliminatoria no existe.
- `enfrentamiento` = `Local & " vs" & Visitante` (**sin espacio tras `vs`**: `"CLUB A vsCLUB B"`).
- Datos: solo nombres e ids de equipo. Sin claves. Riesgo bajo; 500 con números de texto (l. 44).

### `Ligas_ControlAcceso` (`Ligas_ControlAcceso.asp`)
- **Para qué**: login de equipo: comprueba que la **clave del equipo** (`SFEP_Inscripciones_Equipos.Aleatorio`)
  corresponde a `idequipo`. Credenciales del integrador en la query; `idequipo` y `password` en el **cuerpo JSON**
  (POST, parseado con `json2.asp`).
- **Escrituras**: ninguna.
- **Comprobaciones**: el cuerpo se parsea **antes** de nada (l. 10–17): cuerpo vacío o no JSON → 500 (SUPUESTO). Después
  credenciales, `idequipo` vacío y `password` vacío llaman a **`fallo(…)`, sub que no existe** → **500** en los tres
  casos (l. 25, 30, 33). Solo hay dos respuestas: `{"resultado":"OK"}` y
  `{"resultado":"No coincide la clave con el id del equipo"}`.
- ⚠️ **Inyección SQL** (l. 40): `idequipo` (sin comillas) y `password` (entre comillas) solo pasan por `UCase`, **no por
  `limpiar`**, y van en el cuerpo (el filtro de IIS solo mira la query). Una contraseña como `' OR '1'='1` da `OK` para
  cualquier equipo; `idequipo` admite SQL arbitrario (lectura ciega de la BD).
- ⚠️ **Oráculo de claves** sin límite de intentos: permite probar claves de equipo por fuerza bruta.
- No devuelve la clave.

### `Ligas_DatosNuevoJugador` (`DatosNuevoJugador.asp`)
- **Para qué**: antes de añadir un jugador a un equipo de liga, dada su licencia (`numlicencia`), `IdEquipo` y `liga`,
  devuelve su nombre y apellidos, una **categoría de edad** y si cumple las reglas del grupo (`Obs`). **No inserta nada**
  (el alta la haría otra operación).
- **Escrituras**: ninguna.
- **Comprobaciones** (con `response.end`, gana la primera): `liga`, `IdEquipo`, `numlicencia` vacíos, credenciales
  (`Fallo de autentificación`), equipo inexistente, grupo inexistente, licencia inexistente. Error:
  `{"resultado":"…","Datos": []}`. Correcta:
  `{"resultado":"OK","Datos":{"Numlicencia":n,"Nombre":"…","Apellido1":"…","Apellido2":"…","Categoria":"…","Obs":"…"}}`.
- **Lógica**: licencia más reciente (`SFEP_Licencia.Año<=año actual`); categoría por año de nacimiento
  (`SFEP_CategoriasMenores`) o, si no es menor, `ABS`/`CAT35`/`CAT40`/`CAT45`/`CAT50`/`CAT55` por edad; `Obs` = `OK` o el
  primer motivo: `Error de género`, `Jugador de diferente club`, `Licencia no renovada`, `Sin Fecha de Nacimiento`,
  `Restricciones de edad`, autonomía/provincia de residencia o del club, `Jug. Comunitario`, `Jug. Residente`,
  `Jug. Extranjero`, `Inscrito en otro equipo`.
- ⚠️ **Datos personales**: con solo credenciales de integrador y **cualquier** número de licencia (enumerable), devuelve
  **nombre y dos apellidos** de cualquier persona federada, **incluidos menores**, y deduce datos sensibles: rango de
  año de nacimiento (`Categoria`), si no tiene fecha de nacimiento, y **situación de nacionalidad/residencia**
  (`Jug. Extranjero`, `Jug. Comunitario`, `Jug. Residente`). No comprueba que el equipo sea de la liga ni pide la clave
  del equipo.
- Riesgos técnicos: `request("IdEquipo")` **sin `limpiar`** en SQL (l. 101) → inyección; 500 con `comunidad`/`Provincia`
  NULL (`CInt`, l. 141/183) o si el equipo no existe en `SFEP_Inscripciones_Equipos` con clase `CLUBES` (l. 103).

---

## Esquema de pruebas (tipos deducidos, SUPUESTO)

| Tabla | Columnas (tipo supuesto) |
|---|---|
| `SFEP_Federaciones` | `IdFederacion int`, `Org_id nvarchar(50)`, `Secret_Key nvarchar(100)` |
| `SFEP_Torneos` | `IdPrueba int`, `IdTorneo int`, `IdFederacion int`, `Torneo nvarchar(200) NULL` |
| `SFEP_Torneos_Adjuntos` | `IdTorneo int` (+ lo que sea; se lee con `*` y no se usa) |
| `SFEP_Torneos_Ligas` | `IdCat int PK`, `IdPrueba int`, `Categoria nvarchar(100)`, `Genero char(1)`, `Borrado char(1)`, `Visible char(1)`, `PartidosElim int NULL`, `NumJugMin int`, `NumJugMax int`; para `DatosNuevoJugador`: `ClaseEquipos nvarchar`, `Renovado char(1)`, `AnoMin int`, `AnoMax int`, `ResidenciaAutonomia int`, `ClubAutonomia int`, `ResidenciaProvincia int`, `ClubProvincia int`, `Comunitarios char(1)`, `Residentes char(1)`, `Extranjeros char(1)` |
| `SFEP_Torneos_Ligas_Jornadas` | `IdPrueba int`, `Categoria int` (comparada sin comillas), `Jornada int`, `FechaIni datetime NULL`, `FechaFin datetime NULL` |
| `SFEP_Torneos_Cuadros` | `IdTorneo int`, `IdFederacion int`, `Categoria nvarchar(50)` (= `IdCat` en texto; con espacios de relleno posibles: l. 62 usa `RTRIM`), `Genero char(1)`, `Jornada int`, `Avance int`, `Posicion int NULL`, `Pareja int` |
| `SFEP_Torneos_Equipos` | `Torneo int`, `IdFederacion int`, `NumEquipo int`, `Equipo nvarchar(100)`, `Genero char(1)`, `Categoria int` (o texto numérico; comparada sin comillas) |
| `SFEP_Torneos_Resultados` | `IdPrueba int`, `Categoria nvarchar(50)`, `Avance int`, `PartidosEquipo1 int NULL`, `PartidosEquipo2 int NULL`, `GanaPareja1 char(1)` (`S`/`N`), `Resultado nvarchar(50) NULL`, `Verificado_Estado char(1) NULL` (`A`/`D`/`P`), `Verificado_Fecha datetime NULL`, `Verificado_Quien int NULL` |
| `SFEP_Torneos_ResultadosEquipos` | `IdPrueba int`, `Categoria nvarchar(50)`, `Cuadro nvarchar(20)` (`Liga`), `Avance int`, `Partido int` (1–6), `Equipo1 int`, `Equipo2 int`, `Equipo1_Lic1 int`, `Equipo1_Lic2 int`, `Equipo2_Lic1 int`, `Equipo2_Lic2 int`, `Set1_Equipo1`…`Set3_Equipo2 int NULL`, `Obs_Equipo1 nvarchar NULL`, `Obs_Equipo2 nvarchar NULL`, `GanaPareja1 int` (1/0), `GanaPareja2 int` |
| `SFEP_Torneos_Horarios` | `IdPrueba int`, `Categoria nvarchar(50)`, `Avance int`, `Dia datetime NULL`, `opcion1 datetime NULL`, `opcion2 datetime NULL` |
| `SFEP_Fichas` | `LicenciaJugador int`, `Nombre nvarchar`, `Apellido1 nvarchar`, `Apellido2 nvarchar`, `FechaNac datetime NULL`, `Genero char(1)`, `Espanol char(1)`, `Comunitario char(1)`, `Residente char(1)`, `Comunidad int NULL`, `Provincia int NULL` |
| `SFEP_Inscripciones_Equipos` | `IdEquipo int`, `IdPrueba int`, `Grupo int`, `Equipo nvarchar`, `Aleatorio nvarchar` (**clave**), `Borrado char(1)` |
| `SFEP_Inscripciones_Equipos_Jugadores` | `IdEquipo int`, `NumLicencia int`, `Nombre`, `Apellido1`, `Apellido2 nvarchar`, `Borrado char(1)` |
| `SFEP_Inscripciones_Equipos_Filiales` | `FilialDe int`, `IdEquipo int` |
| `SFEP_Licencia`, `SFEP_CategoriasMenores`, `SFEP_Clubes` | Solo para `DatosNuevoJugador` (`IdLicencia`, `Año`, `Tramitado`, `ClubLicencia`; `Abreviatura`, `AnoInicial`, `AnoFinal`; `IdClub`, `Comunidad`, `Provincia`) |

Casos que conviene sembrar: liga con número impar de equipos (para `Descansa`, con el que descansa **no** el último);
grupo con `Genero` fuera de `M/F/X`; eliminatoria con un jugador sin ficha (desaparece del detalle); horario con
`Dia` NULL y `opcion1/2`; jornadas futuras y pasadas; acta en estados `A` (quien 48 y otro), `D`, `P` y sin resultado;
W.O.; sets NULL; `PartidosElim` 1, 3 y 6.

---

## Propuesta de cara nueva (REST, sin datos personales ni claves)

| Método y ruta | Devuelve |
|---|---|
| `GET /api/v1/competicion/ligas/{idLiga}` | Nombre de la liga y sus grupos visibles (`id`, `nombre`, `genero` como enum) |
| `GET /api/v1/competicion/ligas/{idLiga}/grupos/{idGrupo}/jornadas` | Jornadas con `numero`, `fechaInicio`, `fechaFin` (ISO 8601) y la próxima marcada (`ORDER BY FechaIni`) |
| `GET /api/v1/competicion/ligas/{idLiga}/grupos/{idGrupo}/jornadas/{jornada}/eliminatorias` | Eliminatorias de la jornada: `id`, local y visitante (`id`, `nombre`), victorias de cada uno o `null`, `fecha` ISO o propuestas (`opciones[]`), y `descansan[]` (lista correcta de equipos sin partido) |
| `GET /api/v1/competicion/ligas/{idLiga}/grupos/{idGrupo}/eliminatorias/{idEliminatoria}` | Equipos, resultado global, ganador, W.O., `estadoActa` (`pendiente`/`confirmada`/`denegada` + fecha ISO) y partidos (`numero`, jugadores **solo con nombre público**, sets como números, ganador). **Sin licencias**, sin enlace a `Liga_Acta_Pdf.asp` |

Todas: validan que el grupo pertenece a la liga y la eliminatoria al grupo (404 si no), números como números, `null` para
lo que no hay, texto escapado, consultas parametrizadas y sin N+1. El acta «vista por un equipo» (`IdEquipo`, estado
pendiente del rival, PDF) y la comprobación de jugadores nuevos van en `/gestion`, con autenticación del equipo, no en la
API de integradores.

### Qué de las 3 operaciones breves NO debería reproducirse en la fachada

| Operación | ¿Fachada? | Por qué |
|---|---|---|
| `Ligas_ControlAcceso` | **No** (o solo detrás de la autenticación de `/gestion`) | Es un **oráculo de claves de equipo** sin límite de intentos y hoy tiene **inyección SQL** que permite entrar sin clave. Reproducirla «igual» mantiene la superficie de fuerza bruta; si algún integrador la necesita, rehacerla con consulta parametrizada, comparación en tiempo constante, límite de intentos y auditoría. Sus errores de hoy son todos 500 (`fallo` no existe), así que ningún cliente puede depender de ellos |
| `Ligas_DatosNuevoJugador` | **No** tal cual | Publica nombre y apellidos de **cualquier licencia** (enumerable, menores incluidos) y deduce datos sensibles (rango de edad, nacionalidad/residencia). Debe ir en `/gestion`, comprobando que quien pregunta gestiona ese equipo y esa liga, y responder solo «apto / motivo» sin nombre ni categoría para quien no tiene permiso |
| `Ligas_AccesoActa` | Sí, con JSON válido | Solo nombres e ids de equipos (lo mismo que `Ligas_EquiposEliminatoria`). No expone claves ni datos personales; hoy todos sus errores dan JSON roto, así que la fachada debería emitir `null` en `idLocal`/`idVisitante` |
