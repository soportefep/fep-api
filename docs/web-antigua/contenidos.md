# Web antigua · Contenidos (noticias, documentos, multimedia, portada, micrositios)

> **Estado (30/11/2026)**: los 4 lotes hechos.
>
> | Pieza | Estado |
> |---|---|
> | `/API/Produccion/Documentos` (`API\Produccion\Documentos.asp`) | ✅ Fachada Legacy idéntica (sección 4) |
> | Portada y marco común: `portada`, `noticias/destacadas`, `banners`, `avisos`, `patrocinadores`, `multimedia/fotos/ultimas`, `menu`, `redes-sociales` | ✅ `GET /api/v1/contenidos/…` |
> | Documentos por categoría y circulares: `documentos?categoria=`, `circulares`, `circulares/anios` | ✅ `GET /api/v1/contenidos/…` (lote 2) |
> | Noticias: `noticias`, `noticias/anios`, `noticias/etiquetas`, `noticias/{id}` | ✅ `GET /api/v1/contenidos/…` (lote 3) |
> | Multimedia y micrositios: `multimedia/galerias`, `multimedia/galerias/anios`, `multimedia/galerias/{id}`, `micrositios/{id}`, `micrositios/{id}/opciones/{idOpcion}` | ✅ `GET /api/v1/contenidos/…` (lote 4) |
> | Retransmisiones, mapa web y textos legales (contenido fijo en el HTML) | Se quedan en el front (duda 15) |
>
> **Decisiones (30/11/2026)**:
> - **Rutas**: `/api/v1/contenidos/…`. `web-fep-002`, que hoy llama sin el prefijo (`/api/v1/banners`…), tendrá que cambiar.
> - **HTML**: saneado en el servidor con lista blanca (HtmlSanitizer): sin scripts, `style`, `iframe`, eventos `on*` ni
>   enlaces `javascript:`; los campos de texto plano se entregan sin etiquetas.
> - **Imágenes de destacados y patrocinadores**: desde la carpeta que pinta hoy la web (`refs/images/` y
>   `refs/images/banners/`), configurable en `Contenidos:*` por si sistemas confirma otra (dudas 1 y 2).
> - **Diferencias con la web ASP**: URLs absolutas y codificadas; enlaces relativos de la web antigua resueltos contra ella;
>   «``» → comillas; destacadas con fecha y sin el 500 si hay menos de seis; últimas fotos solo de galerías y fotos
>   visibles; patrocinadores con nombre, tipo y sin el `https://https://`; desempate estable por id.
> - **Fachada `Documentos`**: igual que hoy (credenciales antes que la federación, URL sin «www» ni codificar,
>   `Calendario` sin recortar, cualquier federación); federación que no es un número → 400 (hoy, 500 o inyección).
> - **Lote 2**: siempre documentos de la FEP (`mantenimiento` mezclaba los de otras federaciones). **Estatutos y Memorias
>   se publican aquí** (Federación puede enlazarlos); **Dopaje no** (hoy su página no pinta la lista: duda 7, pendiente).
>   Cada circular con **su** fichero `refs/docs/<Linka>` (hoy todas descargan la misma). Filtros de año, mes y texto
>   (en referencia y asunto, comodines escapados) y paginación en el servidor (hoy en el navegador). Títulos y asuntos
>   sin HTML.
> - **Lote 3 (noticias)**: solo la web de la FEP (`Site='FEP'`), publicadas (visibles y no borradas); secciones `general`
>   (sin pádel adaptado, como `News.asp`), `adaptado` y `mujer-y-padel` (esta, solo de la FEP: hoy mezcla otras webs).
>   **Paginado y sin año por defecto** (todas, de la más reciente a la más antigua; `anio`/`mes` opcionales); la etiqueta
>   se busca **entera** en la lista separada por comas (hoy, trozo de texto: «Menores» casaba con «Menores Absoluto»), sin
>   inyección SQL. Detalle: 404 si no existe, está oculta o borrada o es de otra web (hoy, 500, redirección o la noticia de
>   Canarias/Galicia); cuerpo HTML saneado; `fecha` y aparte `fechaModificacion` (la que enseñaba la web); relacionadas del
>   mismo hashtag (o del «1»), **máximo 6** (hoy sin límite); no cuenta visitas (la web tampoco).
> - **Lote 4 (multimedia y micrositios)**, con el criterio de «lo que pinta hoy la web» para las dudas 3, 4, 12 y 14:
>   fotos en la carpeta del **año del evento** (`refs/Multimedia/<año>/`), como la web; **vídeos** guardados como URL o como
>   código de YouTube (la gestión pide el código): se devuelven `youtubeId` y la URL para incrustar, y un valor que no es
>   ni URL http(s) ni código, `null`; **no se suman visitas** (el «previo» escribía en cada consulta, con inyección); solo
>   galerías de la FEP (`Fed=0`; los años de la web eran de todas). Micrositios: solo visibles y no borrados (hoy no se
>   filtraban), sin el **25 y el 26** (Asamblea, módulo Federación); opciones que no son `NORMAL` (formularios de
>   inscripción) sin contenido; la primera publicación visible; archivos filtrados por micrositio y con su URL externa
>   respetada (hoy se rompía). 404 en vez de 500.
>
> ⚠️ **Para sistemas**: la web pública tiene **inyección SQL sin autenticar** en `News.asp` (`tematica` sin limpiar,
> l. 41/43), `Documentos_Multimedia.asp` (`ano` sin comillas y `modalidad`/`tipo` sin limpiar, l. 11–34) y
> `Microsite.asp`/`MicrositeNOVisible.asp` (`id` e `IdOpcion` sin limpiar, l. 8–53). `Documentos_Multimedia_Previo.asp`
> **escribe** en cada visita (`UPDATE … Visitas`, l. 19–20) con un `id` en contexto numérico que `limpiar` no protege
> (`0 or 1 like 1` actualiza todas las galerías). `Microsite.asp` refleja `request("Id")` sin codificar en un `value=""`
> (XSS reflejado, l. 929–930).

Análisis del comportamiento **real en producción** (copia de la web ASP en `mock-web\TICS\WEB`, solo lectura,
30/11/2026). No se ha abierto `include\conexion*.inc` ni ningún documento con credenciales; no se ha conectado a ninguna
BD. Lo marcado **SUPUESTO** no se puede confirmar sin ejecutar el ASP ni ver la BD: hay que comprobarlo con la
comparación en sombra o con una consulta de solo lectura autorizada. Columnas contrastadas con
`fep-api/docs/bd/catalogo-tablas.csv` (catálogo aproximado, sacado del SQL de la web). `web-fep-002` (desarrollo nuevo no
publicado) se usa **solo** como referencia de lo que el front espera.

---

## 1. Inventario

Rutas públicas según `web.config` (reglas de reescritura **por prefijo, sin `$`**). Ojo a dos reglas que «tapan» un
fichero: `^Noticias` → `News.asp` (l. 68–71) hace que **`/Noticias.asp` sirva `News.asp`**, y `^Retransmisiones` →
`Retrasmisiones.asp` (l. 152–155) hace que **`/Retransmisiones.asp` sirva `Retrasmisiones.asp`**: `Noticias.asp` y
`Retransmisiones.asp` son inalcanzables (código muerto).

