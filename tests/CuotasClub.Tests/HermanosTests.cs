using CuotasClub.Models;
using CuotasClub.Repositories;
using CuotasClub.Services;

namespace CuotasClub.Tests;

/// <summary>
/// CC-103: descuento por hermanos. La base de prueba cobra desde enero 2027 a $20.000 con 30% para el club.
/// En un mes, el hermano más antiguo paga completo y los demás con el % vigente (redondeado a pesos).
/// </summary>
public class HermanosTests : BaseTemporal
{
    private static readonly DateOnly Hoy = new(2027, 5, 1);
    private readonly AlumnoService _alumnos;
    private readonly CuotaService _cuotas;
    private readonly ConfiguracionService _config;

    public HermanosTests()
    {
        _alumnos = new AlumnoService(Db);
        _cuotas = new CuotaService(Db);
        _config = new ConfiguracionService(Db);
    }

    /// <summary>Dos hermanos en el mismo grupo: el mayor (por antigüedad) entró en enero y la menor en febrero.</summary>
    private (Alumno Mayor, Alumno Menor) DosHermanos(DateOnly? altaMenor = null)
    {
        var mayor = NuevoAlumno("Pérez", "Juan", "40000001", alta: new DateOnly(2027, 1, 1));
        _alumnos.Guardar(mayor, Hoy, nuevoGrupoFamiliar: "Familia Pérez");
        var menor = NuevoAlumno("Pérez", "Ana", "40000002", alta: altaMenor ?? new DateOnly(2027, 2, 1));
        menor.GrupoFamiliarId = mayor.GrupoFamiliarId;
        _alumnos.Guardar(menor, Hoy);
        return (mayor, menor);
    }

    private Pago Pagar(Alumno a, int mes) => _cuotas.RegistrarPago(a.Id, 2027, mes, new DateOnly(2027, mes, 5), MedioPago.Efectivo);

    private Pago Guardado(Pago p) => new PagoRepository(Db).ObtenerPorId(p.Id)!;

    // --- Cálculo ---

    [Fact]
    public void Dos_hermanos_activos_uno_paga_completo_y_el_otro_con_el_descuento()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos();

        var completo = Guardado(Pagar(mayor, 3));
        var conDescuento = Guardado(Pagar(menor, 3));

