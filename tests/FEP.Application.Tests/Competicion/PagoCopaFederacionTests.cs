using FEP.Application.Competicion;
using FEP.Application.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Tests.Competicion;

/// <summary>
/// Copa (normas de la FEP del 22/12/2026): si un equipo está pagado solo lo ve su federación con su clave, y si el pago con
/// tarjeta no se completa sus equipos pasan a eliminados y se avisa por email.
/// </summary>
public sealed class PagoCopaFederacionTests
{
    private sealed class Extras(DateTime ahora) : ICopaSinPagarRepository, IInscripcionesEquiposRepository, IEnvioCorreo, IReloj
    {
        public Dictionary<int, List<EquipoSinPagarFila>> Pedidos { get; } = [];
        public List<EquipoSinPagarFila> Eliminados { get; } = [];
        public HashSet<int> YaEliminados { get; } = [];
        public List<int> Quitados { get; } = [];
        public List<CorreoSaliente> Correos { get; } = [];
        public DateTime? Fin { get; set; } = new(2027, 1, 10, 23, 59, 0);
        public bool Configurado => true;
        public DateTimeOffset AhoraMadrid => HoraMadrid.ConDesfase(ahora);
        public DateTimeOffset AhoraUtc => AhoraMadrid.ToUniversalTime();
        public DateOnly HoyMadrid => DateOnly.FromDateTime(ahora);

        public Task<IReadOnlyList<EquipoSinPagarFila>> DelPedidoAsync(int pedido, bool eliminados, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoSinPagarFila>>(Pedidos.TryGetValue(pedido, out var l)
                ? [.. l.Where(e => YaEliminados.Contains(e.IdEquipo) == eliminados)]
                : []);

        public Task<IReadOnlyList<EquipoSinPagarFila>> EliminadosAsync(int idTorneo, int idFederacion, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EquipoSinPagarFila>>(idFederacion == 1 ? Eliminados : []);

        public Task<DateTime?> FinInscripcionAsync(int idTorneo, CancellationToken ct) => Task.FromResult(Fin);

        public Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct)
        {
            if (!YaEliminados.Add(id))
            {
                return Task.FromResult(false);
            }

            Quitados.Add(id);
            return Task.FromResult(true);
        }

        public Task<InscripcionEquipoFila?> EquipoAsync(int id, CancellationToken ct) => Task.FromResult<InscripcionEquipoFila?>(null);

        public Task<ClubesPreinscritosDatos?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct) =>
            Task.FromResult<ClubesPreinscritosDatos?>(null);

