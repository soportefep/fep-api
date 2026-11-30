# Migración en producción: de la API antigua a FEP.Api

Cómo se sustituye la API antigua en ASP (`/API/Produccion/<Operacion>`) por la nueva **sin un día de corte** y con
marcha atrás inmediata. Técnica *strangler fig*: el sistema nuevo va sustituyendo al antiguo operación a operación.

## Principio: una lógica, dos caras

Cada operación de la API antigua se analiza (`docs/api-antigua/`), se implementa **una vez** (reglas en
`FEP.Application`, SQL en `FEP.Infrastructure`) y se expone **dos veces** en FEP.Api:

| Cara | Rutas | Quién la usa |
|---|---|---|
| Nueva | `/api/v1/…`, `/api/v1/me/…`, `/api/v1/gestion/…`, `/api/partners/v1/…` | Web y app nuevas; integradores que ya migraron (OAuth) |
| **Fachada Legacy** (temporal) | `/API/Produccion/<Operacion>` | Integradores actuales, **sin cambiar nada**: mismas rutas, parámetros y respuestas |

## El desvío: el IIS actual decide qué atiende cada operación

```
Integrador ──► padelfederacion.es/API/Produccion/provincias
                        │
               IIS actual (una regla por operación en web.config)
                        │
        ┌───────────────┴────────────────┐
  operación YA migrada            operación NO migrada
        ▼                                ▼
  FEP.Api (api.padelfederacion.es)   provincias.asp (como hoy)
  /API/Produccion/provincias
        └──────────► MISMA base de datos FEP ◄──────────┘
```

- Para desviar una operación se cambia su regla de reescritura para que **reenvíe** la petición a FEP.Api (proxy
  inverso con ARR) en lugar de al `.asp`. **Marcha atrás: volver a la regla anterior**, en segundos y sin tocar código.
- **No hay migración de datos:** las dos APIs usan la misma BD. Por eso FEP.Api respeta exactamente las mismas reglas
  al escribir.

## Fases

| Fase | Qué se hace | Riesgo |
|---|---|---|
| 0 · Preparar | Corregir en la API antigua los fallos críticos (pago sin verificar, datos personales, cookie de gestión). Sistemas prepara el alojamiento de FEP.Api, `api.padelfederacion.es` con certificado, usuarios de BD con permisos mínimos y el proxy (ARR) en IIS | Ninguno para usuarios |
| 1 · Preproducción | FEP.Api en `api-pre` con copia **anonimizada** de la BD (equivale a la antigua `/api/desarrollo`) | Ninguno |
| 2 · Comparación en sombra | `tools/comparar-api.ps1` lanza las mismas peticiones a la API antigua y a la fachada y compara las respuestas. Solo se desvía lo que coincide | Ninguno (lectura) |
| 3 · FEP.Api en producción | Arranca sin tráfico antiguo; la usan la web y la app nuevas | Bajo |
| 4 · Desviar lecturas | Grupo a grupo (Territorios, Clubes, Rankings…), vigilando errores y tiempos; marcha atrás si algo falla | Bajo, reversible |
| 5 · Desviar escrituras | Licencias, inscripciones, actas… tras el login nuevo, probadas antes en preproducción | Medio: una a una |
| 6 · Integradores a la cara nueva | El registro de uso de la fachada dice quién llama a qué; se les da acceso a `/api/partners/v1`, documentación y plazo | Bajo |
| 7 · Apagado | Operación sin llamadas antiguas durante 30 días → se retira de la fachada. Al final se borran la fachada y `API\` del servidor | Ninguno |

La **web ASP** sigue el mismo modelo con sus páginas (redirecciones 301 a la web nueva a medida que se migran).

## Salvaguardas

- Reversible por operación (reglas de IIS).
- Comparación automática antigua frente a nueva antes de desviar.
- Tests que fijan la forma exacta de cada respuesta antigua.
- Registro de uso de la fachada por federación.
- Misma BD: sin migración de datos ni ventanas de corte.
- Escrituras al final, con login nuevo y pruebas en preproducción.

## Pendiente de sistemas

1. ¿El IIS actual tiene o puede tener **ARR** (proxy inverso)?
2. Alojamiento de FEP.Api (IIS u Azure) y `api.padelfederacion.es` / `api-pre` con certificado.
3. Usuarios de BD con permisos mínimos para FEP.Api.
4. Copia anonimizada de la BD para preproducción.
5. Ventana para los arreglos de seguridad urgentes de la API antigua. Además de los ya conocidos (pago sin verificar,
   cookie de gestión): `Resultados.asp`, `HorariosAct.asp` y `WPT.asp` se pueden llamar directamente aunque no tengan
   regla y escriben en la BD con inyección SQL (bloquearlos en IIS); `Listado_Insc` publica DNI, teléfono, email y
   fecha de nacimiento de los inscritos, y `RankingFinal` el DNI de todo el ranking (ver `docs/api-antigua/`).
   En ligas: `Ligas_DatosEquipo` publica la clave (contraseña) de cualquier equipo; `Ligas_ControlAcceso` deja entrar
   en cualquier equipo con inyección SQL; `gestion/Liga_Acta_Pdf.asp` parece accesible sin sesión, con inyección SQL y
   escritura de PDF en disco; `Ligas_Calendario` concatena la jornada sin limpiar en el SQL (inyección para cualquier
   integrador; la fachada no la reproduce) (ver `docs/api-antigua/ligas.md`).
   En licencias: `Ficha.asp` lleva escritas las credenciales de Sunpad (rotarlas) y escribe en `SFEP_Licencia` al
   consultar; `Datos_Ficha` publica la cuenta bancaria, el DNI y datos de salud de cualquier licencia; `Jugadores` tiene
   inyección SQL libre en el cuerpo JSON y vuelca datos personales en masa; `usuarioRegistrado` es un oráculo DNI + fecha
   de nacimiento (ver `docs/api-antigua/licencias.md`).
   En la web pública: inyección SQL sin autenticar en `News.asp`, `Documentos_Multimedia.asp` y `Microsite.asp`;
   `Documentos_Multimedia_Previo.asp` escribe en cada visita; XSS reflejado en `Microsite.asp` (ver
   `docs/web-antigua/contenidos.md`).
   En Federación: inyección SQL sin autenticar en `Datos_Federacion.asp`; el acceso de la Asamblea solo mira que la
   cookie `ControlAsambleaSFEP` no esté vacía (sin firmar) y las claves de las federaciones están escritas en el código;
   `Contacto.asp` sin antispam y con copia oculta a una cuenta personal externa (ver `docs/web-antigua/federacion.md`).
   En Competición: inyección SQL sin autenticar en los cuadros (`Cuadro*`), `Torneos_Previo`, `Camp_Clasificatorio`,
   `Camp_Equipos_Inscritos_Excell` y `Camp_Equipos_Integrantes` (que además hace un UPDATE en cada visita);
   `Sortear_Inscritos.asp` cambia el sorteo sin login; `Camp_Equipos_Resumen` publica teléfonos y emails (ver
   `docs/web-antigua/competicion.md`).
