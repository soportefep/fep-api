# Web antigua · Federación (federaciones, órganos de gobierno, equipo, transparencia, Asamblea)

> **Estado (30/11/2026)**: ficha y estadísticas de cada federación hechas.
>
> | Pieza | Estado |
> |---|---|
> | Listado de federaciones (`federaciones` de la API antigua) | ✅ Ya estaba: `GET /api/v1/federacion/federaciones` (módulo Territorios) |
> | `Datos_Federacion.asp?id=` (ficha y estadísticas) | ✅ `GET /api/v1/federacion/federaciones/{id}` y `…/{id}/estadisticas` |
> | `Organos_Gobierno`, `Equipo_FEP`, `Equipo_Tecnico`, `Federaciones`, `Estatutos`, `Ley_De_Transparencia` | Se quedan en el front: HTML fijo, no leen datos (sección 2) |
> | Estatutos y memorias (PDF) | Ya publicados en Contenidos: `GET /api/v1/contenidos/documentos?categoria=estatutos\|memorias` |
> | Micrositios de la Asamblea (25 y 26) y accesos `Acceso_Federaciones` / `Acceso_Estamento_*` | Pendiente: necesita inicio de sesión (con las escrituras y el login) |
> | Censo electoral y voto por correo (`Censo_*`, `Elecciones-0`, `Microsite_Sorteo`) | Pendiente: módulo de elecciones aparte (escribe, sube ficheros, con acceso) |
> | Formulario de contacto (`Contacto.asp`, envía un correo) | Pendiente: con las escrituras (necesita antispam y decidir destinatarios) |
>
> **Decisiones (30/11/2026)**: recuentos **igual que hoy** (mismas tablas, uniones y filtros que el ASP, sección 3),
> con parámetros en vez de SQL concatenado; año de la API = año actual en Madrid.

## 1. Páginas

| Página | Qué hace | Tablas | ¿Se migra? |
|---|---|---|---|
| `Federaciones.asp` (`/Federaciones`) | Lista **escrita en el HTML** con enlaces a `Datos_Federacion.asp?Id=N` (0–3, 6–19, 21, 22) | (solo las comunes) | El listado ya existe (`/api/v1/federacion/federaciones`) |
| `Datos_Federacion.asp?id=` | Ficha (presidente, dirección, teléfonos, email, web, bandera) y estadísticas del año | `SFEP_Federaciones`, `SFEP_Licencia`, `SFEP_Fichas`, `SFEP_Clubes`, `SFEP_Clubes_Licencia`, `SFEP_Web_Historial` | **Sí** |
| `Datos_Federacion2.asp` | Copia antigua de la anterior; nada la enlaza | igual | No |
| `Organos_Gobierno`, `Equipo_FEP`, `Equipo_Tecnico`, `Estatutos`, `Ley_De_Transparencia` | Texto, fotos y enlaces a PDF escritos en el HTML (`Ley_De_Transparencia` además lee convocatorias de formación que no pinta) | (solo las comunes) | No: front |
| `MyP_Comite.asp` | Redirige a `Post_Mujer_y_Padel` (las consultas de debajo no llegan a ejecutarse) | — | No |
| `Acceso_Federaciones`, `Acceso_Estamento_{Clubes,Deportistas,Tecnicos,Arbitros}` | Acceso de los miembros de la Asamblea: comprueba clave, **escribe** `SFEP_Censo_Acceso` y pone la cookie `ControlAsambleaSFEP` | `SFEP_Clubes`, `SFEP_Fichas`, `SFEP_Censo_Acceso`… | Pendiente (login) |
| `Microsite.asp?id=25\|26` | Micrositios de la Asamblea; sin cookie redirige a la opción de acceso (176 / 189) | `SFEP_Microsites*` | Pendiente (login) |
| `Asamblea_CerrarSesion.asp` | Borra la cookie | — | Pendiente (login) |
| `Censo_*`, `Elecciones-0`, `Microsite_Sorteo` | Censo electoral, voto por correo, sorteo | `SFEP_Censo_*` | Pendiente (elecciones) |
| `Contacto.asp`, `Contacto2.asp` | Formulario que manda un correo a la FEP | — | Pendiente (escrituras) |

## 2. Lo que se queda en el front

Órganos de gobierno, equipo, equipo técnico, transparencia y la página de estatutos son HTML fijo: nombres, cargos,
fotos y enlaces a `refs/docs/*.pdf` escritos a mano. No hay tabla que leer; si se quiere gestionar desde la base de
datos hará falta un modelo nuevo (fuera de esta migración). Los PDF de estatutos y memorias que sí están en
`SFEP_Web_Apartados_Archivos` ya salen por Contenidos.

