using CuotasClub.Models;
using CuotasClub.Services;

namespace CuotasClub.Tests;

/// <summary>CC-101: reglas de <see cref="AlumnoValidador"/> (los teléfonos están en <see cref="TutorTests"/>).</summary>
public class AlumnoValidadorTests
{
    private static readonly DateOnly Hoy = new(2027, 1, 1);

    private static Alumno AlumnoValido() => new()
    {
        Nombre = "Juan",
        Apellido = "Pérez",
        Dni = "45123456",
        FechaNacimiento = new DateOnly(2016, 5, 10),
        FechaAlta = new DateOnly(2027, 1, 1),
        TipoSocio = TipoSocio.Activo,
    };

    private static List<string> Errores(Alumno a) => AlumnoValidador.Validar(a, Hoy);

    /// <summary>El alumno tiene un solo error y es este.</summary>
    private static void SoloError(string mensaje, Alumno a) => Assert.Equal(mensaje, Assert.Single(Errores(a)));

    [Fact]
    public void Alumno_completo_y_correcto_no_tiene_errores() => Assert.Empty(Errores(AlumnoValido()));

    // --- Nombre y apellido ---

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Nombre_vacio_da_error(string? nombre)
    {
        var a = AlumnoValido();
        a.Nombre = nombre!;
        SoloError("Falta el nombre.", a);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Apellido_vacio_da_error(string? apellido)
    {
        var a = AlumnoValido();
        a.Apellido = apellido!;
        SoloError("Falta el apellido.", a);
    }

    [Fact]
    public void Sin_nombre_ni_apellido_da_los_dos_errores_en_orden()
    {
        var a = AlumnoValido();
        a.Nombre = "";
        a.Apellido = "";
        Assert.Equal(new[] { "Falta el nombre.", "Falta el apellido." }, Errores(a));
    }

    // --- DNI ---

    [Theory]
    [InlineData("1234567")]
    [InlineData("12345678")]
    public void DniValido_acepta_7_y_8_digitos(string dni) => Assert.True(AlumnoValidador.DniValido(dni));

    [Theory]
    [InlineData("123456")]
    [InlineData("123456789")]
    [InlineData("1234567A")]
    [InlineData("abcdefgh")]
    [InlineData("")]
    [InlineData(null)]
    public void DniValido_rechaza_otros_largos_letras_y_vacio(string? dni) => Assert.False(AlumnoValidador.DniValido(dni));

    [Fact]
    public void Dni_invalido_da_error_al_validar()
    {
        var a = AlumnoValido();
        a.Dni = "123";
        SoloError("El DNI tiene que tener 7 u 8 dígitos, sin puntos.", a);
    }

    [Theory]
    [InlineData("12.345.678", "12345678")]
    [InlineData("12 345 678", "12345678")]
    [InlineData(null, "")]
    public void NormalizarDni_deja_solo_los_digitos(string? dni, string esperado) =>
        Assert.Equal(esperado, AlumnoValidador.NormalizarDni(dni));

    // --- Fecha de nacimiento ---

    [Fact]
    public void Nacimiento_futuro_da_error()
    {
        var a = AlumnoValido();
        a.FechaNacimiento = Hoy.AddDays(1);
        SoloError("La fecha de nacimiento no puede ser futura.", a);
    }

    [Fact]
    public void Nacimiento_hoy_es_valido()
    {
        var a = AlumnoValido();
        a.FechaNacimiento = Hoy;
        Assert.Empty(Errores(a));
    }

    [Fact]
    public void Nacimiento_anterior_a_1900_da_error()
    {
        var a = AlumnoValido();
        a.FechaNacimiento = new DateOnly(1899, 12, 31);
        SoloError("La fecha de nacimiento no es válida.", a);
    }

    [Fact]
    public void Nacimiento_el_1_de_enero_de_1900_es_valido()
    {
        var a = AlumnoValido();
        a.FechaNacimiento = new DateOnly(1900, 1, 1);
        Assert.Empty(Errores(a));
    }

    // --- Fecha de baja ---

    [Fact]
    public void Baja_anterior_al_alta_da_error()
    {
        var a = AlumnoValido();
        a.FechaBaja = a.FechaAlta.AddDays(-1);
        SoloError("La fecha de baja no puede ser anterior a la de alta.", a);
    }

    [Fact]
    public void Baja_igual_al_alta_es_valida()
    {
        var a = AlumnoValido();
        a.FechaBaja = a.FechaAlta;
        Assert.Empty(Errores(a));
    }

    [Fact]
    public void Sin_baja_es_valido()
    {
        var a = AlumnoValido();
        a.FechaBaja = null;
        Assert.Empty(Errores(a));
    }

    // --- ID FIDE ---

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456")]
    public void IdFide_vacio_o_solo_numeros_es_valido(string? idFide)
    {
        var a = AlumnoValido();
        a.IdFide = idFide;
        Assert.Empty(Errores(a));
    }

    [Theory]
    [InlineData("12A45")]
    [InlineData("12-345")]
    [InlineData("12.345")]
    public void IdFide_con_letras_o_simbolos_da_error(string idFide)
    {
        var a = AlumnoValido();
        a.IdFide = idFide;
        SoloError("El ID FIDE tiene que ser solo números.", a);
    }
}
