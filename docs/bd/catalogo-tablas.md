# Catálogo de tablas de la BD FEP (según el SQL de la web actual)

Generado con `tools/inventariar-bd.ps1` el 27/11/2026 a partir de 2076 ficheros .asp/.inc (solo lectura; sin ficheros de conexión, sin datos). Es una aproximación: el SQL está concatenado en VBScript, así que puede faltar alguna columna o tabla. Sirve para saber qué tablas necesita cada módulo; no sustituye al esquema real.

- Tablas con prefijo conocido (`SFEP_`, `API_`, `FGP_`, `fepapp_`…) o vistas `*UltimoAno`: **270**
- De ellas, usadas por los endpoints ya migrados en web-fep-002: **50**
- Escritas desde la web pública (no gestión): **46**
- Otros nombres tras FROM/JOIN, sin prefijo conocido (revisar: pueden ser tablas, vistas o ruido): **40**

Detalle completo (columnas y ficheros de ejemplo) en `catalogo-tablas.csv`.

## Tablas

| Tabla | API nueva | Ficheros que leen | Ficheros que escriben | Zonas que escriben | Operaciones | Columnas vistas |
|---|---|---:|---:|---|---|---:|
| `SFEP_Torneos` | sí | 920 | 43 | gestion | INSERT,SELECT,UPDATE | 189 |
| `SFEP_Federaciones` | sí | 709 | 45 | api,gestion,publica | INSERT,SELECT,UPDATE | 60 |
| `SFEP_Fichas` | sí | 542 | 78 | api,gestion,include,publica | DELETE,INSERT,SELECT,UPDATE | 92 |
| `SFEP_Torneos_Cuadros` | sí | 433 | 132 | gestion,include,publica | DELETE,INSERT,SELECT,UPDATE | 20 |
| `SFEP_Usuarios` |  | 467 | 3 | gestion | DELETE,INSERT,SELECT,UPDATE | 15 |
| `SFEP_Torneos_Desglose` | sí | 415 | 43 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 279 |
| `SFEP_Web_Menu` | sí | 366 | 0 |  | SELECT | 7 |
| `SFEP_Noticias` | sí | 352 | 8 | gestion,publica,refs | INSERT,SELECT,UPDATE | 36 |
| `SFEP_Torneos_Resultados` | sí | 317 | 38 | api,gestion,include,publica | DELETE,INSERT,SELECT,UPDATE | 51 |
| `SFEP_Torneos_Horarios` | sí | 308 | 45 | api,gestion,include | DELETE,INSERT,SELECT,UPDATE | 35 |
| `SFEP_Torneos_Jugadores` | sí | 313 | 40 | gestion,include,publica | DELETE,INSERT,SELECT,UPDATE | 21 |
| `SFEP_Licencia` | sí | 269 | 77 | api,gestion,include,publica,refs | DELETE,INSERT,SELECT,UPDATE | 62 |
| `SFEP_Clubes` | sí | 311 | 10 | api,gestion,publica,refs | INSERT,SELECT,UPDATE | 61 |
| `SFEP_Inscripciones_Equipos` | sí | 177 | 62 | api,gestion,include,publica | INSERT,SELECT,UPDATE | 81 |
| `SFEP_Inscripciones` | sí | 178 | 58 | api,gestion,include,publica | DELETE,INSERT,SELECT,UPDATE | 82 |
| `SFEP_Usuarios_Permisos` |  | 227 | 4 | gestion | DELETE,INSERT,SELECT,UPDATE | 3 |
| `SFEP_Provincias` | sí | 144 | 0 |  | SELECT | 4 |
| `SFEP_Torneos_Liguilla` | sí | 87 | 48 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 19 |
| `SFEP_RankingFinal` | sí | 105 | 22 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 20 |
| `SFEP_Torneos_Equipos` | sí | 111 | 16 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 12 |
| `SFEP_Inscripciones_Equipos_Jugadores` |  | 91 | 31 | api,gestion,publica | DELETE,INSERT,SELECT,UPDATE | 37 |
| `SFEP_Comunidades` | sí | 119 | 0 |  | SELECT | 3 |
| `SFEP_Torneos_Ligas` |  | 107 | 7 | gestion | INSERT,SELECT,UPDATE | 67 |
| `SFEP_Ranking_Tipos` | sí | 90 | 5 | gestion | DELETE,INSERT,SELECT,UPDATE | 32 |
| `SFEP_TorneosEquipos_Acesso` |  | 60 | 25 | gestion,publica | INSERT,SELECT,UPDATE | 30 |
| `SFEP_RankingTorneos` | sí | 51 | 28 | gestion,include,publica | DELETE,INSERT,SELECT,UPDATE | 23 |
| `SFEP_Torneos_Rankings` |  | 67 | 12 | gestion | DELETE,INSERT,SELECT,UPDATE | 10 |
| `SFEP_Calendario` | sí | 69 | 4 | gestion | DELETE,INSERT,SELECT,UPDATE | 20 |
| `SFEP_CategoriasMenores` | sí | 71 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 4 |
| `SFEP_Torneos_ResultadosEquipos` | sí | 48 | 23 | api,gestion,publica | DELETE,INSERT,SELECT,UPDATE | 45 |
| `SFEP_Torneos_SorteoAuxiliar` |  | 48 | 16 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 26 |
| `SFEP_AuxLetras` |  | 27 | 28 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 12 |
| `SFEP_Formacion_Calendario` | sí | 52 | 2 | gestion | INSERT,SELECT,UPDATE | 23 |
| `SFEP_Web_Apartados_Archivos` |  | 53 | 1 | gestion | DELETE,INSERT,SELECT,UPDATE | 7 |
| `SFEP_AuxSorteo` |  | 25 | 25 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 24 |
| `SFEP_Torneos_Arbitraje` | sí | 32 | 13 | gestion,publica | INSERT,SELECT,UPDATE | 44 |
| `SFEP_Traspaso` |  | 21 | 21 | gestion | DELETE,INSERT,SELECT,UPDATE | 22 |
| `SFEP_Sanciones` |  | 35 | 6 | gestion | DELETE,INSERT,SELECT,UPDATE | 15 |
| `SFEP_Mailing` |  | 22 | 17 | gestion | INSERT,SELECT,UPDATE | 15 |
| `SFEP_Clubes_Licencia` | sí | 29 | 8 | gestion | INSERT,SELECT,UPDATE | 17 |
| `SFEP_Mailing_Emails` |  | 21 | 16 | api,gestion | INSERT,SELECT,UPDATE | 6 |
| `JugadorUltimoAno` | sí | 35 | 0 |  | SELECT | 1 |
| `SFEP_Censo_Acceso` |  | 0 | 35 | publica | INSERT | 4 |
| `SFEP_HistorialCambios` |  | 4 | 31 | api,gestion,publica,refs | DELETE,INSERT,SELECT | 6 |
| `SFEP_TarifasLicencia` |  | 33 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 16 |
| `SFEP_Paises` |  | 33 | 1 | gestion | SELECT,UPDATE | 4 |
| `SFEP_Torneos_Cuadros_Nombres` | sí | 25 | 8 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 16 |
| `SFEP_Calendario_Categorias` | sí | 30 | 0 |  | SELECT | 2 |
| `SFEP_Microsites` | sí | 24 | 6 | gestion | INSERT,SELECT,UPDATE | 9 |
| `SFEP_AuxEquipos` |  | 14 | 14 | gestion,publica,refs | DELETE,INSERT,SELECT,UPDATE | 15 |
| `SFEP_Torneos_Actas` |  | 22 | 6 | gestion | DELETE,INSERT,SELECT,UPDATE | 147 |
| `SFEP_Usuarios_Niveles` |  | 28 | 0 |  | SELECT | 4 |
| `SFEP_Remesas_Lineas` |  | 17 | 8 | gestion | DELETE,INSERT,SELECT,UPDATE | 20 |
| `SFEP_Torneos_Adjuntos` | sí | 20 | 4 | gestion | DELETE,INSERT,SELECT | 5 |
| `SFEP_Visitas` |  | 1 | 22 | gestion,publica | DELETE,INSERT,SELECT | 7 |
| `SFEP_AUXSortear` |  | 11 | 11 | gestion,include | DELETE,INSERT,SELECT | 4 |
| `SFEP_Eventos_Checklist` |  | 12 | 10 | gestion | DELETE,INSERT,SELECT,UPDATE | 19 |
| `SFEP_Formacion_Inscripciones` |  | 15 | 7 | gestion,publica | INSERT,SELECT,UPDATE | 38 |
| `SFEP_Remesas_Cab` |  | 16 | 6 | gestion | DELETE,INSERT,SELECT,UPDATE | 15 |
| `SFEP_Torneos_ResumenMenores` |  | 14 | 8 | gestion | DELETE,INSERT,SELECT,UPDATE | 18 |
| `SFEP_Galeria_Multimedia` | sí | 16 | 5 | gestion,publica | INSERT,SELECT,UPDATE | 14 |
| `SFEP_Licitaciones` |  | 13 | 8 | gestion,publica | INSERT,SELECT,UPDATE | 35 |
| `SFEP_Actividades_Calendario` |  | 15 | 5 | gestion | INSERT,SELECT,UPDATE | 21 |
| `SFEP_Fichas_Adjuntos` |  | 8 | 12 | api,gestion,publica | INSERT,SELECT,UPDATE | 7 |
| `SFEP_Torneos_Actas_Incidentes` |  | 17 | 3 | gestion | INSERT,SELECT,UPDATE | 9 |
| `SFEP_Torneos_OrdenCuadros` |  | 20 | 0 |  | SELECT | 1 |
| `SFEP_Calendario_Archivo` | sí | 17 | 2 | gestion | SELECT,UPDATE | 16 |
| `SFEP_Torneos_Equipos_Participantes` |  | 17 | 2 | gestion | DELETE,INSERT,SELECT | 4 |
| `SFEP_Torneos_Jueces` |  | 13 | 6 | gestion,publica | INSERT,SELECT,UPDATE | 10 |
| `SFEP_Torneos_PagosNavarra` |  | 10 | 9 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 20 |
| `SFEP_AuxBusquedas` |  | 10 | 8 | gestion | DELETE,INSERT,SELECT,UPDATE | 78 |
| `SFEP_Banners` | sí | 12 | 6 | gestion | DELETE,INSERT,SELECT,UPDATE | 13 |
| `SFEP_Calendario_Arbitros` |  | 10 | 7 | api,gestion,publica | INSERT,SELECT,UPDATE | 19 |
| `SFEP_Clubes_HistorialCambios` |  | 4 | 13 | gestion | INSERT,SELECT | 8 |
| `SFEP_Mailing_CuentasEmail` |  | 15 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 13 |
| `SFEP_Patrocinadores` | sí | 12 | 5 | gestion | INSERT,SELECT,UPDATE | 13 |
| `SFEP_TiposSanciones` |  | 15 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 3 |
| `SFEP_Aux_Acreditaciones` |  | 8 | 8 | gestion | INSERT,SELECT,UPDATE | 6 |
| `SFEP_Formacion_Examenes` |  | 10 | 6 | gestion | INSERT,SELECT,UPDATE | 10 |
| `SFEP_Ranking_Puntuacion` |  | 12 | 4 | gestion | DELETE,INSERT,SELECT,UPDATE | 16 |
| `fepapp_ficha` |  | 14 | 1 | gestion | SELECT,UPDATE | 5 |
| `SFEP_Eventos` |  | 13 | 2 | gestion | INSERT,SELECT,UPDATE | 8 |
| `SFEP_Galeria_Multimedia_Archivos` | sí | 10 | 5 | gestion | DELETE,INSERT,SELECT,UPDATE | 12 |
| `SFEP_Inscripciones_Equipos_Accesos` |  | 3 | 12 | publica | INSERT,SELECT,UPDATE | 5 |
| `SFEP_Microsites_Menus` | sí | 13 | 2 | gestion | INSERT,SELECT,UPDATE | 10 |
| `SFEP_Microsites_Posts` | sí | 11 | 4 | gestion | INSERT,SELECT,UPDATE | 11 |
| `SFEP_Noticias_Hastag` |  | 11 | 4 | gestion | DELETE,INSERT,SELECT | 3 |
| `SFEP_Torneos_Auxiliar` |  | 8 | 7 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 10 |
| `SFEP_Torneos_Sorteos` |  | 9 | 6 | gestion,include | INSERT,SELECT | 6 |
| `SFEP_AuxNoticias` |  | 7 | 7 | gestion | DELETE,INSERT,SELECT,UPDATE | 3 |
| `SFEP_EstadosLicencias` |  | 14 | 0 |  | SELECT | 3 |
| `SFEP_Inscripciones_Libre` |  | 8 | 6 | gestion,publica | INSERT,SELECT,UPDATE | 25 |
| `SFEP_Torneos_Partidos` |  | 6 | 8 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 19 |
| `SFEP_Categorias` |  | 13 | 0 |  | SELECT | 1 |
| `SFEP_Categorias_PM` |  | 13 | 0 |  | SELECT | 6 |
| `SFEP_Censos_Busqueda` |  | 12 | 1 | gestion | SELECT,UPDATE | 5 |
| `SFEP_Formacion_Preguntas` |  | 10 | 3 | gestion | DELETE,INSERT,SELECT,UPDATE | 10 |
| `SFEP_FormasPago` |  | 13 | 0 |  | SELECT | 2 |
| `SFEP_Newsletter` |  | 8 | 5 | gestion | INSERT,SELECT,UPDATE | 8 |
| `SFEP_Noticias_Archivos` |  | 7 | 6 | gestion | DELETE,INSERT,SELECT,UPDATE | 4 |
| `SFEP_Torneos_EquiposRestringidos` |  | 12 | 1 | gestion | DELETE,INSERT,SELECT | 4 |
| `SFEP_Torneos_HorasDisponibles` |  | 10 | 3 | gestion | DELETE,INSERT,SELECT,UPDATE | 6 |
| `SFEP_Web` |  | 13 | 0 |  | SELECT | 3 |
| `SFEP_Actividades_Inscripciones` |  | 6 | 6 | gestion,publica | INSERT,SELECT,UPDATE | 33 |
| `SFEP_Avisos` | sí | 8 | 4 | gestion,refs | INSERT,SELECT,UPDATE | 13 |
| `SFEP_Certificados` |  | 7 | 5 | publica | INSERT,SELECT,UPDATE | 20 |
| `SFEP_Inscripciones_Equipos_Filiales` |  | 10 | 2 | gestion | DELETE,INSERT,SELECT | 2 |
| `SFEP_Mailing_Grupos` |  | 10 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 13 |
| `SFEP_Torneos_Usuarios` |  | 6 | 6 | gestion | DELETE,INSERT,SELECT,UPDATE | 4 |
| `SFEP_Aux_Inscripciones_Equipos_Jugadores` |  | 6 | 5 | publica | DELETE,INSERT,SELECT,UPDATE | 17 |
| `SFEP_Eventos_Permisos` |  | 8 | 3 | gestion | INSERT,SELECT,UPDATE | 4 |
| `SFEP_Formacion_Respuestas` |  | 8 | 3 | gestion | DELETE,INSERT,SELECT | 4 |
| `SFEP_Microsites_Archivos` | sí | 6 | 5 | gestion | DELETE,INSERT,SELECT,UPDATE | 5 |
| `SFEP_Torneos_JuecesTipos` |  | 11 | 0 |  | SELECT | 1 |
| `SFEP_Torneos_Noticias` | sí | 11 | 0 |  | SELECT | 0 |
| `SFEP_Actividades_Archivos` |  | 8 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 6 |
| `SFEP_AuxGenerarAverage` |  | 5 | 5 | gestion,include | DELETE,INSERT,SELECT,UPDATE | 5 |
| `SFEP_AuxGenRanking` |  | 5 | 5 | include | DELETE,INSERT,SELECT,UPDATE | 7 |
| `SFEP_Censo_VotoPorCorreo` |  | 6 | 4 | gestion,publica | INSERT,SELECT,UPDATE | 27 |
| `SFEP_Clubes_Adjuntos` |  | 5 | 5 | gestion,publica | INSERT,SELECT,UPDATE | 7 |
| `SFEP_Notas_Destinatarios` |  | 4 | 6 | gestion,publica | DELETE,INSERT,SELECT,UPDATE | 4 |
| `SFEP_Noticias_Etiquetas` |  | 10 | 0 |  | SELECT | 1 |
| `SFEP_Ranking_Historico` | sí | 7 | 3 | gestion | DELETE,INSERT,SELECT | 6 |
| `SFEP_Torneos_PlazasPremium` |  | 6 | 4 | gestion | INSERT,SELECT | 10 |
| `fepapp_jugador` |  | 8 | 1 | gestion | SELECT,UPDATE | 15 |
| `SFEP_Aux_Inscripciones_Equipos` |  | 8 | 1 | publica | INSERT,SELECT | 12 |
| `SFEP_Eventos_Usuarios` |  | 7 | 2 | gestion | DELETE,INSERT,SELECT | 3 |
| `SFEP_Formacion_AccionesArchivos` |  | 7 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 7 |
| `SFEP_Hoteles` |  | 7 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 8 |
| `SFEP_Mailing_Contactos` |  | 6 | 3 | gestion,publica | DELETE,INSERT,SELECT,UPDATE | 9 |
| `SFEP_Notas` |  | 4 | 5 | gestion,publica | INSERT,SELECT,UPDATE | 6 |
| `SFEP_Torneos_Ligas_Jornadas` |  | 7 | 2 | gestion | DELETE,INSERT,SELECT | 5 |
| `SFEP_Clubes_Fotos` |  | 6 | 2 | gestion | INSERT,SELECT,UPDATE | 6 |
| `SFEP_EstadisticasWeb` | sí | 4 | 4 | gestion,publica | DELETE,INSERT,SELECT | 5 |
| `SFEP_Formacion_Archivos` |  | 6 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 4 |
| `SFEP_Formacion_Informacion` |  | 7 | 1 | gestion | SELECT,UPDATE | 4 |
| `SFEP_Inscripciones_Disponibilidad` |  | 7 | 1 | gestion | DELETE,INSERT,SELECT | 4 |
| `SFEP_Inscripciones_Equipos_Justificantes` |  | 3 | 5 | gestion | INSERT,SELECT,UPDATE | 29 |
| `SFEP_Torneos_Coach` |  | 5 | 3 | gestion | INSERT,SELECT,UPDATE | 7 |
| `SFEP_AuxFichasClave` |  | 7 | 0 |  | SELECT | 0 |
| `SFEP_Eventos_Tiempos` |  | 7 | 0 |  | SELECT | 3 |
| `SFEP_Federaciones_Archivos` |  | 5 | 2 | gestion | DELETE,INSERT,SELECT | 6 |
| `SFEP_Hoteles_Listado` |  | 5 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 11 |
| `SFEP_Newsletter_Bloques` |  | 6 | 1 | gestion | INSERT,SELECT,UPDATE | 13 |
| `SFEP_Aux_Buscar` |  | 3 | 3 | gestion | DELETE,INSERT,SELECT | 2 |
| `SFEP_Aux_Disp` |  | 3 | 3 | gestion | DELETE,INSERT,SELECT | 2 |
| `SFEP_Aux_Informes` |  | 3 | 3 | gestion | DELETE,INSERT,SELECT | 4 |
| `SFEP_Aux_NumPartidos` |  | 6 | 0 |  | SELECT | 2 |
| `SFEP_Aux_Pagos` |  | 3 | 3 | gestion | DELETE,INSERT,SELECT,UPDATE | 8 |
| `SFEP_Aux_RankingsListados` |  | 3 | 3 | api,gestion | DELETE,INSERT,SELECT,UPDATE | 11 |
| `SFEP_AuxRanking` |  | 3 | 3 | include | DELETE,INSERT,SELECT | 5 |
| `SFEP_Clubes_Justificantes` |  | 4 | 2 | gestion | INSERT,SELECT,UPDATE | 24 |
| `SFEP_Fichas_Cargos` |  | 3 | 3 | gestion | INSERT,SELECT,UPDATE | 9 |
| `SFEP_Parametros` |  | 1 | 5 | gestion | SELECT,UPDATE | 8 |
| `SFEP_Ranking_Protegido` |  | 3 | 3 | gestion | DELETE,INSERT,SELECT,UPDATE | 9 |
| `SFEP_Torneos_Horarios_Cuadros_Liga` |  | 3 | 3 | gestion | DELETE,INSERT,SELECT,UPDATE | 10 |
| `SFEP_Torneos_Ligas_Fases` |  | 6 | 0 |  | SELECT | 3 |
| `ArbitroUltimoAno` |  | 5 | 0 |  | SELECT | 0 |
| `SFEP_AuxRenovacion` |  | 3 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 20 |
| `SFEP_Calendario_Dias` |  | 5 | 0 |  | SELECT | 1 |
| `SFEP_Calendario_Representantes` |  | 3 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 5 |
| `SFEP_CalendarioLaboral` |  | 4 | 1 | gestion | INSERT,SELECT | 7 |
| `SFEP_CalendarioLaboral_Dias` |  | 3 | 2 | gestion | DELETE,INSERT,SELECT | 2 |
| `SFEP_CategoriasPuntos` |  | 5 | 0 |  | SELECT | 0 |
| `SFEP_Clubes_Cargos` |  | 3 | 2 | gestion | INSERT,SELECT,UPDATE | 7 |
| `SFEP_Formacion_Contestados` |  | 4 | 1 | publica | INSERT,SELECT | 4 |
| `SFEP_Microsites_Inscripciones` |  | 4 | 1 | gestion | SELECT,UPDATE | 13 |
| `SFEP_Mutua` |  | 3 | 2 | gestion | DELETE,INSERT,SELECT | 21 |
| `SFEP_Ranking_LigaCantabria` |  | 2 | 3 | gestion | DELETE,INSERT,SELECT | 21 |
| `SFEP_Torneos_Derechos` |  | 4 | 1 | gestion | DELETE,INSERT,SELECT | 7 |
| `SFEP_Torneos_SorteoManual` |  | 4 | 1 | gestion | DELETE,INSERT,SELECT | 5 |
| `SFEP_Torneos_SorteoPrevias` |  | 3 | 2 | gestion | DELETE,INSERT,SELECT | 23 |
| `SFEP_Aux_Cantabriacalculo` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT | 1 |
| `SFEP_Aux_Mailchip` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT | 1 |
| `SFEP_Aux_Stats1` |  | 2 | 2 | gestion | DELETE,SELECT | 0 |
| `SFEP_Aux_Stats2` |  | 2 | 2 | gestion | DELETE,SELECT | 0 |
| `SFEP_Aux_Stats3` |  | 2 | 2 | gestion | DELETE,SELECT | 0 |
| `SFEP_AuxCenso` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT | 1 |
| `SFEP_AuxCenso1` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT | 1 |
| `SFEP_AuxCenso2` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT | 1 |
| `SFEP_AuxCenso3` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT | 1 |
| `SFEP_AuxLiguilla` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 16 |
| `SFEP_BolsaEmpleo` |  | 2 | 2 | gestion | INSERT,SELECT,UPDATE | 10 |
| `SFEP_Calendario_Tipos` |  | 4 | 0 |  | SELECT | 0 |
| `SFEP_Censo_JugadoresProv` |  | 4 | 0 |  | SELECT | 1 |
| `SFEP_Circulares` |  | 3 | 1 | gestion | INSERT,SELECT,UPDATE | 10 |
| `SFEP_Torneos_BuscoPareja_Contactos` |  | 1 | 3 | gestion | SELECT,UPDATE | 5 |
| `SFEP_Torneos_Fotos` |  | 3 | 1 | gestion | DELETE,INSERT,SELECT | 3 |
| `SFEP_Torneos_HorasConfig` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT | 5 |
| `SFEP_Torneos_Ligas_Incidencias` |  | 2 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 3 |
| `SFEP_Web_MyD` |  | 3 | 1 | gestion | INSERT,SELECT,UPDATE | 9 |
| `TecnicoUltimoAno` |  | 4 | 0 |  | SELECT | 0 |
| `SFEP_Aux_Valencia` |  | 2 | 1 | publica | DELETE,SELECT,UPDATE | 9 |
| `SFEP_BIC` |  | 3 | 0 |  | SELECT | 2 |
| `SFEP_Calendario_Documentos` | sí | 2 | 1 | gestion | INSERT,SELECT,UPDATE | 9 |
| `SFEP_Censo_ArbitrosDef` |  | 3 | 0 |  | SELECT | 3 |
| `SFEP_Censo_JugadoresDef` |  | 3 | 0 |  | SELECT | 3 |
| `SFEP_Censo_TecnicosDef` |  | 3 | 0 |  | SELECT | 3 |
| `SFEP_Fichas_Comprobar` |  | 2 | 1 | gestion | SELECT,UPDATE | 2 |
| `SFEP_Inscripciones_Equipos_Permisos` |  | 1 | 2 | gestion | DELETE,INSERT,SELECT,UPDATE | 7 |
| `SFEP_Ranking_Puntos_LigaCantabra` |  | 3 | 0 |  | SELECT | 0 |
| `SFEP_Torneos_Alineaciones` |  | 1 | 2 | publica | INSERT,SELECT | 10 |
| `SFEP_Torneos_Avisos` |  | 1 | 2 | gestion | DELETE,INSERT,SELECT | 4 |
| `SFEP_Torneos_BuscoPareja` |  | 0 | 3 | gestion,publica | UPDATE | 3 |
| `SFEP_Web_Apartados` |  | 3 | 0 |  | SELECT | 0 |
| `EscolarUltimoAno` |  | 2 | 0 |  | SELECT | 0 |
| `fepapp_ptosjug` |  | 1 | 1 | gestion | DELETE,INSERT,SELECT,UPDATE | 10 |
| `FGP_Destacados` |  | 1 | 1 | gestion | SELECT,UPDATE | 3 |
| `FGP_Inscripciones` |  | 1 | 1 | gestion | SELECT,UPDATE | 2 |
| `FGP_InscripcionesEquipos` |  | 1 | 1 | gestion | SELECT,UPDATE | 4 |
| `FGP_InscripcionesEquipos_Jugadores` |  | 1 | 1 | gestion | SELECT,UPDATE | 4 |
| `FGP_Menores` |  | 1 | 1 | gestion | SELECT,UPDATE | 2 |
| `FGP_Multimedia` |  | 1 | 1 | gestion | SELECT,UPDATE | 3 |
| `FGP_Noticias` |  | 1 | 1 | gestion | SELECT,UPDATE | 3 |
| `FGP_Noticias_Archivos` |  | 1 | 1 | gestion | SELECT,UPDATE | 3 |
| `FGP_Textos` |  | 1 | 1 | gestion | SELECT,UPDATE | 2 |
| `FGP_Web` |  | 1 | 1 | gestion | SELECT,UPDATE | 2 |
| `SFEP_Aux_Cantabria` |  | 1 | 1 | gestion | DELETE,INSERT,SELECT,UPDATE | 5 |
| `SFEP_Aux_Filiales` |  | 1 | 1 | gestion | DELETE,INSERT,SELECT | 6 |
| `SFEP_Aux_Ranking_Ligas` |  | 1 | 1 | gestion | DELETE,INSERT,SELECT | 3 |
| `SFEP_Aux_Subir` |  | 1 | 1 | gestion | DELETE,INSERT,SELECT | 2 |
| `SFEP_AuxClubes` |  | 1 | 1 | gestion | DELETE,SELECT | 0 |
| `SFEP_CalendarioLaboral_Condiciones` |  | 1 | 1 | gestion | INSERT,SELECT,UPDATE | 2 |
| `SFEP_Censo_ArbitrosProv` |  | 2 | 0 |  | SELECT | 1 |
| `SFEP_Censo_TecnicosProv` |  | 2 | 0 |  | SELECT | 1 |
| `SFEP_ControlHorario_Registro` |  | 1 | 1 | gestion | INSERT,SELECT | 8 |
| `SFEP_Encuesta_Resultados` |  | 1 | 1 | publica | INSERT,SELECT | 7 |
| `SFEP_Formacion_Contestados_opciones` |  | 1 | 1 | publica | INSERT,SELECT | 5 |
| `SFEP_Inscripciones_Equipos_Historial` |  | 0 | 2 | publica | INSERT | 6 |
| `SFEP_Ranking_Equipos` | sí | 2 | 0 |  | SELECT | 7 |
| `SFEP_Ranking_TablaPuntos` |  | 1 | 1 | include | DELETE,INSERT,SELECT | 3 |
| `SFEP_SorteoAleatorio` |  | 1 | 1 | publica | SELECT,UPDATE | 3 |
| `SFEP_Torneos_Aforo` |  | 1 | 1 | gestion | DELETE,INSERT,SELECT | 10 |
| `SFEP_Torneos_Evaluaciones` |  | 2 | 0 |  | SELECT | 0 |
| `SFEP_Torneos_Ligas_Participacion` |  | 1 | 1 | gestion | DELETE,INSERT,SELECT | 5 |
| `SFEP_Web_Historial` | sí | 2 | 0 |  | SELECT | 2 |
| `SillaUltimoAno` | sí | 2 | 0 |  | SELECT | 0 |
| `Trabajos_Documentos` |  | 1 | 1 | api | INSERT,SELECT | 9 |
| `fepapp_arbitro` |  | 1 | 0 |  | SELECT | 11 |
| `fepapp_jugpar` |  | 1 | 0 |  | SELECT | 1 |
| `fepapp_provincia` |  | 1 | 0 |  | SELECT | 1 |
| `fepapp_tecnico` |  | 1 | 0 |  | SELECT | 12 |
| `fepapp_torneo` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Aux_EncuestaCEM` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Aux_Ligas` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_AuxNumPartidos` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_CategoriasMenores1` |  | 1 | 0 |  | SELECT | 3 |
| `SFEP_Censo_Arbitros` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_Arbitros_NoPresencial` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_clubes` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_Clubes_NoPresencial` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_clubesDef` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_clubesProv` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_Jugadores` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_JUgadores_Nopresencial` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_NoPresencial` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_Tecnicos` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censo_Tecnicos_NoPresencial` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Censos_Sorteo` |  | 0 | 1 | publica | INSERT | 10 |
| `SFEP_Log` |  | 0 | 1 | api | INSERT | 3 |
| `SFEP_Microsites_Tipos` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Municipios` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Ocupacion` |  | 0 | 1 | gestion | INSERT | 9 |
| `SFEP_Ranking_CYL` |  | 1 | 0 |  | SELECT | 4 |
| `SFEP_Rankings_Web` | sí | 1 | 0 |  | SELECT | 0 |
| `SFEP_Torneos_Ligas_Cambios` |  | 0 | 1 | gestion | INSERT | 4 |
| `SFEP_Torneos_Premios` |  | 1 | 0 |  | SELECT | 9 |
| `SFEP_Web_RS` | sí | 1 | 0 |  | SELECT | 0 |
| `SFEP_Web_Textos` |  | 1 | 0 |  | SELECT | 0 |
| `SFEP_Whastapp` |  | 0 | 1 | api | INSERT | 2 |

## Otros nombres a revisar

`AuxEmails` (5) · `Noticias` (5) · `Web_Textos` (5) · `Licencias` (4) · `delete` (3) · `Federados` (3) · `Torneos` (3) · `AuxEstadisticas3` (2) · `dbo_sfep_calendario` (2) · `dbo_sfep_clubes` (2) · `dbo_sfep_Clubes_Licencia` (2) · `dbo_SFEP_Fichas` (2) · `dbo_SFEP_Inscripciones` (2) · `dbo_SFEP_Inscripciones_Equipos` (2) · `dbo_sfep_inscripciones_equipos_jugadores` (2) · `dbo_sfep_licencia` (2) · `dbo_SFEP_rankingfinal` (2) · `dbo_sfep_rankingtorneos` (2) · `dbo_sfep_torneos` (2) · `Encuesta` (2) · `FichasNombres` (2) · `Inscripciones` (2) · `Mailing` (2) · `Noticias_Archivos` (2) · `Org_id` (2) · `Web` (2) · `A` (1) · `Aux` (1) · `AuxEmailsCabecera` (1) · `AuxWPT` (1) · `CTE_Ranking` (1) · `Cuadros` (1) · `dbo_SFEP_Microsites_Inscripciones` (1) · `Estadisticas` (1) · `Ranking1` (1) · `RankingFinal` (1) · `RankingFinalVet` (1) · `RankingSillla` (1) · `Web_Menus` (1) · `Web_Menus_Idiomas` (1)