## 3. `Datos_Federacion.asp?id=` → `/api/v1/federacion/federaciones/{id}` y `…/{id}/estadisticas`

`id` con `limpiar` y **sin comillas** en el SQL (inyección numérica). Sin fila → **500** (lee `rs_fed("Federacion")`
sobre EOF). `id` 0 = FEP (totales de España).

**Ficha**: `Federacion`, `Presidente`, `Direccion - CP - Localidad`, `Telefono1 - Telefono2`, `Email`, `Web` (con
`https://` delante; solo si no está vacía) y bandera `refs/images/<id>.jpg`. La API devuelve los campos sueltos,
los teléfonos como lista sin vacíos, la web con esquema y la bandera absoluta (`Contenidos:UrlBase` +
`Contenidos:CarpetaBanderas`, por defecto `refs/images/`). Nunca lee las columnas de claves, cuentas ni pasarelas.

**Estadísticas** (año = `year(now())`):

| Dato | Consulta del ASP (resumida) |
|---|---|
| Licencias de jugador | `SFEP_Licencia ⋈ SFEP_Fichas ON IdLicencia = LicenciaJugador`, `Año`, `Tipo='J'`, `Tramitado='S'` (+ `Federacion=id` si no es 0) |
| Puesto (solo si no es 0) | Mismo recuento agrupado por `Licencia.Federacion`, orden descendente; posición de `id` |
| Licencias de técnico | id 0: `Licencia ⋈ Fichas ON IdFicha ⋈ Federaciones ON Fichas.Comunidad = Federaciones.Comunidad`; id ≠ 0: `Licencia ⋈ Fichas ON IdFicha ⋈ Federaciones ON Licencia.Federacion = IdFederacion` y `Federacion=id`. `Tipo='T'`, `Tramitado='S'` |
| Licencias de juez-árbitro | Igual que técnico con `Tipo='A'` y `Fichas.ArbitroHabilitadoFEP='S'` |
| Clubes federados | `Federaciones ⋈ Clubes ON Comunidad ⋈ Clubes_Licencia`, `Año`, `Renovado='S'` (+ `IdFederacion=id`) |
| Género | Licencias de jugador por `Fichas.Genero` (`M` / `F`; otros valores no se pintan) |
| Edades | `Año - Year(FechaNac)`: ≤ 18 menores, 19–23 sub-23, 24–39 senior, > 39 veteranos (sin fecha: no cuenta) |
| Evolución | `SFEP_Web_Historial` (`Año`, `Federacion`, `Licencia`) de 2012 a 2025 **escritos en el código**, más el año en curso con el recuento en vivo (rotulado «2026» a mano) |

Diferencias de la API con el ASP:

- Parámetros en vez de SQL concatenado; `id` no numérico → 404 de ruta; federación inexistente o ≥ 100 (mismo filtro
  que el listado) → **404** (hoy, 500).
- Puesto: desempate por id de federación (el ASP dependía del orden del motor); las licencias sin federación no
  ocupan puesto (en el ASP, `cint(Null)` daba error 500 en toda la página).
- Evolución: todos los años de `SFEP_Web_Historial` anteriores al actual (no solo 2012–2025) y el actual en vivo con
  su año real.
- `FechaNac` se lee con `TRY_CONVERT(datetime, …, 103)` (texto dd/mm/aaaa), como en Licencias.
- Se mantienen las rarezas de los recuentos (técnicos y árbitros del total por comunidad de la ficha; por federación,
  por la de la licencia): decisión «igual que hoy».

## 4. Seguridad (para sistemas)

- `Datos_Federacion.asp`: inyección SQL numérica sin autenticar (`id` sin comillas).
- Asamblea: el acceso a los micrositios 25 y 26 solo comprueba que la cookie `ControlAsambleaSFEP` **no esté vacía**
  (sin firmar): cualquiera que la ponga a mano entra. Las claves de los clubes se comparan en claro (`ClaveMod`) y las
  de las federaciones están escritas en el código de `Acceso_Federaciones.asp` (rotarlas cuando se migre el acceso).
- `Contacto.asp`: sin captcha ni límite (se puede usar para enviar correo masivo a la FEP); el cuerpo mete sin escapar
  lo que escribe el usuario en un correo HTML; manda copia oculta de cada consulta a una cuenta personal de Gmail
  (datos personales fuera de la FEP).
