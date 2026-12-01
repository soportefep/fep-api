# Conexión de la web nueva con la API

Paso 13 de la ruta («Conectar la web»). Qué pide cada parte de la web nueva (`padelfederacion-web`) a FEP.Api, qué
está conectado, qué falta y qué no necesita API.

> Situación a 01/12/2026. La web nueva es la portada, los especiales de la Selección y una página interna de
> propuestas. Es un proyecto **ASP.NET Core (Razor Pages)** que pinta el HTML en el servidor con los datos de la API.
> Ya están conectadas las **noticias** y las **federaciones**; el resto de bloques sigue con los datos de la maqueta.

## 1. Cómo se conecta

```
Navegador ──► padelfederacion.es (FEP.Web, ASP.NET Core) ──► api.padelfederacion.es/api/v1 ──► SQL Server (BD FEP)
              pinta el HTML en el servidor                   (llamada servidor a servidor)
              cookie de sesión HttpOnly (paso 15)             /api/v1/me con el token del usuario (paso 15+)
```

| Capa | Tecnología |
|---|---|
| Frontend | ASP.NET Core (Razor Pages) |
| Backend | C# |
| API | FEP.Api (ASP.NET Core Web API) |
| Base de datos | SQL Server (la actual), solo a través de la API |

- **El servidor de la web llama a la API; el navegador no.** No hace falta CORS para la web y la dirección de la API
  no se expone. La configuración está en `FepApi:UrlBase` de la web (`http://localhost:5125/` en desarrollo).
- **Zona privada (pasos 15–17):** el servidor de la web hace de BFF, tal como describe el documento v0.4. Inicia
  sesión con OIDC, guarda los tokens y reenvía las llamadas a `/api/v1/me`. El navegador solo tiene una cookie
  `HttpOnly; Secure; SameSite=Strict`.
- **Caché y respaldo** (`Portada/ContenidoPortada.cs` de la web):
  - Cada respuesta de la API se guarda 5 minutos.
  - Si la API falla, da error o tarda más de 3 segundos, la página sale con los datos de la maqueta y queda un aviso
    en el log. No se reintenta hasta pasados 30 segundos.
- **Contrato:** la web declara solo los campos que pinta (`Api/ContratoApi.cs`) e ignora los demás, así que un campo
  nuevo en la API no la rompe. Un cambio incompatible iría a `/api/v2`, como en el resto de clientes.
- La web no recalcula reglas (plazos, categorías): si necesita un dato, lo pide a la API.
- Mientras una página no exista en la web nueva, el enlace sigue yendo a la web antigua.

## 2. Portada, bloque a bloque

Estado:
- 🔗 conectado
- ✅ el endpoint existe y basta
- 🟡 existe, pero falta un campo o un filtro
- ❌ falta el endpoint
- 🔒 necesita inicio de sesión (paso 15+)
- — no necesita API

Rutas sin el prefijo `/api/v1`.

