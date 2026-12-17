# Conexión de la web nueva con la API

Paso 13 de la ruta («Conectar la web»). Qué pide cada parte de la web nueva (`padelfederacion-web`) a FEP.Api, qué
está conectado, qué falta y qué no necesita API.

> Situación a 02/12/2026. La web nueva es la portada, los especiales de la Selección y una página interna de
> propuestas. Es un proyecto **ASP.NET Core (Razor Pages)** que pinta el HTML en el servidor con los datos de la API.
> Ya están conectadas las **noticias**, las **federaciones**, el **calendario FEP**, las **inscripciones abiertas** y los
> **eventos**; el resto de bloques sigue con los datos de la maqueta.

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
| Inscripciones abiertas (cuenta atrás) | `/competicion/torneos?federacion=0&temporada=…&inscripcion=abierta` → `finInscripcion` | 🔗 | El que cierra antes, primero; la etiqueta sale de `grupos`. «Inscribirme» va a la web antigua hasta `POST /me/inscripciones` (paso 17) 🔒 |
| Hero (4 diapositivas) | `/contenidos/noticias/destacadas` o `/contenidos/banners?tipo=destacados` | 🟡 | El antetítulo, el título en 3 líneas y la foto ≥ 2400 px no están en la BD: de momento, editorial en el front |
| Tarjetas sobre el hero | `/contenidos/noticias?limite=3` | 🟡 | Falta saber si una noticia es «vídeo» (puede salir de una etiqueta) |
| Ticker «Próximas citas» | `/competicion/calendario?federacion=0&anio=…` (año actual y siguiente) | 🔗 | Con `grupos`. Las pruebas sin grupo (Sub 23, Autonómico) no se pintan |
| Buscador «¿Qué estás buscando?» | `/contenidos/menu` | 🔗 | Funciona como filtro: sugiere páginas del menú de la BD (`SFEP_Web_Menu`) y destinos exactos de la portada (`#ranking-abs`, `#calendario-men`, `#eventos-sil`, `#noticias-Selección`, `#seleccion-vet`), que abren esa pestaña. Enter lleva al primer resultado; sin resultados, `busqueda.asp` de la web actual. El buscador guiado «Quiero ver…» solo compone enlaces y, por decisión del 02/12/2026, sigue llevando a la web actual hasta que existan las páginas nuevas (ranking, calendario, campeonatos, clubes); entonces se apunta a ellas |
| Reels de Instagram | — | — | Contenido de Instagram |
| Patrocinadores (principales, secundarios, homologados) | `/contenidos/patrocinadores` → `nivel` | 🔗 | Cada logo va a la franja de su `nivel` (columna nueva `Nivel` de `SFEP_Patrocinadores`: `docs/sql/patrocinadores-nivel.sql`, para sistemas; desplegable en la gestión ASP). Sin nivel, a «Patrocinadores». Mientras ninguno tenga nivel, la web sigue con las barras de la maqueta |
| Zona federado · Consultar tu licencia | `POST /licencias/consulta` y `POST /licencias/consulta/cambios` (licencia y clave personal en el cuerpo) | 🔗 | Página `consultar-licencia` de la web (15/12/2026). Datos, licencias, carné, sanciones, inscripciones e histórico; se cambian la clave, las comunicaciones y el club nacional. El club sigue el artículo 3.5.3.1 del Reglamento Técnico General: no se cambia si este año ya ha jugado o aportado puntos con un equipo en un campeonato de España, y solo una vez al año (elegir el primero no cuenta). Sin cookie, sin devolver la clave y con la cuenta oculta |
| Zona federado · Buscar licencia | `/licencias?tipo=jugador\|tecnico\|arbitro\|silla&federacion=&texto=&nacimiento=` | 🔗 | Página `buscar-licencia` de la web. Reglas de Licencias_Buscar (federación obligatoria en jugador y silla; texto o fecha). Solo número y nombre, como mucho 50, sin caché y con límite de 30/min (también en la web, por visitante) |
| Zona federado · Próximas pruebas | `/competicion/calendario?federacion=0&anio=…` | 🔗 | La misma llamada sirve para el ticker y el calendario por meses |
| Zona federado · Rankings (pestañas) | `/competicion/rankings/tipos?federacion=0` → `/competicion/rankings/0/{tipo}` | 🔗 | Página `rankings` de la web (10/12/2026). Los tipos traen `fechaActualizacion`, `jugadores`, `pruebas`, `pdfUrl` y `mejoresResultados`; cada puesto, `sube`, `jornadasPuesto` y `fotoUrl` (si la ficha tiene foto, también de menores: decisión de la FEP, 10/12/2026). Sin puestos calculados en la BD, se ordena por puntos |
| Zona federado · Buscar jugador en el ranking | `/competicion/rankings/0/{tipo}?texto=` o `?licencia=` (en cada ranking de `/tipos`) | 🔗 | Página `buscar-ranking` de la web: busca en todos los rankings de la FEP a la vez y enseña el puesto real en cada uno |
| Zona federado · Estadísticas de jugador | `/competicion/rankings/jugadores/{licencia}/estadisticas` + rankings e historial del jugador (`enPeriodo`) | 🔗 | Página `estadisticas` de la web (10/12/2026). Nuevo endpoint con la lógica de `Estadisticas.asp`, sin escribir en la BD y sin DNI ni fecha de nacimiento; además `torneosJugados`, `palmares`, `companeros` y `mejorPuesto` (histórico); la foto, si la ficha la tiene (también de menores) |
| **Tu federación** (selector) | `/federacion/federaciones` | 🔗 | Lista las federaciones de la API (sin la FEP). Falta la página a la que lleva: `…/{id}`, `/competicion/calendario?federacion={id}`, `/competicion/torneos?federacion={id}` |
| Eventos (carteles) | `/competicion/torneos?federacion=0&temporada=…&liga=false` y `liga=true` (año actual y siguiente) → `cartelUrl`, `grupos` | 🔗 | Todos los torneos de la FEP de la temporada: los próximos y los 4 últimos terminados. Sin cartel, el logo; sin grupo, solo en «Todos». Las ligas enlazan a `Camp_Equipos.asp` |
| Selección Española | `/contenidos/noticias?etiqueta=…` | 🟡 | Las noticias, sí; los logros (medallas) son editoriales |
| El camino al título · Qatar 2026 | — | — | Contenido editorial de un evento |
| Calendario FEP (por meses) | `/competicion/calendario?federacion=0&anio=…` | 🔗 | Los PDF del calendario vienen en `documentos` |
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
| Torneo · ficha | `/competicion/torneos/{id}` | ✅ Corregido el 500 de producción (04/12/2026, ver § 4) |
| Torneo · inscritos | `/competicion/torneos/{id}/inscritos` → `categorias[].parejas[].jugadores[]` (nombre, federación, puntos) | ✅ Nuevo (04/12/2026). Mismas listas que `Camp_Parejas_Inscritos`; sin DNI, teléfono, email ni nacimiento. `ranking` siempre `null` (la inscripción no guarda la posición) |
| Torneo · cuadros, horarios y resultados | `/competicion/torneos/{id}/cuadros` → `[].rondas[].partidos[]` | ✅ Nuevo (04/12/2026). Todos los cuadros visibles (categorías, géneros, niveles, previas, consolaciones y grupos); cada grupo de liguilla es un cuadro. `horario` con desfase de Madrid; `streamingUrl` siempre `null` (la BD solo guarda `streaming`) |