| Página (ruta pública) | Qué muestra | Tablas | ¿Se migra aquí? |
|---|---|---|---|
| `index.asp` (`/Home`, raíz) | Portada: 6 noticias destacadas, eventos destacados, convocatorias de formación abiertas, banners fijos en HTML, barra lateral y pie | `SFEP_Noticias`, `SFEP_Banners` (`Evento`), `SFEP_Formacion_Calendario` + includes | **Sí** (salvo convocatorias → Formación, ya existe `GET /api/v1/formacion/convocatorias`) |
| `include\Menus.inc` (en todas) | Consultas comunes: avisos, banners de interés, destacados, eventos, patrocinadores, menú, redes sociales; y `limpiar()` de la web | `SFEP_Avisos`, `SFEP_Banners`, `SFEP_Patrocinadores`, `SFEP_Web_Menu`, `SFEP_Web_RS` | **Sí** |
| `include\BarraLateral.inc` | Avisos, banners «Destacado», banner fijo Pádel Adaptado, patrocinadores FEP | (de `Menus.inc`) | **Sí** |
| `include\PiePagina.inc` | Banners «Interés», banner fijo, «últimas fotos» (3) | `SFEP_Banners`, `SFEP_Galeria_Multimedia(_Archivos)` | **Sí** |
| `News.asp` (`/Noticias…`) | Listado de noticias filtrable por año, mes y temática | `SFEP_Noticias`, `SFEP_Noticias_Etiquetas` | **Sí** |
| `Noticias.asp` | Igual que `News.asp` + `response.write` de depuración del SQL | — | No: inalcanzable (regla `^Noticias`) |
| `Noticia.asp` (`noticia.asp?Idnoticia=N`) | Detalle: cuerpo HTML, adjuntos, relacionadas por hashtag | `SFEP_Noticias`, `SFEP_Noticias_Archivos`, `SFEP_Noticias_Hastag` | **Sí** |
| `MyP_Noticias.asp` (`/Post_Mujer_y_Padel`) | Noticias de Mujer y Pádel + top 3 de rankings absolutos y nº 1 de menores | `SFEP_Noticias` (`MujerYPadel='S'`); `SFEP_RankingFinal ⋈ SFEP_Fichas` | Noticias **sí** (filtro); rankings → Competición |
| `Documentos_Estatutos/_Memorias/_Reglamentos/_Normativas/_Mantenimiento/_Dopaje/_Ayudas/_Tarifas.asp` (`/Estatutos`, `/Memorias_Deportivas`, `/Reglamentos`, `/Normativas`, `/Mantenimiento_Pistas`, `/Dopaje`, `/Ayudas`, `/Tarifas_Arbitraje`) | Tablas de documentos PDF por categoría | `SFEP_Web_Apartados_Archivos` (`Dopaje` además `SFEP_Web_Apartados`) | **Sí** (ver duda sobre Estatutos/Memorias → Federación) |
| `Documentos_Circulares.asp` (sin regla; enlace directo) | Circulares con filtro en cliente (mes, año, texto) | `SFEP_Circulares` | **Sí** |
| `Documentos_Multimedia.asp` (`/Archivos_Multimedia`) | Galerías de fotos y vídeos por año, tipo y modalidad | `SFEP_Galeria_Multimedia` | **Sí** |
| `Documentos_Multimedia_Previo.asp?id=` | Redirige a fotos, vídeo o URL externa; **suma una visita** | `SFEP_Galeria_Multimedia` (**UPDATE**) | **Sí** (sin escribir) |
| `Documentos_Multimedia_Fotos.asp?Id=` | Fotos de una galería | `SFEP_Galeria_Multimedia ⋈ _Archivos` | **Sí** |
| `Documentos_Multimedia_Video.asp?Id=` | Vídeos (iframe) de una galería | idem | **Sí** |
| `Retrasmisiones.asp` (`/Retransmisiones`) | 5 iframes de YouTube **escritos en el HTML** | (solo las comunes) | No hay datos: contenido estático (ver duda) |
| `Retransmisiones.asp` | 1 iframe estático | — | No: inalcanzable |
| `Microsite.asp?id=&IdOpcion=` | Micrositio: menú de opciones, post HTML, adjuntos; tipo `NORMAL` o formulario de inscripción | `SFEP_Microsites`, `SFEP_Microsites_Menus`, `SFEP_Microsites_Posts`, `SFEP_Microsites_Archivos` | **Sí** (solo `NORMAL`; ids 25/26 de asamblea → Federación) |
| `MicrositeNOVisible.asp` | Igual sin filtrar `Visible` de las opciones (vista previa) | idem | No (vista previa de gestión) |
| `Microsite_Sorteo.asp` | Sorteo de censo electoral (**escribe** `SFEP_Censos_Sorteo`) | `SFEP_Censo_*Def` | No → Federación (elecciones) |
| `Mapa_Web.asp` (`/Mapa_Web`) | Enlaces escritos en HTML | (solo las comunes) | No: estático |
| `Aviso_Legal.asp`, `Politica_Cookies.asp`, `Politica_Privacidad.asp` | Textos legales en HTML (el `<title>` de los tres dice «Política de Privacidad») | (solo las comunes) | No: estático (ver dudas) |
| `Ley_De_Transparencia.asp` | Texto y 77 enlaces a `refs/docs/*.pdf` escritos en el HTML | (solo las comunes) | No → Federación |

Consultas «muertas» que se ejecutan en casi todas las páginas y **no se pintan**: `sql_noticias` (destacadas, l. 5 de
casi todas), `sql_monitor`/`sql_foco`/`sql_juez` (formación) en `Mapa_Web`, `Aviso_Legal`, `Politica_*`,
`Ley_De_Transparencia`, `Retrasmisiones`; y 11 consultas de calendario por mes con `ano` sin asignar (`Año=''`, sin filas)
dentro de `Documentos_Ayudas/_Estatutos/_Memorias/_Normativas/_Reglamentos/_Mantenimiento/_Tarifas` (copia de una página de
calendario; 15 `Conn.execute` por visita). La API nueva no las reproduce.

---

## 2. Comunes de la web pública

- **Ficheros** en Windows-1252 (`<meta charset=iso-8859-1>`); `<%@ Language=VBScript %>` sin `CODEPAGE` → la BD se
  pinta en la página de códigos del servidor (SUPUESTO 1252). La API nueva devuelve UTF-8.
- **Configuración regional es-ES** (SUPUESTO, como en el resto de documentos): `formatdatetime(d,1)` = fecha larga
  («lunes, 30 de noviembre de 2026»), `formatdatetime(d,2)` = `dd/MM/yyyy`, `formatdatetime(d,4)` = `HH:mm`.
- **`limpiar()` de la web** (variante **W**, en `include\Menus.inc` l. 30–74, distinta de todas las de la API): **no**
  pasa a mayúsculas ni recorta; quita `,` `=` `/` `?` `$` `--` `+` `@@` `%27` `%3D` `LEN(` `version` `IIF` `SHELL`
  `SUBSTRING` `CurDir` `exists` `http` y las palabras en mayúsculas `UPDATE` `INSERT` `SELECT` `UNION`, ` TOP `, ` GROUP `,
  ` OR `, ` AND `, ` IN `, ` ASC(`; `DELETE`/`DROP` → `.`; `%` → `&#37;`, `<`/`>` → entidades, `;` → `,`, `script` → `.`.
  Es **sensible a mayúsculas** (`or`, `union`, `select` en minúsculas pasan) y de una sola pasada. No protege contextos
  numéricos. Muchas páginas ni la usan (`request()` directo).
- **Sin paginación** en ninguna página: se traen todas las filas (un año entero de noticias, todas las circulares…).
- **Sin idioma**: nada filtra por idioma (las tablas `FGP_*` con columnas `_eu` son de otra federación y solo las toca
  `gestion\1-CorreccionesSistemaFVP.asp`).
- **Sin fechas de publicación**: ningún contenido tiene «publicar desde/hasta»; la visibilidad es solo
  `Visible='S'`/`Borrado='N'` (donde existen) y la caducidad es manual.
- **Errores**: `httpErrors errorMode="Detailed"` (l. 4): un recordset vacío leído sin comprobar `EOF` da **500** con el
  texto del error (varios casos abajo).
