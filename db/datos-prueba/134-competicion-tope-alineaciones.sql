-- Un torneo con su propio plazo para la alineación (los demás, vacío: 30 minutos).
UPDATE dbo.SFEP_Torneos SET MinutosTopeAlineaciones = 45 WHERE IdPrueba = 6001;
GO