        Assert.Equal(20000m, completo.Monto);
        Assert.Equal(0m, completo.DescuentoHermanos);
        Assert.Equal(20000m, conDescuento.PrecioLista);
        Assert.Equal(15m, conDescuento.DescuentoHermanos);
        Assert.Equal(17000m, conDescuento.Monto);
        Assert.Equal(3000m, conDescuento.MontoDescuento);
    }

    [Fact]
    public void El_mas_antiguo_paga_completo_aunque_pague_despues()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos();

        Assert.Equal(17000m, Pagar(menor, 3).Monto);
        Assert.Equal(20000m, Pagar(mayor, 3).Monto);
    }

    [Fact]
    public void Si_entraron_el_mismo_dia_paga_completo_el_primero_que_se_cargo()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos(altaMenor: new DateOnly(2027, 1, 1));

        Assert.Equal(20000m, Pagar(mayor, 3).Monto);
        Assert.Equal(17000m, Pagar(menor, 3).Monto);
    }

    [Fact]
    public void Sin_porcentaje_cargado_no_hay_descuento()
    {
        var (_, menor) = DosHermanos();
        var pago = Pagar(menor, 3);
        Assert.Equal(20000m, pago.Monto);
        Assert.Equal(0m, pago.DescuentoHermanos);
    }

    [Fact]
    public void Sin_grupo_familiar_paga_completo()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var a = NuevoAlumno("Gómez", "Luis", "40000003", alta: new DateOnly(2027, 2, 1));
        _alumnos.Guardar(a, Hoy);
        Assert.Equal(20000m, Pagar(a, 3).Monto);
    }

    [Fact]
    public void Cambiar_el_porcentaje_no_modifica_los_meses_anteriores()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (_, menor) = DosHermanos();
        var febrero = Pagar(menor, 2);

        _config.GuardarDescuentoHermanos(2027, 4, 20m);

        Assert.Equal(17000m, Guardado(febrero).Monto);                           // pagado: no cambia
        Assert.Equal(17000m, _cuotas.CalcularCuota(menor.Id, 2027, 3)!.Monto);    // sin pagar, pero rige el 15%
        Assert.Equal(17000m, Pagar(menor, 3).Monto);
        Assert.Equal(16000m, Pagar(menor, 4).Monto);                              // desde abril, 20%
    }

    [Fact]
    public void Si_el_hermano_esta_de_baja_ese_mes_el_otro_paga_completo()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos();
        new AlumnoRepository(Db).DarDeBaja(mayor.Id, new DateOnly(2027, 2, 10));

        Assert.Equal(20000m, Pagar(menor, 3).Monto);
    }

    [Fact]
    public void Si_el_hermano_esta_ausente_ese_mes_el_otro_paga_completo_y_al_volver_hay_descuento()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos();
        var repo = new AlumnoRepository(Db);
        repo.DarDeBaja(mayor.Id, new DateOnly(2027, 2, 10));
        repo.Reactivar(mayor.Id, new DateOnly(2027, 5, 3)); // ausente de febrero a abril

        Assert.Equal(20000m, Pagar(menor, 3).Monto);
        Assert.Equal(17000m, Pagar(menor, 5).Monto);
    }

    [Fact]
    public void Sacar_a_un_alumno_del_grupo_no_cambia_sus_pagos_ya_hechos()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos();
        var marzo = Pagar(menor, 3);

        menor.GrupoFamiliarId = null;
        _alumnos.Guardar(menor, Hoy);

        var guardado = Guardado(marzo);
        Assert.Equal(17000m, guardado.Monto);
        Assert.Equal(15m, guardado.DescuentoHermanos);
        Assert.Equal(20000m, Pagar(menor, 4).Monto); // desde ahora, sin descuento
        Assert.Single(_alumnos.ListarGruposFamiliares()); // el grupo sigue con el mayor
        Assert.NotNull(new AlumnoRepository(Db).ObtenerPorId(mayor.Id)!.GrupoFamiliarId);
    }

    [Fact]
    public void Un_grupo_que_queda_sin_integrantes_se_borra()
    {
        var a = NuevoAlumno("Gómez", "Luis", "40000003");
        _alumnos.Guardar(a, Hoy, nuevoGrupoFamiliar: "Familia Gómez");
        Assert.Equal("Familia Gómez (Gómez, Luis)", Assert.Single(_alumnos.ListarGruposFamiliares()).Descripcion);

        a.GrupoFamiliarId = null;
        _alumnos.Guardar(a, Hoy);
        Assert.Empty(_alumnos.ListarGruposFamiliares());
    }

    [Theory]
    [InlineData(20000, 15, 17000)]
    [InlineData(20001, 15, 17001)]   // 17.000,85 → pesos enteros
    [InlineData(25000, 12.5, 21875)]
    [InlineData(20000, 0, 20000)]
    public void El_monto_con_descuento_se_redondea_a_pesos(double precio, double porcentaje, double esperado) =>
        Assert.Equal((decimal)esperado, DescuentoHermanosCalculo.AplicarDescuento((decimal)precio, (decimal)porcentaje));

    [Theory]
    [InlineData(-1)]
    [InlineData(100)]
    public void El_porcentaje_tiene_que_estar_entre_0_y_99(double porcentaje) =>
        Assert.Throws<ReglaNegocioException>(() => _config.GuardarDescuentoHermanos(2027, 1, (decimal)porcentaje));

    // --- Club, resumen, planilla y deudores ---

    [Fact]
    public void El_porcentaje_del_club_se_calcula_sobre_lo_cobrado()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos();
        Pagar(mayor, 3);
        Pagar(menor, 3);

        var r = new ResumenService(Db).ObtenerResumenMensual(2027, 3, Hoy);
        Assert.Equal(37000m, r.TotalIngresado);
        Assert.Equal(11100m, r.ParaElClub);        // 30% de 37.000, no de 40.000
        Assert.Equal(3000m, r.DescuentoHermanos);
    }

    [Fact]
    public void La_planilla_del_tesorero_muestra_lo_cobrado_y_el_descuento()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos();
        Pagar(mayor, 3);
        Pagar(menor, 3);

        var resumen = new ResumenService(Db).ObtenerResumenAnual(2027, Hoy);
        var p = PlanillaTesoreria.ArmarPestana(resumen, new DateTime(2027, 5, 1, 10, 0, 0), new DateOnly(2027, 1, 1));
        Assert.Equal("Descuento por hermanos", p.Filas[0][4]);
        Assert.Equal(["Marzo", 2, 37000m, 11100m, 3000m], p.Filas[3]);
        Assert.Equal(["Total", "", 37000m, 11100m, 3000m], p.Filas[p.FilaTotal]);
        Assert.Contains(4, p.ColumnasMoneda);
    }

    [Fact]
    public void Los_deudores_deben_el_monto_con_descuento()
    {
        _config.GuardarDescuentoHermanos(2027, 1, 15m);
        var (mayor, menor) = DosHermanos();

        var deudores = _cuotas.ObtenerDeudores(Hoy); // enero a abril sin pagar
        Assert.Equal(80000m, deudores.Single(d => d.Alumno.Id == mayor.Id).MontoAdeudado);   // 4 × 20.000
        Assert.Equal(51000m, deudores.Single(d => d.Alumno.Id == menor.Id).MontoAdeudado);   // feb a abr: 3 × 17.000
    }
}