- **Rutas de ficheros**: todas relativas a la raíz del sitio `https://www.padelfederacion.es/` (`refs/…`, `Paginas/…`),
  concatenadas **sin codificar** (espacios, `ñ`, `#` tal cual). Se suben con Persits.Upload desde `gestion\` a
  `C:\inetpub\vhosts\padelfederacion.es\httpdocs\<carpeta>\`.
- **Campos con HTML** pintados sin codificar: cuerpo de noticia, `DescriCorta`, `Titulo` (con `` ` `` `` ` ``), `Post` de
  micrositio, `Texto` de eventos, `Aviso`, `TextoArchivo`, `Contenido` de circulares, `Evento`/`Subtitulo` de galerías.
  Lo escribe personal de la FEP desde la gestión (XSS almacenado solo si se compromete una cuenta de gestión).

---

## 3. Por tipo de contenido

### 3.1 Noticias (`SFEP_Noticias`)

Columnas (catálogo): `IdNoticia`, `Fecha`, `Ano`, `Titulo`, `DescriCorta`, `Noticia` (cuerpo HTML), `Foto` (miniatura),
`Foto1`/`Foto1G`/`Foto2`/`Foto2G`, `Link`, `TextoLink`, `Ventana`, `Destacada`, `Orden`, `Visible`, `Borrado`,
`TipoNoticia`, `Plantilla`, `Etiquetas`, `Visitas`, `QuienMod`, `FechaMod`, `Torneo`, `Apartado`, `Site`, `MujerYPadel`,
`Adaptado`, `Microsite`, `GaleriaFotos`, `GaleriaVideo`, `Opcion`, `style`, `Fallecido`, `BloqueoRecalcular`.

**Alta en la gestión** (`gestion\Noticias_Nueva_Subir.asp`, solo para entender los datos):
- `IdNoticia` = máximo + 1 (no autonumérico; SUPUESTO). `Ano = year(Fecha)`. `Borrado='N'`, `Visitas=0`.
- `Site` según la federación del usuario: 0 → `FEP`, 13 → `CAN`, 8 → `GAL` (misma tabla para tres webs).
- `Titulo` y `DescriCorta`: las comillas `"` se guardan como `` `` `` (dos acentos graves); las páginas lo deshacen con
  `replace(…,"``",Chr(34))` (no todas: `News.asp` no).
- `TipoNoticia` decide `Link`/`Ventana`/`Plantilla`:

  | `TipoNoticia` | Significado | `Link` | `Ventana` | `Plantilla` |
  |---|---|---|---|---|
  | 0 | Solo titular | `#` | `_parent` | 0 |
  | 1 | Enlace externo | URL del formulario | del formulario | 4 |
  | 2 | Noticia con cuerpo | `noticia.asp?Idnoticia=<id>` (FEP) / `noticia?Idnoticia=<id>` (otras) | `_parent` | del formulario (1 = muestra `Foto1` sobre el cuerpo) |
  | 3 | Torneo | `Prueba_UltimaHora.asp?IdTorneo=<t>` (FEP) / `Torneo_previo?Id=<t>` | `_parent` | 5 |
  | 4 | Apartado de la web | `SFEP_Web.Link` del apartado elegido | `_parent` | 5 |

- `Foto`: imagen recortada y redimensionada (650×434 en FEP) guardada como `<aleatorio de 10 cifras>.jpg` en
  `refs\Noticias\`; `Foto1…`, adjuntos: nombre original en la misma carpeta.
- `Destacada='S'` + `Orden`: al dar de alta una destacada se renumeran todas las del `Site` (`orden*10`, `+1`, y luego
  1..n vía `SFEP_AuxNoticias`). `Orden=0` = no sale en portada.
- Dos usuarios concretos de la gestión crean siempre con `Visible='N'` (revisión previa) y se manda un correo.
- Adjuntos (`SFEP_Noticias_Archivos`: `IdArchivo`, `IdNoticia`, `Icono`, `Archivo`, `Link`): `Archivo` = fichero en
  `refs\Noticias\` **o** una URL `http…`; `Link` = **texto** visible; `Icono` = `pdf`, `xls`, `doc`, `avi`, `ppt`, `fac`,
  `web`, `pic`, `fli`, `you`, `mp3`, `TOR`, `Fot`.
- Hashtags (`SFEP_Noticias_Hastag`: `id`, `IdNoticia`, `Hastag`): hasta 2 por noticia; sirven para «relacionadas».
  `Etiquetas` es texto libre; el desplegable de temáticas sale de `SFEP_Noticias_Etiquetas.Etiqueta`.

#### Portada (`index.asp` l. 5, 243–263)
`SELECT SFEP_Noticias.* … WHERE Visible='S' AND Borrado='N' AND Destacada='S' AND Site='FEP' and Orden<>0 ORDER BY Orden`.
Pinta **exactamente 6** con `do while not i>6` **sin comprobar `EOF`** → con menos de 6 destacadas, **500**. Por cada
una: imagen `refs/Noticias/<Foto>`, enlace `Link` con `target=Ventana`, titular con `` `` `` → `"`. Sin fecha.
Empates de `Orden` sin desempate.

#### Listado (`News.asp`)
- Parámetros (`request`, GET o POST; el formulario hace POST a `Noticias`): `anonoti`, `mesnoti`, `tematica`, con
  `limpiar` W (l. 11–13).
- Año por defecto (l. 8, 15–17): el **mayor `Ano` de toda la tabla** (sin filtrar `Site`, `Visible` ni `Borrado`): si la
  última noticia del año es de Canarias o está borrada, la página arranca en un año que puede salir vacío.
- Mes: vacío → `13` (= todos). Temática: vacía o `--` → todas.
- Consulta (l. 32–46): `SFEP_Noticias.* WHERE Borrado='N' AND Visible='S' AND Year([Fecha])='<año>' [AND Month([Fecha])='<mes>']
  and site='FEP' and adaptado='N' [AND Etiquetas Like '%<tematica>%'] ORDER BY Fecha DESC`. **El filtro por temática usa
  `request("tematica")` sin `limpiar`** (l. 41, 43): ⚠️ **inyección SQL sin autenticar** (POST salta el filtro de IIS).
  `Like` por subcadena (`%`/`_` del usuario son comodines; «Menores» casa con «Menores Absoluto»…).
- `Adaptado='S'` (pádel adaptado) queda **fuera** del listado general; `MujerYPadel` no se filtra (salen también aquí).
- `sql_mes` (l. 19) concatena `anonoti` **sin comillas** en un `HAVING`; no se pinta, pero se ejecuta (texto → 500).
- Sin paginación; el total se cuenta recorriendo el recordset (l. 48–54).
- Por fila (l. 311–331): imagen `refs\Noticias\<foto>` (con **barras invertidas**), `target=_blank` si `TipoNoticia=1`
  (ignora `Ventana`), titular **sin** deshacer `` `` ``, fecha `formatdatetime(Fecha,1)&" "&formatdatetime(Fecha,4)`,
  visitas, `Descricorta` (HTML).
- `formatdatetime(NULL)` → 500 si alguna noticia visible no tiene `Fecha` (SUPUESTO que no ocurre).

#### Detalle (`Noticia.asp?idnoticia=N`)
- `id = limpiar(request("idnoticia"))` (l. 10) en contexto **numérico sin comillas** (l. 12, 26, 32, 38–42):
  inyección posible (`limpiar` W no quita `or` en minúsculas). Texto no numérico → 500.
- Lee la noticia **sin filtrar `Site`** (l. 12): `noticia.asp` de la FEP enseña noticias de Canarias o Galicia.
  Inexistente → `rs("visitas")` sobre EOF → **500**. `Visible='N'` o `Borrado='S'` → `Response.Redirect("Noticias.asp")`.
- El contador de visitas **no se actualiza** (`'Conn.Execute(sSQL)` comentado, l. 20–21).
- Pinta: `<title>` = `left(Titulo,100)`; Open Graph con imagen absoluta
  `https://www.padelfederacion.es/refs/noticias/<foto>` y descripción `descricorta`; `h1` = `Titulo` y `h4` =
  `descricorta` con `` `` `` → `"`; fecha = **`FechaMod`** en formato largo (no `Fecha`); visitas; `Etiquetas` tal
  cual; si `plantilla=1`, imagen `refs/Noticias/<Foto1>` (l. 290–291); cuerpo `Noticia` **HTML tal cual** (l. 298).
- Adjuntos (l. 26, ~315–357): `SFEP_Noticias_Archivos WHERE IdNoticia=<id> ORDER BY IdArchivo DESC`; URL = `Archivo` si
  empieza por `http`, si no `refs/Noticias/<Archivo>` (l. 319); icono según `Icono`; texto = `Link`.
