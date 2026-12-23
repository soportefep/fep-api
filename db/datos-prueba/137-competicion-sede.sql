-- Datos INVENTADOS: sede de un torneo con segunda sede (Club2). El 90001 no tiene club y solo lleva la segunda; el 90002, las dos.
UPDATE dbo.SFEP_Torneos SET Club2 = ' Polideportivo Prueba ' WHERE IdPrueba = 90001;
UPDATE dbo.SFEP_Torneos SET Club = (SELECT Club FROM dbo.SFEP_Torneos WHERE IdPrueba = 2001), Club2 = 'Pistas Prueba' WHERE IdPrueba = 90002;
GO