| Bloque de la web | Endpoint | Estado | Notas |
|---|---|---|---|
| **Franja de federaciones** (arriba) | `/federacion/federaciones` (con `web` y `banderaUrl`) | 🔗 | Una sola llamada. Sin web, enlaza a la ficha de la web antigua |
| Megamenú y menú móvil | — (`/contenidos/menu` es el de la web antigua) | — | Tiene diseño propio: se queda en el HTML |
| Inscripciones abiertas (cuenta atrás) | `/competicion/torneos?federacion=0&temporada=…&inscripcion=abierta` → `finInscripcion` | 🟡 | El filtro ya existe (el que cierra antes, primero). Falta el grupo (absoluto, menores, veteranos, silla) para la etiqueta. «Inscribirme» va a la web antigua hasta `POST /me/inscripciones` (paso 17) 🔒 |
| Hero (4 diapositivas) | `/contenidos/noticias/destacadas` o `/contenidos/banners?tipo=destacados` | 🟡 | El antetítulo, el título en 3 líneas y la foto ≥ 2400 px no están en la BD: de momento, editorial en el front |
| Tarjetas sobre el hero | `/contenidos/noticias?limite=3` | 🟡 | Falta saber si una noticia es «vídeo» (puede salir de una etiqueta) |
| Ticker «Próximas citas» | `/competicion/calendario?federacion=0&anio=…` (año actual y siguiente) | 🟡 | Falta el grupo de cada prueba (apartado 4) |
| Buscador «¿Qué estás buscando?» | ❌ `/busqueda?texto=` | ❌ | El buscador guiado «Quiero ver…» solo compone enlaces |
| Reels de Instagram | — | — | Contenido de Instagram |
| Patrocinadores (principales, secundarios, homologados) | `/contenidos/patrocinadores` | 🟡 | La web pinta tres niveles recortando las barras oficiales; la API da logos sueltos con `tipo` `P`/`C`. Hay que ver con datos reales cómo se corresponden antes de conectarlo |
| Zona federado · Tu licencia | `/me/licencia` | 🔒 | Hasta el inicio de sesión, enlaces a la web antigua |
| Zona federado · Buscar licencia | ❌ `/licencias?texto=` | ❌ | Existe en la fachada (`Jugadores`), no en la cara nueva. Búsqueda sensible: límite de 30/min y sin datos personales |
| Zona federado · Próximas pruebas | `/competicion/calendario?federacion=0&anio=…` | 🟡 | La misma llamada sirve para el ticker y el calendario por meses |
| Zona federado · Rankings (pestañas) | `/competicion/rankings/tipos?federacion=0` → `/competicion/rankings/0/{tipo}` | ✅ | Hoy las pestañas solo enlazan a la web antigua. Se conecta cuando exista la página de ranking en la web nueva |
| Zona federado · Buscar jugador en el ranking | ❌ búsqueda por nombre | ❌ | Pendiente (lote del asistente) |
| Zona federado · Estadísticas de jugador | ❌ | ❌ | Pendiente en Rankings |
| **Tu federación** (selector) | `/federacion/federaciones` | 🔗 | Lista las federaciones de la API (sin la FEP). Falta la página a la que lleva: `…/{id}`, `/competicion/calendario?federacion={id}`, `/competicion/torneos?federacion={id}` |
| Eventos (carteles) | `/contenidos/banners?tipo=eventos` | 🟡 | La categoría del evento (chips) no está en el banner. Alternativa: `/competicion/torneos/{id}` → `cartelUrl` |
| Selección Española | `/contenidos/noticias?etiqueta=…` | 🟡 | Las noticias, sí; los logros (medallas) son editoriales |
| El camino al título · Qatar 2026 | — | — | Contenido editorial de un evento |
| Calendario FEP (por meses) | `/competicion/calendario?federacion=0&anio=…` + `/competicion/calendario/categorias` | 🟡 | Los PDF del calendario vienen en `documentos` |
| Formación (promo y accesos) | `/formacion/convocatorias` (opcional: «N cursos abiertos») | ✅ | Los accesos son enlaces fijos |
| **Noticias** (mosaico, pestañas, titulares, vídeo) | `/contenidos/noticias?pagina=1&limite=24` | 🔗 | La pestaña (Selección, Absoluto, Menores, Veteranos, FEP) sale de `etiquetas`; «vídeo», de una etiqueta «vídeo». El enlace es `enlace` (la noticia en la web antigua o una externa). Falta la página de noticia en la web nueva (`/contenidos/noticias/{id}`) |
| Licencia en tu móvil (carné con QR) | — | — | Publicidad de la app |
| Pie · Newsletter | ❌ `POST /comunicaciones/suscripciones` | ❌ | Escritura pública: la web la enviará desde su servidor, con límite por IP y doble confirmación por correo |
| Pie · Redes sociales y avisos | `/contenidos/redes-sociales` · `/contenidos/avisos` | ✅ | La web aún no tiene un sitio para los avisos |

**Marco común en una llamada:** `/contenidos/portada` devuelve a la vez las noticias destacadas, los banners, los
avisos, los patrocinadores, las últimas fotos, el menú y las redes. Conviene usarla cuando se conecten esos bloques.