- Relacionadas (l. 32–43, ~361–396): si la noticia tiene hashtag (primera fila sin orden, filtrando `Site='FEP'`), todas
  las de `Site='FEP'`, visibles y no borradas con ese `Hastag`, menos ella; si no tiene, las del hashtag `'1'`.
  `ORDER BY Fecha DESC`, **sin límite**. Pinta imagen, titular, fecha larga, visitas y `DescriCorta`; `target=_blank` si
  `TipoNoticia=1`.

#### Mujer y Pádel (`MyP_Noticias.asp` l. 6)
`WHERE Borrado='N' AND Visible='S' AND MujerYPadel='S' ORDER BY Fecha DESC`, **sin filtrar `Site` ni `Adaptado`**, sin
límite. Mismo pintado que `News.asp` (sí deshace `` `` ``).

#### Riesgos
Inyección SQL (`tematica`, `idnoticia`, `anonoti`); 500 con menos de 6 destacadas o id inexistente; noticias de otros
`Site` visibles por id; HTML del cuerpo sin sanear (incluye `<script>`/`style` si los pega el redactor); datos personales:
las noticias nombran y muestran fotos de deportistas (también menores), pero es contenido **ya publicado**; `QuienMod` es
un id de usuario de gestión: no exponer.

### 3.2 Documentos por categoría (`SFEP_Web_Apartados_Archivos`)

Columnas (catálogo): `Pagina`, `TextoArchivo`, `Archivo`, `icono`, `Revision`, `Linka`, `site`; las páginas leen también
**`Ocupa`** (no está en el catálogo; como las páginas funcionan, SUPUESTO que existe). **No hay `Visible` ni `Borrado`**: la
gestión borra con `DELETE` (catálogo). Alta: `gestion\Configuracion_Documentacion_Subir.asp` → fichero en `refs\docs\`
(nombre original), `Pagina` = tipo elegido, `icono` = tipo de documento, `Revision` y `Linka` del formulario, `site` según
federación del usuario.

Todas las páginas (l. 8) hacen `SELECT TextoArchivo, Archivo, icono, Revision, Ocupa … WHERE Pagina='<p>' [and Site='FEP']
ORDER BY <orden>` y pintan (l. ~215–223) una fila por documento: `TextoArchivo` (HTML), `Revision` y un icono PDF fijo con
enlace `refs/docs/<Archivo>` (`target=_blank`). **`icono`, `Ocupa` y `Linka` no se usan.**

| Página / ruta | `Pagina` | ¿Filtra `Site='FEP'`? | Orden |
|---|---|---|---|
| `Documentos_Estatutos` · `/Estatutos` | `estatutos` | Sí | `Revision DESC` |
| `Documentos_Memorias` · `/Memorias_Deportivas` | `memorias` | Sí | `Revision DESC` |
| `Documentos_Normativas` · `/Normativas` | `normativa` | Sí | `Revision DESC` |
| `Documentos_Reglamentos` · `/Reglamentos` | `reglamento` | Sí | `TextoArchivo` |
| `Documentos_Tarifas` · `/Tarifas_Arbitraje` | `tarifas` | Sí | `TextoArchivo` |
| `Documentos_Ayudas` · `/Ayudas` | `ayudas` | Sí | `TextoArchivo` |
| `Documentos_Mantenimiento` · `/Mantenimiento_Pistas` | `mantenimiento` | **No** (salen los de otras federaciones) | `Revision DESC` |
| `Documentos_Dopaje` · `/Dopaje` | `dopaje` | **No** | `TextoArchivo` — **se consulta y no se pinta**: la página es texto fijo con un enlace a la lista de la AMA; `SFEP_Web_Apartados` (`Pagina='dopaje'`) tampoco se pinta |

`Revision` es texto (SUPUESTO): el orden `DESC` es alfabético. Sin desempate. Riesgos: ninguno de inyección (no hay
parámetros); HTML en `TextoArchivo`; URLs sin codificar.

### 3.3 Circulares (`SFEP_Circulares`)

Columnas: `IDCircular`, `Mes`, `Ano`, `Fecha`, `Nombre` (referencia, p. ej. «CIRCULAR 18-2026-SG»), `Contenido`
(asunto), `Linka` (fichero en `refs\docs\`), `Visible`, `Borrado`, `QuienMod`, `FechaMod`. Alta y baja lógica
(`Borrado='S'`) en `gestion\Configuracion_Documentacion_Subir.asp` (la baja tiene `,,` en el SQL: **falla siempre**;
SUPUESTO que se borra por otra vía o no se borra).

`Documentos_Circulares.asp` (l. 8, 12): `WHERE Borrado='N' AND Visible='S' ORDER BY Fecha DESC, Nombre DESC`; años
distintos para el filtro. Pinta (l. 259–268) `Nombre`, `Contenido` (también en `data-titulo`, sin codificar),
`formatdatetime(Fecha,2)` y… **un enlace fijo a `refs/docs/CIRCULAR 18-2026-SG.pdf` en todas las filas**: calcula
`linka = "refs/docs/" & Linka` y no lo usa (**bug**: hoy todas las circulares descargan la misma). Filtros de mes, año y
texto en JavaScript sobre la tabla.

### 3.4 Multimedia (`SFEP_Galeria_Multimedia`, `SFEP_Galeria_Multimedia_Archivos`)

Galería: `IdGaleria`, `Evento` (título), `FechaEvento`, `Descripcion`, `NumArchivos`, `Visible`, `Tipo` (`FOT`/`VID`),
`Visitas`, `categoria` (`ABSOLUTO`/`MENORES`/`VETERANOS`), `dir` (`#` = interna; si no, URL externa), `imagen`
(portada, guardada como `<año de subida>/<fichero>`), `Fed` (federación). Elemento: `IdArchivo`, `IdGaleria`, `orden`,
`Archivo`, `ArchivoGrande`, `Subtitulo`, `Visible`, `Visitas`, `QuienMod`, `FechaMod`. Ficheros en
`refs\Multimedia\<year(now())>\` (**año de subida**). Vídeos: la gestión pide «solo el código del vídeo de YouTube»
(`Multimedia_Videos_Nuevo.asp`) pero la web lo usa como `src` del iframe (ver dudas).

- **Listado** (`Documentos_Multimedia.asp`): años = `Year(FechaEvento)` de galerías visibles (de **todas** las
  federaciones); año por defecto el mayor. Parámetros `ano`, `modalidad`, `tipo` por `request()` **sin `limpiar`**
  (l. 11–25): `WHERE Year([FechaEvento])=<ano>` (**sin comillas**) `AND Visible='S' and Fed=0 [and Categoria='<m>'] [and
  Tipo='<t>'] ORDER BY Year(FechaEvento) DESC, FechaEvento DESC` → ⚠️ **inyección SQL sin autenticar**. Por galería:
  portada `refs/Multimedia/<imagen>`, enlace `Documentos_Multimedia_Previo.asp?id=<IdGaleria>` (`_blank` si `dir<>"#"`),
  `Evento`, fecha «`d` de `Mes`», visitas.
- **Previo** (`Documentos_Multimedia_Previo.asp`): `id` vacío → `111111111111`; `limpiar` W; lee la galería **sin mirar
  `Visible`**; **`UPDATE SFEP_Galeria_Multimedia SET Visitas=<n+1> WHERE IdGaleria=<id>`** (escritura en un GET; con
  `0 or 1 like 1` reescribe las visitas de todas); inexistente → 500; redirige a `…_Video.asp?Id=` (`VID`),
  `…_Fotos.asp?Id=` o a `dir` (URL externa).
- **Fotos / Vídeo** (`…_Fotos.asp`, `…_Video.asp`, l. 8–10): `limpiar` W y `IdGaleria=<id>` sin comillas;
  `WHERE _Archivos.Visible='S' AND IdGaleria=<id> AND Galeria.Visible='S' ORDER BY _Archivos.orden` (sin filtrar `Fed`).
  Sin filas → **500** (lee `rs("Evento")` sobre EOF). Fotos: `https://padelfederacion.es/refs/Multimedia/<year(FechaEvento)>/<Archivo>`
  (host **sin `www`**; `ArchivoGrande` no se usa); fecha mostrada = `FechaMod` **de la primera foto**. Vídeo: un
  `<iframe src="<Archivo>">` por elemento con `Subtitulo` como `h1`.