## 4. Qué falta en la API para la portada

Por orden de impacto. Todo es lectura pública, salvo la newsletter. Los campos y parámetros nuevos son cambios
compatibles en v1.

1. ~~**Web y bandera en el listado de federaciones**~~ (hecho, 01/12/2026). `FederacionDto` lleva `web` (con esquema)
   y `banderaUrl`, calculadas igual que en la ficha. La bandera es `refs/images/<id>.jpg` aunque el fichero no exista,
   como en `Datos_Federacion.asp`.
2. ~~**Grupo de competición en el calendario y en los torneos**~~ (hecho, 02/12/2026). Lista `grupos` (`absoluto`,
   `menores`, `veteranos`, `silla`; varios o ninguno) calculada en la API a partir del texto de la categoría
   (`GruposCompeticion`), con las 10 categorías reales. En los torneos sale de su prueba del calendario
   (`SFEP_Calendario.IdPrueba`): un torneo que no está en el calendario no tiene grupo. El listado de torneos lleva
   también `cartelUrl`. **Pendiente de decidir:** Sub 23 y Autonómico no están en ningún grupo.
3. ~~**Torneos con la inscripción abierta**~~ (hecho, 01/12/2026). Parámetro opcional `inscripcion=abierta` en
   `/competicion/torneos`: solo los de plazo abierto en hora de Madrid, el que cierra antes primero. Cualquier otro
   valor, 400. En torneos por equipos cuenta el plazo de preinscripción de equipos.
