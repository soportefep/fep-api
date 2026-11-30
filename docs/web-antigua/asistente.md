# Asistente FEPi (chat de la web)

> **Estado (30/11/2026)**: hecho el chat con documentos y rankings.
>
> | Pieza | Estado |
> |---|---|
> | `POST /api/v1/asistente/chat` | ✅ Mismo contrato que web-fep-002 (la burbuja de chat funciona sin cambios) |
> | Herramientas `buscar_documentos`, `listar_documentos` | ✅ Corpus copiado de web-fep-002 (sin DNI) |
> | Herramientas `listar_rankings`, `consultar_ranking` (primeros puestos y puesto de una licencia) | ✅ Con los casos de uso de Rankings de esta API |
> | Búsqueda de jugadores por nombre y estadísticas de jugador | Pendiente (otro lote: hace falta una consulta nueva) |
> | Normativa de cálculo de los rankings (`Contenidos/rankings/*.json` de web-fep-002) | Pendiente: entra en el corpus cuando se migre ese contenido |
>
> **Decisiones (30/11/2026)**: documentos + rankings con lo que ya hay; corpus y script copiados y versionados en el
> repo; contrato igual que web-fep-002.

No existía en el ASP: es nuevo de web-fep-002, que es el origen de esta migración.

## 1. Contrato

`POST /api/v1/asistente/chat`, sin estado: el navegador envía cada vez los últimos mensajes (como mucho 20,
alternando `usuario` y `asistente` y terminando en `usuario`) y el idioma de la interfaz (`es` o `en`).

| Respuesta | Cuándo |
|---|---|
| 200 `{texto, fuentes[], derivar, urlContacto}` | Respuesta en Markdown sencillo; `derivar` = el chat ofrece el formulario de contacto |
| 400 | Conversación vacía, demasiado larga, roles que no alternan, texto vacío o de más de 1.500 caracteres, idioma no válido |
| 429 (`Retry-After`, `urlContacto`) | Más de `Asistente:PreguntasPorMinuto` (6) o `PreguntasPorHora` (60) por IP |
| 503 (`urlContacto`) | Sin clave de Anthropic, presupuesto diario agotado o API de Anthropic caída |

Nunca se cachea (`no-store`).

## 2. Cómo responde

- Modelo `claude-opus-5-5` con esfuerzo `low` (respuestas de chat rápidas), respaldo en el servidor ante rechazos del
  filtro de seguridad (`fallbacks: "default"`) y bucle de herramientas propio (máximo 6 vueltas).
- Instrucciones fijas + catálogo de documentos + herramientas forman un prefijo estable que se cachea; la fecha y el
  idioma van detrás.
- Solo responde con lo que devuelven sus herramientas; cita documento y página; si no lo encuentra o es un trámite
  personal, lo dice y termina con la marca `[[DERIVAR]]` (la API la quita y pone `derivar: true`).
- Presupuesto diario de tokens (`Asistente:TokensDiarios`, 20 millones) como red de seguridad; en memoria, por
  instancia.

## 3. Herramientas

| Herramienta | Qué hace |
|---|---|
| `buscar_documentos` | BM25 en memoria sobre ≈1.400 fragmentos de reglamentos, circulares, estatutos, manual de pistas y memorias (las históricas pesan menos) |
| `listar_documentos` | Catálogo (título, categoría, año, vigente) |
| `listar_rankings` | Rankings publicados de una federación (0 = FEP): tipo, nombre, modalidad, género, categoría |
| `consultar_ranking` | Primeros puestos de un ranking (hasta 50) o, con licencia, su puesto y sus 8 torneos más recientes (cuáles suman). Nunca el DNI |

## 4. Corpus

`src/FEP.Api/Contenidos/asistente/documentos.json` (catálogo, editable a mano: título, descripción, año, vigente, url)
y `corpus.json` (fragmentos), copiados de web-fep-002 el 30/11/2026. Se regeneran con:

```powershell
powershell -NoProfile -File tools\generar-corpus-asistente.ps1 -Origen <carpeta de los PDF>
```

**Diferencia con web-fep-002**: el texto de los PDF traía DNI en los sellos de firma digital (dos personas firmantes).
Al copiar se sustituyeron por `[DNI]` y el script lo hace siempre; una prueba comprueba que no queda ninguno. El
corpus de web-fep-002 sigue teniéndolos.

## 5. Configuración

Sección `Asistente` (todas opcionales): `Modelo`, `Esfuerzo`, `MaxTokens`, `IteracionesMaximas`, `PreguntasPorMinuto`,
`PreguntasPorHora`, `TokensDiarios`, `UrlContacto`, `CarpetaCorpus`. La clave **nunca** en `appsettings`:

```powershell
dotnet user-secrets --project src/FEP.Api set "Asistente:ApiKey" "<clave>"
```

En servidor, la variable de entorno `Asistente__ApiKey` (o `ANTHROPIC_API_KEY`). Sin clave, el chat responde 503 con
el formulario de contacto.