- **Últimas fotos** (`PiePagina.inc` l. 31–41): `TOP 3 … WHERE Tipo='FOT' and Fed=0 ORDER BY _Archivos.FechaMod DESC`
  **sin filtrar `Visible`** de galería ni de foto (salen fotos ocultas). URL
  `https://www.padelfederacion.es/refs/Multimedia/<year(FechaEvento)>/<Archivo>`, enlace al «previo».
- Riesgos: inyección (listado, previo); escritura en GET; 500 por EOF; la carpeta del año se calcula con `FechaEvento`
  pero se sube con el año de subida (galerías de diciembre subidas en enero → imágenes rotas, SUPUESTO); fotos de menores
  ya publicadas.

### 3.5 Banners y portada (`SFEP_Banners`)

Columnas: `IdBanner`, `Banner` (título), `Texto`, `Imagen`, `Imagen2`, `Link`, `ventana`, `orden`, `Tipo`, `Visible`,
`Borrado`, `portal`, `pie`, `ModQuien`, `ModFecha`. Todas las consultas en `Menus.inc` (l. 7, 11, 15):
`WHERE Borrado='N' AND RTrim([Tipo])='<tipo>' and Visible='S' and Portal='FEP' ORDER BY orden` (sin desempate).

| Tipo | Dónde | Imagen pintada | Carpeta donde la sube la gestión | Campos pintados |
|---|---|---|---|---|
| `Interes` | `PiePagina.inc` l. 13–18 («Enlaces de interés») | `refs/images/banners/<imagen>` (relativa) | `refs\images\Banners\` ✔ | `banner`, `Link`, `ventana` |
| `Destacado` | `BarraLateral.inc` l. 26–36 | `https://www.padelfederacion.es/refs/images/<Imagen>` | `refs\images\Banners\` ✘ **no coincide** (ver dudas); `Imagen2` se lee y no se usa | `Banner` (título del bloque), `Link` (sin `target`) |
| `Evento` | `index.asp` l. 272–287 («Eventos destacados e inscripciones abiertas») | `refs/images/Banners/<Imagen>` | `refs\images\Banners\` ✔ | `Banner`, `Texto` (HTML; suele llevar fechas y sede en texto libre: «06 NOV - 8 NOV - ZARAGOZA - …»), `Link`, `RTRIM(Ventana)` |

`Imagen` de los destacados se guarda con `File.OriginalPath` (con navegadores antiguos, ruta completa del equipo del
usuario, SUPUESTO). Además, la portada tiene banners **escritos en el HTML** (`index.asp` l. 408–423: patrocinios
comerciales y «Productos Homologados»), `BarraLateral.inc` el de Pádel Adaptado y `PiePagina.inc` el del canal de
denuncias y un sello: **no están en BD** (duda: ¿pasan a BD o se quedan en el front?).

### 3.6 Avisos (`SFEP_Avisos`)

Columnas: `IdAviso`, `fecha`, `Aviso` (texto/HTML), `link`, `ventana`, `visible`, `Borrado`, `Orden`, `POrtal`,
`imagen`/`iamgen`, `ModQuien`, `ModFecha`. `Menus.inc` l. 3: `WHERE Visible='S' AND Borrado='N' AND (Portal='FEP' Or
Portal='AMB') ORDER BY Fecha DESC`, sin límite ni caducidad. `BarraLateral.inc` l. 5–17: bloque «AVISOS» solo si hay
alguno; por aviso `formatdatetime(Fecha,1)&"-"&formatdatetime(Fecha,4)` y enlace `Link` con `target=ventana`. `Orden` e
`imagen` no se usan en la web FEP (la imagen es del «popup» de Canarias, `gestion\POPUP_Subir.asp`, `Portal='CAN'`).

### 3.7 Patrocinadores (`SFEP_Patrocinadores`)

Columnas: `IdPatrocinador`, `Patrocinador` (nombre), `Logo`, `Link`, `orden`, `Ver`, `Borrado`, `Federacion`, `tipo`
(`P` patrocinador / `C` colaborador), `Liga`, `Categoria`, `QuienMod`, `FechaMod`. `Menus.inc` l. 19: `WHERE Borrado='N'
and Ver='S' and Federacion=0 [repetido] ORDER BY orden` (patrocinadores **y** colaboradores mezclados; los de ligas
—`Liga`— comparten tabla). `BarraLateral.inc` l. 62–68: logo `https://www.padelfederacion.es/refs/images/banners/<Logo>`,
enlace `"https://" & Link` (el `Link` se guarda **sin esquema**: uno con `http…` queda `https://http…`), `_blank`, sin
`alt`. La gestión sube el logo a **`Paginas\images\`**, no a `refs\images\banners\` (ver dudas).

### 3.8 Menú y redes sociales (cabecera, `Menus.inc` l. 23, 27)

`SFEP_Web_Menu` (`IdOpcion`, `Site`, `Opcion`, `Orden`, `Link`, `Ventana`, `Icono`, `Nivel`, `Origen`): nivel 1 `WHERE
Site='FEP' AND Nivel=1 ORDER BY Orden`; nivel 2 por cada opción `Origen=<IdOpcion>` (una consulta por opción; en cada
página **dos veces**, menú y menú móvil). Sin `Visible`. `SFEP_Web_RS` (`Red`, `URLRED`, `icono`, `Orden`; catálogo sin
columnas) `ORDER BY Orden`. `Link` son rutas relativas de la web antigua (`Organos_De_Gobierno`, `microsite.asp?id=7`…).

### 3.9 Micrositios (`SFEP_Microsites`, `_Menus`, `_Posts`, `_Archivos`)

Micrositio: `IdMicrosite`, `Microsite` (título), `Tipo`, `Visible`, `Borrado`, `Federacion`, `FechaUlt`. Opción (menú):
`IdMenu`, `IdMicrosite`, `Menu`, `orden`, `tipo` (`NORMAL`, `RNK`, otros = formulario de inscripción), `Visible`,
`Borrado`. Post: `IdPost`, `IdMicrosite`, `IdMenu`, `Subtitulo`, `Post` (HTML), `DiaPost`, `Visible`, `Borrado`.
Archivo: `IdArchivo`, `IdPost`, `Archivo` (**texto visible**), `Link` (**fichero** en `Paginas\Microsites\` o URL), `Icono`
(nombres **al revés** que en noticias). Los usan también Elecciones y Circuito de Menores en la gestión.

`Microsite.asp`:
- `request("id")` e `IdOpcion` **sin `limpiar` ni comillas** (l. 8, 12, 42, 49, 53) → ⚠️ **inyección SQL sin autenticar**;
  `cint(request("id"))` (l. 21, 28) → 500 si no es número.
- Micrositios 25 y 26: si no hay cookie `ControlAsambleaSFEP`, redirige a una opción fija (acceso de la Asamblea) →
  módulo Federación.
- Opciones: `WHERE IdMicrosite=<id> and borrado='N' and Visible='S' ORDER BY Orden`; opción por defecto la primera;
  opción pedida con los mismos filtros. **El micrositio no se filtra en SQL**: `Visible` solo se mira al pintar (l. 879) y
  **`Borrado` nunca**.
- Post: `WHERE IdMicrosite=<id> AND IdMenu=<op>` **sin orden ni `Visible`/`Borrado`** (se pinta el primero).
- Archivos: `Posts ⋈ Archivos WHERE Posts.IdMenu=<op>` (sin `IdMicrosite`); enlace **siempre**
  `Paginas/Microsites/<Link>` (l. 915) → los enlaces web guardados como URL quedan rotos.
- Tipo `NORMAL` (l. 884): `Subtitulo` + `Post` (HTML) + adjuntos. Otro tipo: formulario de inscripción a un simposio
  (`Microsite_Inscripcion.asp`, datos personales) → fuera de alcance; refleja `request("Id")`/`IdOpcion` en `value=""`
  sin codificar (XSS, l. 929–930).
- Una opción inexistente → 500 (EOF).

### 3.10 Retransmisiones y páginas estáticas

`Retrasmisiones.asp`: 5 iframes `https://www.youtube.com/embed/<código>` escritos en el HTML; no hay tabla. `Mapa_Web`,
`Aviso_Legal`, `Politica_Cookies`, `Politica_Privacidad`: texto fijo. No necesitan endpoint (o, si se quiere editar sin
desplegar, pasarían a un contenido gestionable: decisión pendiente).

