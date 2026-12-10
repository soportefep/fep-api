# «Busco pareja» de menores: tablas, supuestos y configuración

Endpoints: `GET|POST /api/v1/competicion/torneos/{idTorneo}/busco-pareja`,
`POST …/{id}/acceso`, `PUT …/{id}`, `POST …/{id}/baja`, `POST …/{id}/contacto`
(`BuscoParejaController`, caso de uso `BuscoPareja`, repositorio `BuscoParejaRepository`).

## Columnas

El ASP de la web de menores (Busco-Pareja, Contactar-BuscoPareja, Acceso-BuscoPareja) **no está** en el repositorio de
la web antigua. Lo que sí se ve en el ASP disponible:

| Tabla | Columna | Dónde |
|---|---|---|
| SFEP_Torneos_BuscoPareja | Torneo (= IdPrueba), Licencia, Estado ('P' en la lista, 'V' inscrito), FechaEstado | Camp_Parejas_Menores_intro.asp, gestion/0-Duplicado.asp |
| SFEP_Torneos_BuscoPareja_Contactos | IdContacto, QuienLicencia, QuienJugador, QuienEmail, Mensaje | gestion/0-Duplicado.asp, gestion/1-CorreccionesSistema.asp |

**SUPUESTO** (deducido del formulario de la web de menores; hay que confirmarlo antes de publicar):

- SFEP_Torneos_BuscoPareja: `IdBuscoPareja` (identidad; el `?Id=` de la web), `Jugador`, `Genero`, `Categoria`, `Lado`,
  `Provincia`, `Email`, `Observaciones`, `Fecha`.
- SFEP_Torneos_BuscoPareja_Contactos: `IdBuscoPareja` (el alta contactada) y `Fecha`.
- La baja se guarda como `Estado = 'B'` (no sabemos qué hacía el ASP de menores).
- `FechaEstado` y `Fecha` como `datetime` (el ASP escribía `now()` entre comillas).

Para confirmarlo, en la BD real:

```sql
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME LIKE 'SFEP_Torneos_BuscoPareja%'
ORDER BY TABLE_NAME, ORDINAL_POSITION;

SELECT DISTINCT Estado FROM SFEP_Torneos_BuscoPareja;
```

Si algún nombre no coincide, se cambia solo en `BuscoParejaRepository` y en `db/esquema/105-competicion-busco-pareja.sql`.

**04/12/2026: la consulta anterior no devuelve nada en la BD que usa fep-api.** La tabla puede estar en otra BD (la
de la web de menores), en otro esquema o con otro nombre. Hasta localizarla, **no publicar** estos endpoints: fallarían
con error 500. Para buscarla en todas las BD del servidor:

```sql
EXEC sp_MSforeachdb 'USE [?]; SELECT DB_NAME() AS Bd, s.name AS Esquema, t.name AS Tabla
FROM sys.tables AS t JOIN sys.schemas AS s ON s.schema_id = t.schema_id WHERE t.name LIKE ''%busco%'' OR t.name LIKE ''%pareja%''';
```

Si está en otra BD del mismo servidor, el repositorio puede nombrarla con tres partes (`OtraBd.dbo.Tabla`) o leerla con
una cadena de conexión propia; se decide cuando se sepa dónde está.

## Clave personal

Modificar, darse de baja y (novedad) darse de alta piden la clave personal de la licencia (`SFEP_Fichas.ClaveMod`, la
que envía «Solicita tu clave»). La API **no la lee**: la compara en la BD (distinguiendo mayúsculas, sin espacios a los
lados) y solo obtiene sí o no.

## Decisiones de la FEP (04/12/2026)

- La lista publica lo mismo que hoy: nombre completo y número de licencia del menor (y sus observaciones).
- Se mantiene el texto legal del formulario antiguo, con la cesión a patrocinadores.
- El correo de «Contactar» sale por el relé SMTP de Brevo, como el ASP.

## Configuración del correo (sección `Correo`)

Solo en el servidor (variables de entorno o user-secrets), nunca en `appsettings.json`:

| Clave | Valor |
|---|---|
| `Correo__Servidor` | `smtp-relay.brevo.com` |
| `Correo__Puerto` | `587` (por defecto) |
| `Correo__Usuario` | usuario SMTP de Brevo |
| `Correo__Clave` | clave SMTP de Brevo |
| `Correo__Remitente` | `confirmaciones@padelfederacion.es` |

Sin servidor o remitente, «Contactar» responde 503 y no guarda nada; el resto funciona.

## Anti-spam y límites

- Límite por IP `Limites:BuscoParejaPorMinuto` (60) en altas, cambios, bajas, accesos y contactos. La web nueva añade
  el suyo por visitante, porque la API ve todas sus peticiones desde la IP del servidor de la web.
- Contactos en 24 horas: 1 de una licencia al mismo jugador, 10 por licencia o email que contacta, 30 a un mismo jugador.
- Mensaje de 10 a 1500 caracteres, como mucho un enlace, texto plano. Campo trampa `web`: si llega relleno se responde
  202 sin enviar nada.