## 3. Otras páginas

| Página | Endpoint | Estado |
|---|---|---|
| Especiales de la Selección (`/especiales.html`) | `/contenidos/noticias?etiqueta=…`; vídeos con `/contenidos/multimedia/galerias?tipo=video` | 🟡 Usa el marco común (federaciones 🔗); los datos de cada especial son editoriales: front o micrositio (`/contenidos/micrositios/{id}`) |
| `propuestas.html` | — | Página interna: no necesita API |
| Futuras: noticia, ranking, torneo, club, federación, galería, documentos, circulares | Ya existen en la API (`docs/api/openapi.json`) | ✅ Falta crearlas en la web |

## 4. Qué falta en la API para la portada

Por orden de impacto. Todo es lectura pública, salvo la newsletter. Los campos y parámetros nuevos son cambios
compatibles en v1.

1. ~~**Web y bandera en el listado de federaciones**~~ (hecho, 01/12/2026). `FederacionDto` lleva `web` (con esquema)
   y `banderaUrl`, calculadas igual que en la ficha. La bandera es `refs/images/<id>.jpg` aunque el fichero no exista,
   como en `Datos_Federacion.asp`.
2. **Grupo de competición en el calendario y en los torneos.** La web agrupa en absoluto, menores, veteranos y silla.
   La API da `idCategoria`/`categoria` con los textos de la BD. Añadir un campo `grupo` (`absoluto`, `menores`,
   `veteranos`, `silla`) calculado en la API, para que la web y la app no repitan la tabla de equivalencias.
   **Bloqueado:** hace falta el contenido real de `SFEP_Calendario_Categorias` (`Idcategoria`, `Categoria`,
   `TextoCategoria`). En el repositorio solo hay datos inventados y la correspondencia no se debe adivinar.
3. ~~**Torneos con la inscripción abierta**~~ (hecho, 01/12/2026). Parámetro opcional `inscripcion=abierta` en
   `/competicion/torneos`: solo los de plazo abierto en hora de Madrid, el que cierra antes primero. Cualquier otro
   valor, 400. En torneos por equipos cuenta el plazo de preinscripción de equipos.
4. **Buscador de licencias público** (`/licencias?texto=`), con la política `BusquedaSensible` y sin datos personales.
5. **Búsqueda global** (`/busqueda?texto=`): noticias, documentos, clubes y torneos.
6. **Ranking:** buscar jugador por nombre y estadísticas de jugador.
7. **Newsletter:** el primer `POST` público.
8. *(Opcional)* Antetítulo e imagen grande en los banners de portada, si el hero se va a gestionar desde la BD.

## 5. Decisiones

| Decisión | Estado |
|---|---|
| Servidor de la web | **Tomada:** ASP.NET Core, que pinta en el servidor y hará de BFF en la zona privada |
| Pintado de noticias | **Tomada:** en el servidor (SEO y vista previa al compartir) |
| Hero de portada | Pendiente: editorial en el front por ahora; a la BD cuando haya gestión de contenidos |
| Especiales y Selección | Pendiente: front o micrositios (recomendado: micrositios, para que comunicación lo actualice sin tocar código) |
| Patrocinadores | Pendiente: cómo corresponden los tipos de la BD a los tres niveles de la web |

## 6. Orden propuesto

1. ~~Conectar noticias y federaciones~~ (hecho).
2. API: ~~`web` y `banderaUrl` en el listado de federaciones~~ y ~~filtro de inscripción abierta~~ (hechos); campo
   `grupo`, cuando estén las categorías reales. Después, conectar el calendario (ticker, próximas pruebas y por meses),
   las inscripciones abiertas y los eventos.
3. Páginas nuevas en la web: noticia, ranking, torneo y federación (con ellas se conectan las pestañas de rankings y el
   selector «Tu federación»).
4. API: buscador de licencias, búsqueda global y búsqueda en el ranking.
5. Paso 15: inicio de sesión con el servidor de la web como BFF, y zona federado (`/me`).