---

## 4. `Documentos` de la API antigua (`API\Produccion\Documentos.asp`) — documentos de una federación

| Ruta pública | Fichero | Para qué | ¿Solo lectura? |
|---|---|---|---|
| `/API/Produccion/Documentos` | `Documentos.asp` | Documentos que una federación territorial sube desde la gestión (`gestion\Up_Documentos*.asp`) | Sí |

**Reescritura** (`web.config` l. 624–627): `^API/Produccion/Documentos` → `API/Produccion/Documentos.asp`. **Prefijo sin
`$`** y sin `stopProcessing` (`/API/Produccion/DocumentosX` también llega). No se solapa con ninguna otra regla de
`Produccion` (`Ligas_Documentos` empieza distinto). Está **antes** de la regla `https` (l. 1020): en HTTP plano se reescribe
y luego se redirige con 303 (SUPUESTO, igual que en `licencias.md`). Copia en `/API/Desarrollo/Documentos` (l. 500–503;
otra conexión y **sin** la clave `Calendario`) y `API\Desarrollo\Calendario.asp` es otra copia con `Calendario`: fuera de
alcance.

### Comunes
- Parámetros por `request("…")` (QueryString, Form, Cookies…): GET o POST indistinto.
- Credenciales: `SELECT SFEP_Federaciones.IdFederacion FROM SFEP_Federaciones WHERE SFEP_Federaciones.Org_id='<Org_id>'
  AND SFEP_Federaciones.Secret_Key='<Secret_Key>'` (tras `limpiar`, en mayúsculas → depende de intercalación CI).
  **`IdFederacion` no se usa**: la federación consultada llega **por parámetro**, cualquier integrador lee los documentos
  de cualquier federación.
- SQL concatenado; `federacion` **sin comillas**.
- JSON escrito a mano, **sin escapar**.
- `Content-Type: application/json; charset=utf-8` (`response.Charset="utf-8"` + `ContentType`).
- **Bytes antes del JSON**: `<%@LANGUAGE="VBSCRIPT" CODEPAGE="65001"%>` CRLF, **línea vacía** CRLF, `<!--#INCLUDE
  Virtual="/include/conexionSQL.inc"-->` CRLF, `<%`: como las 6 de `licencias.md` con línea vacía. El cuerpo empieza
  probablemente por esos CRLF + lo que emita el include (SUPUESTO). Nada después (`response.end` en las dos salidas).
- Fichero UTF-8 sin BOM, CRLF.
- Filtro de IIS (`SQLInjection2`) solo en la query string; por POST no se filtra.

### Tabla usada
| Tabla | Columnas usadas | Notas |
|---|---|---|
| `SFEP_Federaciones` | `IdFederacion`, `Org_id`, `Secret_Key` | Credenciales |
| `SFEP_Federaciones_Archivos` | `Federacion`, `Archivo`, `Descripcion`, `Calendario`, `QuienMod` (orden) | También `IdArchivo` y `FechaMod` (gestión; `IdArchivo` no está en el catálogo) |

Cómo se rellena (`gestion\Up_Documentos_Nuevo.asp` → `Up_Documentos_Subir.asp`): el usuario de una federación sube un
fichero a `httpdocs\Paginas\Docs\` con **`OverwriteFiles = True`** (un fichero con el mismo nombre de otra federación lo
**sobrescribe**) y `On Error Resume Next`; `Archivo = File.OriginalPath` (con navegadores antiguos, la **ruta completa del
equipo del usuario**, con `\`; con los actuales, solo el nombre; SUPUESTO); `Descripcion` (máx. 255 en el formulario);
`Calendario` = `N`/`S` (desplegable «Calendario: NO/SI»; filas antiguas quizá NULL, SUPUESTO); `QuienMod` = **id del
usuario de gestión**; `FechaMod = now()`; `Federacion` = la del usuario. Baja: `DELETE` físico por `IdArchivo`. La gestión
lista con el mismo `ORDER BY QuienMod DESC`.

### La función `limpiar()`
Extraída y comparada con `diff` contra la de `API\Produccion\provincias.asp`: **idénticas byte a byte** → variante **A**
(`UCASE`, `RTRIM`+`LTRIM`, `Á É Í Ó Ú` → `A E I O U`, `'`→`´`, `=`→`.`, `UPDATE`/`INSERT`/`DELETE`/`DROP`→`.`,
`SELECT`/`UNION`/`TOP`/`GROUP `/`IIF`/`CHR`/`ASC(`/`SHELL`/`SUBSTRING`→``, `%00`→``, `%`→`&#37;`, `>`/`<`→entidades,
`;`→`,`, `&`→` AND `; las de minúsculas nunca coinciden). Se aplica a `Org_id`, `Secret_Key` y `federacion`; **no** a
los datos de salida.

### Parámetros
| Parámetro | Tratamiento |
|---|---|
| `Org_id`, `Secret_Key` | `limpiar` A; entre comillas |
| `federacion` | `limpiar` A (recortado, mayúsculas); obligatorio; **sin comillas** en SQL (l. 25) |

### Orden de comprobación
Cada `final` hace `response.end`: **gana la primera** (la guarda `fuera` sobra).
1. Credenciales (l. 11–16) → `001`. **Antes** que la federación: sin credenciales y sin federación → `001`.
2. `federacion` vacío tras `limpiar` (l. 17; solo espacios también) → `002`.
3. `federacion` no numérico (`ABC`, `7,8`, `7%`…) → error SQL → **500** (l. 26; no se ha escrito nada del JSON).
4. `correcto("100")` (l. 27). Federación sin documentos o inexistente → **`100` con lista vacía** (no hay estado de «sin
   datos»).

Error, forma exacta: `{"result":"001", "Documentos": []}` (espacio antes de `"Documentos"` y tras su `:`). Igual con
`002`.

### Consulta
| # | Línea | Consulta | Notas |
|---|---|---|---|
| 1 | 11 | Credenciales | |
| 2 | 25 | `SELECT SFEP_Federaciones_Archivos.Federacion, SFEP_Federaciones_Archivos.Archivo, SFEP_Federaciones_Archivos.Descripcion, SFEP_Federaciones_Archivos.Calendario FROM SFEP_Federaciones_Archivos WHERE SFEP_Federaciones_Archivos.Federacion=<federacion> ORDER BY SFEP_Federaciones_Archivos.QuienMod DESC` | **Ordena por el id del usuario que lo subió**, no por fecha: los documentos de una federación (casi siempre del mismo usuario) salen **sin orden definido** entre sí. Sin filtro de visibilidad (no existe). `Federacion` es numérica: `1E2` casa con 100, `-1` → vacío |

### Respuesta correcta — forma exacta
```
{"result":"100","Documentos": [{"Nombre":"…","Calendario":"…","url":"https://padelfederacion.es/Paginas/Docs/…"},{…}]}
```
Espacio **solo** en `"Documentos": [`. Separador `,{`. Sin documentos: `{"result":"100","Documentos": []}`.

| Campo | Tipo | Cálculo |
|---|---|---|
| `Nombre` | texto | `RTRIM(Descripcion)`; NULL → `""` |
| `Calendario` | texto | `Calendario` **tal cual** (sin `RTRIM`; `"S"`/`"N"`; NULL → `""`) |
| `url` | texto | `"https://padelfederacion.es/Paginas/Docs/" & Archivo`: host **sin `www`**, **sin codificar** (espacios, `ñ`, `#` tal cual), `Archivo` sin `RTRIM`; NULL → termina en `Docs/` |

`Federacion` se selecciona y no se escribe. Sin arrastres entre filas.

