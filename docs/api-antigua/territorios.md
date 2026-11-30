# API antigua · Territorios (provincias, comunidades, países, federaciones)

Análisis del comportamiento **real en producción** de 5 operaciones de la API antigua (`TICS\WEB\API\Produccion`),
leído del código ASP (solo lectura, 30/11/2026). Es la referencia para la nueva API y para su fachada Legacy.

| Ruta (web.config) | Fichero | Documentada (v1.2.2) |
|---|---|---|
| `/API/Produccion/provincias` | `provincias.asp` | Sí («Provincias») |
| `/API/Produccion/comunidades` | `comunidades.asp` | Sí («Comunidades») |
| `/API/Produccion/paises` | `paises.asp` | Sí («Paises») |
| `/API/Produccion/federaciones` | `federaciones.asp` | No |
| `/API/Produccion/Historico` | `Historico.asp` | No |

## Comportamiento común

- **Método:** cualquiera. Leen los parámetros con `request("…")`, que mira la query y el formulario (GET o POST).
- **Autenticación:** `Org_id` y `Secret_Key` (query o formulario). Antes se pasan por `limpiar()`, que **los pasa a
  mayúsculas**, quita espacios y sustituye caracteres (`'`→`´`, `=`→`.`, `%`→`&#37;`, `&`→` AND `…). Se comparan con
  `SFEP_Federaciones.Org_id` y `Secret_Key` concatenando el SQL (con la intercalación de la BD: **sin distinguir
  mayúsculas**).
- **Credenciales incorrectas:** se llama a `final("001")` sin haber abierto la consulta de datos: la página escribe
  `{"result":"001", "provincias": [` y falla («Object required»). **El integrador recibe un JSON incompleto o un error
  500**, nunca un 001 válido.
- **Éxito:** HTTP 200, `Content-Type: application/json`, `charset=utf-8`, estado `"100"`.
- **JSON escrito a mano:** los textos no se escapan (una comilla en un nombre rompe el JSON) y un número `NULL` deja
  `"comunidad":}` (JSON inválido).
- **Sin caché** ni límite de peticiones.

## Operaciones

### `provincias`
- Parámetro opcional `comunidad`: vacío → `0` = todas. Se convierte con `int()`: **un valor no numérico provoca un
  error 500**.
- SQL: `SFEP_Provincias` con `IdProvincia > 0` (y `IdComunidad = comunidad` si no es 0), `ORDER BY IdProvincia, Provincia`.
- Respuesta: `{"result":"100", "provincias":[{"id":28,"provincia":"Madrid","comunidad":13}, …]}`.

### `comunidades`
- Sin parámetros. SQL: `SFEP_Comunidades` con `IdComunidad < 20`, **sin `ORDER BY`** (orden no garantizado).
- Respuesta: `{"result":"100","comunidades":[{"id":13,"comunidad":"Madrid"}, …]}`.

### `paises`
- Sin parámetros. SQL: todos los de `SFEP_Paises`, **sin `ORDER BY`**.
- Respuesta: `{"resultado":"100","paises":[{"id":1,"Paises":"España"}, …]}` — **`resultado`** (no `result`) y la clave
  del nombre es **`Paises`** con mayúscula.

### `federaciones`
- Sin parámetros. SQL: `SFEP_Federaciones` con `IdFederacion < 100` (incluye la FEP, 0), sin `ORDER BY`.
- Respuesta: `{"result":"100","comunidades":[{"id":0,"federacion":"…","abreviatura":"FEP","comunidad":0}, …]}` — la
  lista se llama **`comunidades`** aunque son federaciones.

### `Historico`
- **Copia exacta de `paises`** (mismo SQL y misma respuesta). Parece un resto de desarrollo.

## Decisiones para la nueva API

| Tema | Decisión |
|---|---|
| Endpoints nuevos | Públicos (sin credenciales: son datos de referencia sin información sensible): `GET /api/v1/territorios/paises`, `/territorios/comunidades`, `/territorios/provincias?comunidad=`, `GET /api/v1/federacion/federaciones`. JSON camelCase coherente (`id`, `nombre`…), textos recortados, orden siempre definido y caché pública |
| Filtros | Se mantienen los del ASP: provincias `> 0`, comunidades `< 20`, federaciones `< 100` |
| `comunidad` no válido | 400 ProblemDetails en vez de error 500 |
| Fachada Legacy | Las 5 rutas responden **con la misma forma** que hoy (`result`/`resultado`, `Paises`, lista `comunidades` en federaciones…), por GET o POST, para no romper a los integradores |
| Legacy con credenciales incorrectas | `{"result":"001","provincias":[]}` (JSON válido, HTTP 200) en vez del JSON roto actual. Es la única diferencia deliberada |
| Legacy: `comunidad` no numérico | 400 ProblemDetails (hoy, error 500 de IIS) |
| Legacy: comparación de credenciales | Igual que hoy (sin distinguir mayúsculas) para no dejar fuera a nadie; la superficie nueva de integradores usará OAuth |
| Orden en Legacy | El de la BD cuando no hay `ORDER BY` se sustituye por el identificador (determinista) |
| Uso | Cada llamada Legacy se registra en el log con la federación y la operación, para saber quién falta por migrar |
