# API antigua · Clubes

Análisis del comportamiento **real en producción** (código ASP de `TICS\WEB\API\Produccion`, solo lectura, 30/11/2026).
`Club_Modificar` (escritura) se migrará con las escrituras, tras el login nuevo.

| Ruta | Fichero | Documentada |
|---|---|---|
| `/API/Produccion/Clubes_Fed` | `Clubes_Fed.asp` | Sí |
| `/API/Produccion/Clubes_Listado` | `Clubes_Listado.asp` | Sí |
| `/API/Produccion/Clubes_Cercanos` | `Clubes_Cercanos.asp` | Sí |
| `/API/Produccion/Clubes_Localidades` | `Clubes_Localidades.asp` | Sí |
| `/API/Produccion/Datos_Club` | `club.asp` | Sí |

Comunes: parámetros por `request()` (query o formulario, GET o POST); `Org_id`/`Secret_Key` contra `SFEP_Federaciones`
(sin distinguir mayúsculas); SQL concatenado; JSON escrito a mano (sin escapar); HTTP 200 en los casos controlados.

## La función `limpiar()`: 4 variantes

Cada fichero trae su propia copia. Todas: `UCASE`; quitar tildes de `Á É Í Ó Ú` (las minúsculas ya están en
mayúsculas); `'`→`´`, `=`→`.`, `UPDATE`→`.`, `INSERT`→`.`, `SELECT`→``, `UNION`→``, `%`→`&#37;`, `DELETE`→`.`,
`%00`→``, `TOP`→``, `GROUP `→``, `DROP`→`.`, `>`→`&#62;`, `<`→`&#60;`, `IIF`→``, `CHR`→``, `ASC(`→``, `SHELL`→``,
`SUBSTRING`→``, `;`→`,` (las sustituciones en minúsculas —`CurDir`, `exists`, `script`, `http`, `style`— nunca
coinciden porque el texto ya está en mayúsculas) y `DROP`→`.` al final. Diferencias:

| Variante | Ficheros | `NULL` | Recorta espacios | Final |
|---|---|---|---|---|
| A | `provincias`, `comunidades`, `paises`, `federaciones`… | Error | Sí | `&`→` AND ` |
| B | `Clubes_Fed`, `Clubes_Listado`, `Clubes_Localidades` | Devuelve `NULL` | **No** | `/`→`:`, `\`→`:` |
| C | `Clubes_Cercanos` | Devuelve `NULL` | Sí | `/`→`:`, `\`→`:` |
| D | `club` (`Datos_Club`) | Error | **No** | `&`→` AND ` |

**Se aplica también a los datos de salida** en `Clubes_Fed`, `Clubes_Listado` y `Clubes_Cercanos`: nombres,
direcciones, emails y webs salen en **mayúsculas, sin tildes y mutilados** (`info@topclub.es` → `INFO@CLUB.ES`;
`https://www.club.es` → `HTTPS:::WWW.CLUB.ES`). Los integradores reciben hoy esos valores.

## `Clubes_Fed` — clubes de una federación (paginado)
- Parámetros: `Fed` (obligatorio), `Busqueda`, `limit` (1000), `page` (1), `orderBy` (`PROVINCIA`, `DIRECCION`,
  `EMAIL`, `TELEFONO`, `NOMBRE`), `orderDirection` (`ASC`/`DESC`). Todos pasan por `limpiar` (variante B).
- Clubes de la comunidad de la federación (`SFEP_Federaciones.Comunidad` → `SFEP_Comunidades` → `SFEP_Clubes.Comunidad`),
  con provincia existente.
  - **Sin `Busqueda`:** `Baja = 'N'`.
  - **Con `Busqueda`:** `Borrado = 'N'` (¡otra columna!) y `Busqueda` contenida en club, teléfono, dirección, email o
    provincia. La búsqueda ya va en mayúsculas y sin tildes: «Málaga» no encuentra «Málaga».
- Se excluyen los clubes cuyo nombre contiene «NO ELEGIR».
- Orden: `SFEP_Clubes.Renovado DESC`, después la columna de `orderBy` (por defecto el nombre); `DESC` solo afecta a esa
  columna.
- Paginación de ADO: salta `(page − 1) × limit` filas **contando** las «NO ELEGIR» y luego escribe hasta `limit` clubes
  válidos.