### Ejemplo
Petición: `GET /API/Produccion/Documentos?Org_id=…&Secret_Key=…&federacion=7`
```json
{"result":"100","Documentos": [{"Nombre":"CALENDARIO TEMPORADA 2026","Calendario":"S","url":"https://padelfederacion.es/Paginas/Docs/Calendario 2026.pdf"},{"Nombre":"NORMATIVA DE COMPETICION","Calendario":"N","url":"https://padelfederacion.es/Paginas/Docs/normativa.pdf"}]}
```

### Bugs y riesgos
- ⚠️ **Inyección en contexto numérico** con `federacion`: `limpiar` A no la impide (p. ej. `0 OR 1 LIKE 1` devuelve los
  documentos de todas las federaciones). Además `limpiar` es de una sola pasada (`UNIUNIONON` → `UNION`,
  `SELSELECTECT` → `SELECT`) y no quita `--`, así que una `UNION SELECT` de 4 columnas que comente el `ORDER BY` podría
  leer otras tablas (p. ej. credenciales de `SFEP_Federaciones`) y devolverlas en `Nombre`/`url` (SUPUESTO, no probado;
  por POST no pasa el filtro de IIS). Requiere credenciales válidas de cualquier integrador.
- Cualquier integrador lee los documentos de cualquier federación (la federación no sale de las credenciales). Datos
  poco sensibles (documentos ya públicos), pero URLs predecibles.
- **JSON roto** con `"`, `\` o caracteres de control en `Descripcion` o `Archivo` (`Archivo` con ruta de cliente
  `C:\…` → escapes inválidos).
- Orden no determinista (`QuienMod`); ficheros sobrescritos entre federaciones al subir con el mismo nombre (gestión).
- 500 con `federacion` no numérica. Sin escrituras.

### Propuesta para la fachada Legacy
Igual que hoy (misma ruta por prefijo, mismos estados, mismo orden de comprobación, mismas claves, espacios y URL sin
`www` ni codificación, `Calendario` sin recortar, `limpiar` A sobre los tres parámetros). Diferencias deliberadas, en la
línea de las ya decididas en otros módulos: `federacion` no numérica (después de `limpiar`) → **400** (hoy 500 o
inyección); SQL parametrizado; textos siempre con JSON válido (escapar `"`, `\` y controles); orden `QuienMod DESC,
IdArchivo` como desempate estable (SUPUESTO: el más parecido al orden físico de SQL Server; confirmar en la comparación en
sombra).

---

## 5. Propuesta de endpoints nuevos (`GET /api/v1/contenidos/…`)

Criterios comunes: solo lectura, SQL parametrizado, `Site='FEP'` / `Portal='FEP'` / `Fed=0` según la tabla, camelCase,
fechas **ISO 8601** (`2026-11-30` o `2026-11-30T10:15:00` en hora de Madrid, SUPUESTO sin zona en BD), **URLs absolutas**
codificadas (`Media:BaseUrl` = `https://www.padelfederacion.es/`, como `MediaUrlBuilder` de `web-fep-002`; si el valor ya
es `http(s)://…`, tal cual), `` `` `` → `"` en titulares, textos recortados, HTML **saneado en servidor** con lista
blanca (o devuelto en `html` con la advertencia explícita, ver dudas), nunca `QuienMod`. Paginación `pagina`/`tamano`
(por defecto 20, máx. 100) con `total`. Enlaces internos antiguos (`noticia.asp?Idnoticia=…`, `Camp_Equipos.asp?…`)
convertidos a absolutos contra la web antigua mientras no se migren (`web-fep-002` usa `LEGACY_BASE`). 404 si un id no
existe o no es visible; 400 si un parámetro no es válido. Caché pública corta (como `ContenidoPublico` en `web-fep-002`).

| Endpoint | Parámetros | Campos | Origen ASP | `web-fep-002` hoy | Diferencias con la web ASP |
|---|---|---|---|---|---|
| `GET /contenidos/portada` | — | `noticiasDestacadas`, `eventos`, `destacados`, `interes`, `avisos`, `patrocinadores`, `fotosUltimas`, `menu`, `redesSociales` (convocatorias, desde Formación) | `index.asp` + includes | `GET /api/v1/portada` (mismo agregado) | Una llamada; nada de 500 con menos de 6 destacadas |
| `GET /contenidos/noticias/destacadas` | `limite` (6) | `id`, `titulo`, `resumen`, `fecha`, `imagen`, `imagenUrl`, `enlace`, `ventana`, `orden` | `index.asp` l. 5 | `GET /api/v1/noticias/destacadas`: `idNoticia`, `titulo`, `imagen`, `imagenUrl`, `enlace`, `ventana`, `orden` (sin fecha: el front ordena por id) | `TOP (@limite)`; se añade `fecha` (el front la necesita y hoy deduce la antigüedad por el id) |
| `GET /contenidos/noticias` | `anio` (por defecto el último con noticias **visibles de FEP**), `mes`, `etiqueta`, `seccion` (`general` = `Adaptado='N'` [defecto] / `adaptado` / `mujer-y-padel`), `pagina`, `tamano` | `total`, `elementos[]`: `id`, `titulo`, `resumen` (`DescriCorta`), `fecha`, `imagenUrl`, `enlace`, `externo` (`TipoNoticia=1`), `visitas`, `etiquetas[]` | `News.asp`, `MyP_Noticias.asp` | — (enlaza a `Noticias.asp` antigua) | Paginado; etiqueta por igualdad sobre la lista separada (no `LIKE`); año por defecto calculado bien; `MujerYPadel` solo de `Site='FEP'` |
| `GET /contenidos/noticias/anios`, `/noticias/etiquetas` | — | `[2026, 2025, …]`, `[{"etiqueta":"…"}]` | `News.asp` l. 8, 29 | — | Años solo de noticias visibles FEP |
| `GET /contenidos/noticias/{id}` | — | `id`, `titulo`, `resumen`, `cuerpoHtml`, `fecha`, `fechaModificacion`, `imagenUrl`, `imagenCuerpoUrl` (si `plantilla=1`), `etiquetas[]`, `adjuntos[]` (`titulo`, `url`, `tipo`), `relacionadas[]` (máx. 6: `id`, `titulo`, `fecha`, `imagenUrl`, `enlace`) | `Noticia.asp` | — | 404 si no es `Site='FEP'`, visible y no borrada (hoy redirige o 500); fecha = `Fecha` y aparte `FechaMod` (la web enseña `FechaMod`); relacionadas limitadas; sin contar visitas |
| `GET /contenidos/documentos` | `categoria` (obligatoria: `estatutos`, `memorias`, `normativas`, `reglamentos`, `tarifas-arbitraje`, `ayudas`, `mantenimiento`, `dopaje`) | `categoria`, `elementos[]`: `titulo`, `revision`, `url`, `tipo` (`icono`) | `Documentos_*.asp` | — | Siempre `site='FEP'` (hoy `mantenimiento`/`dopaje` sin filtro); mismo orden por categoría + desempate; `dopaje` devuelve lo que hoy no se pinta (ver dudas) |
| `GET /contenidos/circulares` | `anio`, `mes`, `q`, `pagina`, `tamano` | `id`, `referencia` (`Nombre`), `asunto` (`Contenido`), `fecha`, `url` (`refs/docs/<Linka>`) | `Documentos_Circulares.asp` | — | **URL real de cada circular** (hoy todas apuntan al mismo PDF); filtros en servidor |
| `GET /contenidos/multimedia/galerias` | `anio`, `tipo` (`fotos`/`videos`), `categoria` (`absoluto`/`menores`/`veteranos`), `pagina`, `tamano` | `id`, `titulo`, `fecha`, `tipo`, `categoria`, `portadaUrl`, `numElementos`, `visitas`, `urlExterna` (si `dir<>'#'`) | `Documentos_Multimedia.asp` | — | Sin inyección; años solo de `Fed=0` |
| `GET /contenidos/multimedia/galerias/{id}` | — | galería + `elementos[]`: fotos `url`, `subtitulo`, `orden`; vídeos `youtubeId`, `embedUrl`, `subtitulo` | `…_Fotos.asp`, `…_Video.asp`, `…_Previo.asp` | — (enlaza al «previo» antiguo) | 404 si no visible o `Fed<>0`; **no** suma visitas |
| `GET /contenidos/multimedia/fotos/ultimas` | `limite` (3) | `idGaleria`, `url`, `subtitulo`, `fechaEvento`, `fechaModificacion` | `PiePagina.inc` | `GET /api/v1/multimedia/fotos/ultimas`: `idGaleria`, `archivo`, `imagenUrl`, `subtitulo`, `fechaEvento`, `fechaModificacion` (sin filtrar `Visible`, como el ASP) | Propuesta: filtrar `Visible='S'` en galería y foto |
| `GET /contenidos/banners` | `tipo` (`interes`, `destacado`, `evento`) | `tipo`, `titulo`, `texto`, `imagenUrl`, `enlace`, `ventana`, `orden` | `Menus.inc` | `GET /api/v1/banners?tipo=` y `GET /api/v1/eventos/destacados` (mismos campos + `imagen`) | Igual; carpeta de los destacados pendiente (dudas) |
| `GET /contenidos/avisos` | — | `fecha`, `texto`, `enlace`, `ventana` | `Menus.inc` l. 3 | `GET /api/v1/avisos` | Igual |
| `GET /contenidos/patrocinadores` | `tipo` (`patrocinador`/`colaborador`, opcional) | `nombre`, `tipo`, `logoUrl`, `enlace`, `orden` | `Menus.inc` l. 19 | `GET /api/v1/patrocinadores`: `logo`, `logoUrl`, `enlace`, `orden` (sin nombre) | Se añade `nombre` (`Patrocinador`, útil para `alt`) y `tipo`; `enlace` sin el `https://https://` |
| `GET /contenidos/menu`, `GET /contenidos/redes-sociales` | — | árbol `id`, `texto`, `enlace`, `ventana`, `icono`, `orden`, `hijos[]` / `nombre`, `url`, `icono`, `orden` | `Menus.inc` l. 23, 27 | `GET /api/v1/menu`, `GET /api/v1/redes-sociales` | Una consulta para los dos niveles. **Duda**: el front nuevo tendrá su propio menú |
| `GET /contenidos/micrositios/{id}` | — | `id`, `titulo`, `actualizado` (`FechaUlt`), `opcionInicial`, `opciones[]` (`id`, `titulo`, `tipo`, `orden`) | `Microsite.asp` | `GET /api/v1/micrositios/{id}` (mismos campos) | 404 si no `Visible='S'` y `Borrado='N'`; excluir 25/26 (asamblea) |
| `GET /contenidos/micrositios/{id}/opciones/{idOpcion}` | — | `id`, `micrositioId`, `micrositio`, `titulo`, `subtitulo`, `tipo`, `html`, `archivos[]` (`titulo`, `url`, `tipo`) | `Microsite.asp` | `GET /api/v1/micrositios/{id}/opciones/{idOpcion}` (mismo; `html` crudo) | Archivos filtrados por micrositio; URL externa respetada; tipos no `normal` sin formulario |

