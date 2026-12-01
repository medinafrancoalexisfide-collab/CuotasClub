using CuotasClub.Models;

namespace CuotasClub.Services;

/// <summary>
/// Descuento por hermanos (cálculo puro, sin base de datos). En un mes cuentan los hermanos del mismo grupo
/// cuya cuota corresponde ese mes (no los de baja ni los ausentes). Si hay dos o más, el más antiguo
/// (fecha de alta más vieja; si empatan, el primero que se cargó) paga completo y los demás pagan con el
/// % vigente ese mes. El monto se redondea a pesos enteros.
/// </summary>
public static class DescuentoHermanosCalculo
{
    /// <summary>% que rige en ese mes; 0 si todavía no se cargó ninguno (sin descuento).</summary>
    public static decimal Vigente(IEnumerable<DescuentoHermanos> descuentos, int anio, int mes)
    {
        var clave = anio * 100 + mes;
        return descuentos.Where(d => d.ClaveDesde <= clave).OrderByDescending(d => d.ClaveDesde).FirstOrDefault()?.Porcentaje ?? 0m;
    }

    /// <summary>Hermanos que cuentan ese mes, del que paga completo al último.</summary>
    public static List<Alumno> HermanosActivos(int grupoId, IEnumerable<Alumno> alumnos, int anio, int mes, DateOnly inicioCobros) =>
        alumnos.Where(a => a.GrupoFamiliarId == grupoId && CalculoCuotas.Corresponde(a, anio, mes, inicioCobros))
               .OrderBy(a => a.FechaAlta).ThenBy(a => a.Id)
               .ToList();

    /// <summary>El alumno tiene descuento ese mes: está en un grupo, cuenta ese mes y hay un hermano más antiguo que también cuenta.</summary>
    public static bool PagaConDescuento(Alumno alumno, IEnumerable<Alumno> alumnos, int anio, int mes, DateOnly inicioCobros)
    {
        if (alumno.GrupoFamiliarId is not { } grupo) return false;
        var activos = HermanosActivos(grupo, alumnos, anio, mes, inicioCobros);
        return activos.Count >= 2 && activos[0].Id != alumno.Id && activos.Any(a => a.Id == alumno.Id);
    }

    /// <summary>Precio con el descuento aplicado, redondeado a pesos enteros (nunca queda en $0).</summary>
    public static decimal AplicarDescuento(decimal precio, decimal porcentaje)
    {
        if (porcentaje <= 0) return precio;
        var monto = Math.Round(precio * (100m - porcentaje) / 100m, 0, MidpointRounding.AwayFromZero);
        return monto > 0 ? monto : precio;
    }

    /// <summary>Cuánto paga el alumno ese mes, dado el precio y el % de descuento vigentes.</summary>
    public static CuotaCalculada Calcular(Alumno alumno, IEnumerable<Alumno> alumnos, int anio, int mes,
        decimal precio, decimal porcentajeDescuento, DateOnly inicioCobros)
    {
        if (porcentajeDescuento <= 0 || !PagaConDescuento(alumno, alumnos, anio, mes, inicioCobros))
            return new CuotaCalculada(precio, 0m, precio);
        return new CuotaCalculada(precio, porcentajeDescuento, AplicarDescuento(precio, porcentajeDescuento));
    }
}
