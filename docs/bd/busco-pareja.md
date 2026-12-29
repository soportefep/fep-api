# «Busco pareja» de menores: tablas y configuración

Endpoints: `GET|POST /api/v1/competicion/torneos/{idTorneo}/busco-pareja`,
`POST …/{id}/acceso`, `PUT …/{id}`, `POST …/{id}/baja`, `POST …/{id}/contacto`
(`BuscoParejaController`, caso de uso `BuscoPareja`, repositorio `BuscoParejaRepository`).

## Columnas

Nombres y tipos leídos en la BD real el 29\/12\/2026 (`INFORMATION_SCHEMA.COLUMNS`); `db\/esquema\/105-competicion-busco-pareja.sql`
los repite tal cual para las pruebas.

- `SFEP_Torneos_BuscoPareja`: `IdBP` (identidad; el `?Id=` de la web), `Torneo` (= `IdPrueba`), `Licencia`, `Jugador`,
  `Genero`, `Categoria`, `Lado` (`nchar(10)`: llega con espacios), `Provincia`, `Email` (100), `Observaciones` (`ntext`),
  `Fecha`, `Aleatorio`, `Estado` y `FechaEstado`.
- `SFEP_Torneos_BuscoPareja_Contactos`: `IdContacto`, `IdBP` (el alta contactada), `QuienLicencia`, `QuienJugador`,
  `QuienEmail` (100), `Mensaje` (`ntext`) y `FechaContacto`.
- `Estado`: 'P' en la lista, 'V' inscrito, 'B' baja.
- Las fechas son `smalldatetime` (sin segundos).

Hasta esa fecha el código usaba nombres supuestos (`IdBuscoPareja` y `Fecha` en los contactos) y la API respondía 500.

## Quién puede apuntarse y qué se ve

- Solo en torneos de menores con la inscripción abierta. Al cerrarse, la API deja de dar los nombres.
- Con año de nacimiento dentro de los del torneo (`AnoMin` de `SFEP_Torneos_Desglose`; si no lo dice, 18 años como mucho).
- Quien ya está inscrito no puede apuntarse a la misma categoría, ni a otra si el torneo no deja jugar dos.

## Clave personal

Modificar, darse de baja y (novedad) darse de alta piden la clave personal de la licencia (`SFEP_Fichas.ClaveMod`, la
que envía «Solicita tu clave»). La API **no la lee**: la compara en la BD (distinguiendo mayúsculas, sin espacios a los
lados) y solo obtiene sí o no. Tras 5 fallos la licencia se bloquea 15 minutos, contando los de los demás trámites.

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