Rutas: `web-fep-002` llama hoy **sin** el segmento `contenidos` (`/api/v1/noticias/destacadas`, `/api/v1/banners`…). O se
cambia el front (recomendado: un solo prefijo por módulo, como `competicion/` o `federacion/`) o se publican alias
temporales.

---

## 6. Lotes propuestos

1. **Fachada Legacy `Documentos` + portada** (valor alto, riesgo bajo): `/API/Produccion/Documentos` idéntica;
   `noticias/destacadas`, `banners`, `avisos`, `patrocinadores`, `multimedia/fotos/ultimas`, `menu`, `redes-sociales` y el
   agregado `portada`. Tablas pequeñas sin parámetros de usuario; `web-fep-002` ya las consume (solo cambia el prefijo).
   Requiere resolver antes las carpetas de imágenes de destacados y patrocinadores.
2. **Documentos y circulares**: `documentos?categoria=` y `circulares`. Sin HTML relevante; arregla el enlace roto de
   circulares. Riesgo bajo; pendiente decidir si Estatutos/Memorias van aquí o en Federación.
3. **Noticias**: listado, años, etiquetas, detalle con adjuntos y relacionadas. Valor alto (cierra la inyección SQL de
   `News.asp`) pero riesgo medio: saneado del HTML del cuerpo, `TipoNoticia`/enlaces antiguos, noticias de otros `Site`.
4. **Multimedia y micrositios**: galerías, detalle de galería (fotos y vídeos) y micrositios `NORMAL`. Cierra la
   inyección de `Documentos_Multimedia`/`Microsite` y la escritura de `…_Previo`; riesgo medio por las rutas de año y el
   formato de vídeo, y por el HTML de los posts.

---

## 7. Dudas abiertas

1. **Destacados**: la gestión sube a `refs\images\Banners\` pero `BarraLateral.inc` pinta `refs/images/<Imagen>`;
   `web-fep-002` copia la ruta de la web (`images`). ¿Existen las imágenes en las dos carpetas? Comprobar con 2–3 URLs.
2. **Patrocinadores**: la gestión sube el logo a `Paginas\images\` y la web lo pinta desde `refs/images/banners/`. ¿Copia
   manual? ¿Qué carpeta es la buena?
3. **Multimedia**: carpeta del año de **subida** (`year(now())`) frente al de **evento** (`year(FechaEvento)`) al pintar.
   ¿Se respeta siempre? ¿Usar `ArchivoGrande` para la vista ampliada?
4. **Vídeos**: ¿`Archivo` guarda la URL de *embed* completa o solo el código de YouTube (lo que pide la gestión)? Si es el
   código, hoy el iframe estaría roto (SUPUESTO que se guarda la URL).
5. **HTML**: ¿se sanea en servidor (lista blanca) el cuerpo de noticias, posts de micrositio, textos de eventos y
   avisos, o se entrega crudo como hace `web-fep-002`? (Recomendado: sanear.)
6. **Noticias de otros `Site`** (`CAN`, `GAL`) y **pádel adaptado** (`Adaptado='S'`; ¿qué página las lista?): ¿endpoints
   aparte o fuera?
7. **Dopaje**: hay documentos `Pagina='dopaje'` que hoy no se pintan (la página es texto fijo). ¿Se publican? ¿Y los de
   `mantenimiento`/`dopaje` de otras federaciones que hoy salen por no filtrar `site`?
8. **Categorías y módulos**: ¿Estatutos, Memorias y Ley de Transparencia van a Federación? ¿Tarifas de arbitraje a
   Competición/arbitraje?
9. **Circulares**: confirmar que la URL correcta es `refs/docs/<Linka>` (hoy todas apuntan a la 18-2026) y que la baja
   lógica no funciona (`,,` en el `UPDATE`).
10. **Columnas no confirmadas**: `Ocupa` y `Linka` de `SFEP_Web_Apartados_Archivos` (¿tamaño? ¿enlace externo alternativo?),
    `IdArchivo` de `SFEP_Federaciones_Archivos`, tipos de `Revision`, `Orden`, `Fecha` (SUPUESTO `datetime` sin zona).
11. **Legacy `Documentos`**: valores reales de `Calendario` (¿`S`/`N`/NULL?), si hay `Archivo` con rutas de cliente, y el
    orden real entre empates de `QuienMod` (comparación en sombra).
12. **Visitas**: la web no las suma en noticias (comentado) y sí en galerías (`…_Previo`). La API nueva no escribe: ¿se
    acepta que el contador de galerías se congele, o se necesita un endpoint aparte (fuera de este módulo de lectura)?
13. **Avisos y banners sin caducidad**: ¿añadir fechas de publicación en la BD o seguir con `Visible` manual?
14. **Micrositios** 25/26 (acceso de Asamblea con cookie) y tipos distintos de `NORMAL`/`RNK` (inscripciones): ¿se
    excluyen de `contenidos` (propuesta) y se tratan en Federación?
15. **Contenido fijo en HTML** (retransmisiones, banners comerciales de la portada, textos legales, mapa web): ¿se quedan
    en el front nuevo o pasan a BD gestionable?
16. **Menú y redes**: ¿el front nuevo usará `SFEP_Web_Menu` (rutas de la web antigua) o su propio menú?