        public Task<bool> EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Add(correo);
            return Task.FromResult(true);
        }
    }

    private static readonly DateTime Ahora = new(2027, 1, 5, 12, 0, 0);

    private static EquipoSinPagarFila Equipo(int id, string? email = "equipo@ejemplo.test") =>
        new(id, 28854, "COPA DE ESPAÑA", new DateTime(2027, 1, 10, 23, 59, 0), $"MADRID {id - 800}", "M", 1, 160m, 1,
            "FEDERACIÓN MADRILEÑA DE PÁDEL", email);

    private static AccesoPagoCopa Acceso(PagoEquiposTests.Falso f, Extras x) =>
        new(PagoEquiposTests.Caso(f), f, x, new IntentosClaveClub(x), x);

    private static (PagoEquipos Pagos, Extras X) ConEliminacion(PagoEquiposTests.Falso f)
    {
        var x = new Extras(Ahora);
        var eliminacion = new EliminacionCopaSinPagar(x, f, x, x, new OpcionesPreinscripcion { EmailCompeticion = "competicion@ejemplo.test" }, x);
        return (PagoEquiposTests.Caso(f, sinPagar: eliminacion), x);
    }

    [Fact]
    public async Task Con_la_clave_de_la_federacion_se_ven_sus_equipos_el_pago_y_los_eliminados()
    {
        var x = new Extras(Ahora);
        x.Eliminados.Add(Equipo(805));
        var r = await Acceso(new PagoEquiposTests.Falso(), x).FederacionAsync(28854, new AccesoCopaDto(1, " FED-MAD-1 "), CancellationToken.None);

        Assert.Equal(EstadoPagoEquipos.Listo, r.Estado);
        Assert.Equal([false, false, true], r.Valor!.Equipos.Select(e => e.Pagado));
        var eliminado = Assert.Single(r.Valor.Eliminados!);
        Assert.Equal(("MADRID 5", "Masculino", "Primera categoría"), (eliminado.Nombre, eliminado.Genero, eliminado.Categoria));
        Assert.True(r.Valor.InscripcionAbierta);

        x.Fin = new DateTime(2027, 1, 1);
        Assert.False((await Acceso(new PagoEquiposTests.Falso(), x).FederacionAsync(28854, new AccesoCopaDto(1, "FED-MAD-1"), CancellationToken.None)).Valor!.InscripcionAbierta);
    }

    [Fact]
    public async Task Sin_clave_o_con_otra_no_se_ve_nada_y_los_fallos_bloquean()
    {
        var x = new Extras(Ahora);
        var acceso = Acceso(new PagoEquiposTests.Falso(), x);

        var sin = await acceso.FederacionAsync(28854, new AccesoCopaDto(1, " "), CancellationToken.None);
        Assert.Equal((EstadoPagoEquipos.DatosIncorrectos, (PagoCopaDto?)null), (sin.Estado, sin.Valor));
        var otra = await acceso.FederacionAsync(28854, new AccesoCopaDto(1, "FED-CAT-1"), CancellationToken.None);
        Assert.Equal(("La clave no es la de esta federación en este torneo.", (PagoCopaDto?)null), (otra.Mensaje, otra.Valor));
        // La federación sin clave en el torneo no puede entrar.
        Assert.Equal(EstadoPagoEquipos.NoDisponible, (await acceso.FederacionAsync(28854, new AccesoCopaDto(2, "X"), CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoEquipos.DatosIncorrectos, (await acceso.FederacionAsync(28854, new AccesoCopaDto(0, "FED-MAD-1"), CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoEquipos.NoExiste, (await acceso.FederacionAsync(1, new AccesoCopaDto(1, "FED-MAD-1"), CancellationToken.None)).Estado);

        for (var i = 1; i < IntentosClaveClub.Maximo; i++)
        {
            await acceso.FederacionAsync(28854, new AccesoCopaDto(1, "MAL"), CancellationToken.None);
        }

        var bloqueada = await acceso.FederacionAsync(28854, new AccesoCopaDto(1, "FED-MAD-1"), CancellationToken.None);
        Assert.StartsWith("Demasiados intentos", bloqueada.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pagar_con_tarjeta_pide_la_clave()
    {
        var f = new PagoEquiposTests.Falso();
        var acceso = Acceso(f, new Extras(Ahora));

        Assert.Equal(EstadoPagoEquipos.DatosIncorrectos, (await acceso.PagarAsync(28854, new PagarCopaDto(1, [801]), CancellationToken.None)).Estado);
        Assert.Equal(EstadoPagoEquipos.DatosIncorrectos, (await acceso.PagarAsync(28854, new PagarCopaDto(1, [801], "OTRA"), CancellationToken.None)).Estado);
        Assert.Empty(f.PedidoCopa);

        Assert.Equal(EstadoPagoEquipos.Listo, (await acceso.PagarAsync(28854, new PagarCopaDto(1, [801], "FED-MAD-1"), CancellationToken.None)).Estado);
        Assert.Equal([(801, 160m)], f.PedidoCopa);
    }

    [Fact]
    public async Task Si_el_pago_de_la_Copa_no_se_completa_sus_equipos_se_eliminan_y_se_avisa()
    {
        var f = new PagoEquiposTests.Falso();
        var (pagos, x) = ConEliminacion(f);
        x.Pedidos[4200] = [Equipo(801), Equipo(802, email: null)];

        var r = await pagos.ConfirmarPagoAsync(PagoEquiposTests.Respuesta("4200", "32000", "0190"), CancellationToken.None);

        Assert.Equal(EstadoPagoInscripcion.Valida, r.Estado);
        Assert.False(r.Valor!.Pagado);
        Assert.Equal(["MADRID 1", "MADRID 2"], r.Valor.Eliminados);
        Assert.Equal([801, 802], x.Quitados);
        Assert.Contains(("equipo", 801, "0190"), f.Anotados);
        // Cada equipo: a su email con copia a la federación (o a la federación si no tiene), y a competición.
        Assert.Equal(4, x.Correos.Count);
        Assert.Equal(("equipo@ejemplo.test", "fed@ejemplo.test"), (x.Correos[0].Para, x.Correos[0].Copia));
        Assert.Equal(("fed@ejemplo.test", (string?)null), (x.Correos[2].Para, x.Correos[2].Copia));
        Assert.All(x.Correos.Where((_, i) => i % 2 == 1), c => Assert.Equal("competicion@ejemplo.test", c.Para));
        Assert.Contains("pasa a la lista de equipos eliminados", x.Correos[0].Texto, StringComparison.Ordinal);
        Assert.Contains("hasta el 10/01/2027 23:59", x.Correos[0].Texto, StringComparison.Ordinal);

        // La otra respuesta de Redsys del mismo pago (vuelta o notificación) no vuelve a eliminar ni a avisar.
        await pagos.ConfirmarPagoAsync(PagoEquiposTests.Respuesta("4200", "32000", "0190"), CancellationToken.None);
        Assert.Equal(4, x.Correos.Count);
    }

    [Fact]
    public async Task Tras_eliminarlos_la_vuelta_de_Redsys_dice_que_estan_eliminados()
    {
        var (pagos, x) = ConEliminacion(new PagoEquiposTests.Falso());
        x.Pedidos[4400] = [Equipo(801)];
        x.YaEliminados.Add(801);

        var r = await pagos.ConfirmarPagoAsync(PagoEquiposTests.Respuesta("4400", "16000", "9915"), CancellationToken.None);

        Assert.Equal((EstadoPagoInscripcion.Valida, "copa", false, 1), (r.Estado, r.Valor!.Tipo, r.Valor.Pagado, r.Valor.IdFederacion));
        Assert.Equal(["MADRID 1"], r.Valor.Eliminados);
        Assert.Equal("1 equipo de la Copa", r.Valor.Concepto);
    }

    [Fact]
    public async Task Si_el_banco_lo_cobra_por_otro_importe_o_lo_autoriza_no_se_elimina_nada()
    {
        var f = new PagoEquiposTests.Falso();
        var (pagos, x) = ConEliminacion(f);
        x.Pedidos[4200] = [Equipo(801), Equipo(802)];

        var otroImporte = await pagos.ConfirmarPagoAsync(PagoEquiposTests.Respuesta("4200", "100", "0000"), CancellationToken.None);
        Assert.Null(otroImporte.Valor!.Eliminados);

        var pagado = await pagos.ConfirmarPagoAsync(PagoEquiposTests.Respuesta("4200", "32000", "0000"), CancellationToken.None);
        Assert.True(pagado.Valor!.Pagado);
        Assert.Empty(x.Quitados);
        Assert.Empty(x.Correos);
    }
}