- `Renovado` de cada club: `SFEP_Clubes_Licencia` del año en curso (`S`/`N`; `N` si no hay fila). Una consulta por club.
- Respuesta 100: `{"result":"100","recordsTotal":"12","Clubes":[{"Idclub","Nombre","Provincia","Localidad","Direccion",
  "Email","CP","Latitud","Longitud","Telefono","Web","Renovado"}]}` — todo texto, `recordsTotal` también.
- Sin resultados: `{"result":"003","Clubes":[]}`. Credenciales: `001`.
- **Sin `Fed`**: el código prepara un 002, pero ejecuta el SQL igualmente y **falla (500)**. `Fed`, `limit` o `page` no
  numéricos: 500.

## `Clubes_Listado` — clubes por provincia y localidad
- Parámetros: `provincia` (0 = todas), `localidad` (igualdad exacta, tras `limpiar`: con tildes no encuentra nada).
- `Baja = 'N'` y `Independiente = 'N'`, orden por nombre. Sin filtro «NO ELEGIR».
- Respuesta: `{"resultado":"","Clubes":[{"Idclub","Nombre","Provincia","Localidad","Direccion","Email","CP","Telefono",
  "Web","Renovado"}]}` — **`resultado` vacío cuando va bien** (nunca se asigna el 100); `Provincia` es el número.
- Credenciales: `{"resultado":"001","Clubes":[]}`.

## `Clubes_Cercanos` — clubes a menos de `Radio` km
- Parámetros: `Latitud`, `Longitud`, `Radio` (km). Distancia con la fórmula del coseno esférico (radio 6371 km).
- **No filtra bajas ni borrados.** Orden por distancia.
- Respuesta 100: `{"result":"100","data":[{"Idclub","Nombre","Provincia","Localidad","CP","Latitud","Longitud",
  "Distancia","Direccion","Telefono","Web"}]}` — `Provincia` es el nombre (sin `limpiar`), `Distancia` un número con
  un decimal.
- Sin resultados: `048`. Credenciales: `001`. **Sin parámetros**: prepara 002/003/004 pero falla (500).

## `Clubes_Localidades` — localidades con clubes de una provincia
- Parámetro `provincia` (obligatorio). Localidades distintas no vacías de `SFEP_Clubes` (incluidas bajas), por nombre.
- Respuesta: `{"result":"100","Localidades":[{"localidad":"…"}]}`. Sin provincia: `002`; credenciales: `001` (gana).

## `Datos_Club` (`club.asp`) — ficha de un club
- Parámetro `idclub`. **Se comprueba antes que las credenciales:** sin `idclub` responde `002` aunque las
  credenciales sean incorrectas.
- `SFEP_Clubes` con provincia existente y `Baja = 'N'`. No existe o de baja: `008`.
- Respuesta 100: `"Club"` es un **objeto**: `Idclub` (el parámetro, en mayúsculas), `Nombre`, `Direccion`, `Provincia`,
  `Localidad`, `CP`, `Longitud` y `Latitud` (**números**, 0 si vacíos), `Telefono1`, `Telefono2`, `Web`, `Email1`,
  `Email2` (`EmailFiscal` si es distinto del email), `Instalaciones` (5 tipos de pista con su cantidad), `Escuela`
  (`Clases`), `TPV`, `ReservaWeb`, `ReservaSMS`, `ReservaTelefono` (`ReservaTelf`), `OrganizanPartidos` (booleanos),
  `Imagenes` (URLs de `SFEP_Clubes_Fotos` no borradas) y `Logo` (URL o vacío si el logo es vacío, `0` o `1`).
- En los errores, `"Club": []` es un **array** vacío.

## Decisiones

| Tema | Decisión |
|---|---|
| Cara nueva | `GET /api/v1/clubes` (búsqueda paginada por federación, provincia, localidad y texto), `/clubes/cercanos`, `/clubes/localidades?provincia=`, `/clubes/{id}`. Datos **sin alterar** (sin `limpiar`), coordenadas numéricas, `renovado` booleano, sin bajas ni «NO ELEGIR» |
| Fachada | Las 5 rutas con la misma forma y los mismos datos que hoy, **incluida la alteración de `limpiar`** con su variante exacta, los códigos y el orden de comprobación |
| Diferencias deliberadas en la fachada | Donde hoy hay un error 500 se responde el código que el ASP pretendía (`002`/`003`/`004`) o un 400 si el valor no es numérico; `Renovado` se calcula con el año de Madrid y en una sola consulta (no una por club); la distancia siempre con punto decimal |