4. ~~**Buscador de licencias público**~~ (hecho, 02/12/2026): `/licencias`, con la política `BusquedaSensible` y sin
   datos personales. **Pendiente:** la API cuenta el límite por IP, y todas las búsquedas de la web le llegan desde la IP
   del servidor de la web; antes de publicar hay que subir ese límite para la web o leer `X-Forwarded-For` solo de ella.
5. **Búsqueda global** (`/busqueda?texto=`): noticias, documentos, clubes y torneos.
6. **Ranking:** ~~buscar jugador por nombre o licencia~~ (hecho, 02/12/2026: `texto` y `licencia` en la clasificación);
   ~~estadísticas de jugador~~ (hecho, 10/12/2026: `…/jugadores/{licencia}/estadisticas`).
7. **Newsletter:** el primer `POST` público.
8. *(Opcional)* Antetítulo e imagen grande en los banners de portada, si el hero se va a gestionar desde la BD.

**Ficha, inscritos y cuadros de un torneo (04/12/2026).** `/competicion/torneos/{id}` daba 500 en producción para
cualquier id: sus consultas ordenaban por una columna `Id` que el esquema de pruebas inventó y que la BD real no tiene
(`SFEP_Torneos_Jueces` usa `IdJuez`, `SFEP_Torneos_Adjuntos` `IdArchivo` y `SFEP_Torneos_Desglose` no tiene clave
simple). Corregido y con lectura tolerante (`TRY_CONVERT`, textos como `nvarchar`). Nuevos `…/{id}/inscritos` y
`…/{id}/cuadros` con la misma lectura. **Pendiente de revisar** con el esquema real: otras consultas de la fachada
Legacy usan también `Id` en tablas que no lo tienen (ver `docs/api-antigua/competicion-cuadros.md`).

## 5. Decisiones

| Decisión | Estado |
|---|---|
| Servidor de la web | **Tomada:** ASP.NET Core, que pinta en el servidor y hará de BFF en la zona privada |
| Pintado de noticias | **Tomada:** en el servidor (SEO y vista previa al compartir) |
| Hero de portada | Pendiente: editorial en el front por ahora; a la BD cuando haya gestión de contenidos |
| Especiales y Selección | Pendiente: front o micrositios (recomendado: micrositios, para que comunicación lo actualice sin tocar código) |
| Patrocinadores | **Tomada (02/12/2026):** todos son `Tipo` P; columna nueva `Nivel` (1 principal, 2 patrocinador, 3 homologado) con desplegable en la gestión |

## 6. Orden propuesto

1. ~~Conectar noticias y federaciones~~ (hecho).
2. ~~API: `web` y `banderaUrl`, filtro de inscripción abierta, `grupos` y `cartelUrl`; conectar el calendario, las
   inscripciones abiertas y los eventos~~ (hechos).
3. Páginas nuevas en la web: noticia, ranking, torneo y federación (con ellas se conectan las pestañas de rankings y el
   selector «Tu federación»).
4. API: buscador de licencias, búsqueda global y búsqueda en el ranking.
5. Paso 15: inicio de sesión con el servidor de la web como BFF, y zona federado (`/me`).
