-- =====================================================================================================================
-- Datos INVENTADOS del calendario de la web: pruebas de la FEP (federación 0) de 2030 y 2031 (las de 040 son de la 13
-- y la 1), una oculta de 2032 y los ficheros del calendario.
-- =====================================================================================================================

UPDATE dbo.SFEP_Calendario_Categorias SET TextoCategoria = 'Absoluto (prueba)' WHERE Idcategoria = 1;
GO

-- Ids 7 a 11 (040 crea las 6 primeras).
INSERT INTO dbo.SFEP_Calendario ([Año], Federacion, Categoria, FechaIni, FechaFin, Campeonato, Sede, Visible, IdPrueba, Link, Licitable) VALUES
    (2031, 0, 1, '2031-03-10', '2031-03-12', 'Open FEP 2031 ',       'Madrid ',  'S', 500, 'Previo.asp?id=500', 'S'),
    (2031, 0, 2, '2031-03-10', '2031-03-11', 'Menores mismo día',    'Sevilla',  'S', 0,   '#',                 'N'),
    (2031, 0, 1, '2031-01-05', NULL,         'Con enlace almohadilla', NULL,     'S', 501, '#',                 'N'),
    (2030, 0, 1, '2030-06-01', '2030-06-02', 'Prueba 2030',          'Bilbao',   'S', NULL, NULL,               NULL),
    (2032, 0, 1, '2032-01-01', '2032-01-02', 'Oculta 2032',          'Madrid',   'N', NULL, NULL,               NULL);
GO

INSERT INTO dbo.SFEP_Calendario_Archivo (Archivo, Fecha, ArchivosLicitacion, CalendarioLicitacion, HabitaSolicitud) VALUES
    ('calendario fep.pdf', '2031-01-15T10:00:00', 'licitacion.pdf', 'https://externo.example/cal.pdf', 'S');
GO

-- Listado de torneos (cartel y grupo): el torneo 2001 tiene cartel y está enlazado a la prueba absoluta de su calendario;
-- el 2004 no tiene ni cartel ni prueba.
UPDATE dbo.SFEP_Calendario SET IdPrueba = 2001 WHERE Federacion = 13 AND Campeonato = 'Campeonato Autonómico Absoluto';
UPDATE dbo.SFEP_Torneos SET FotoCartel = 'cartel open.jpg' WHERE IdPrueba = 2001;
GO

-- Cartel desde los banners de eventos (como en la BD real): el del 2004 está oculto (evento pasado) y debe usarse igual;
-- el de IdTorneo=20041 no es del 2004. Ocultos para no cambiar los banners visibles de 085.
INSERT INTO dbo.SFEP_Banners (Banner, Imagen, Link, Orden, Tipo, Visible, Borrado, Portal) VALUES
    ('Cartel del 2004', 'cartel 2004.png', 'https://www.padelfederacion.es/Camp_Silla.asp?IdTorneo=2004', 90, 'Evento', 'N', 'N', 'FEP'),
    ('Otro torneo',     'otro.png',        'Camp_Equipos.asp?IdTorneo=20041&x=1',                          91, 'Evento', 'N', 'N', 'FEP');
GO
