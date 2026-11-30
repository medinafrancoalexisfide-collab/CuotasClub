using System.Text;
using CuotasClub.Models;
using CuotasClub.Services;

namespace CuotasClub.Tests;

/// <summary>CC-102: CSV de alumnos para inscribir en un torneo.</summary>
public class ExportarTorneoTests
{
    private static readonly DateOnly Hoy = new(2027, 3, 15);

    private static Alumno Alumno(string apellido, string nombre, string dni = "45123456",
        DateOnly? nacimiento = null, string? idFide = null) => new()
    {
        Apellido = apellido,
        Nombre = nombre,
        Dni = dni,
        FechaNacimiento = nacimiento ?? new DateOnly(2016, 5, 10),
        FechaAlta = new DateOnly(2027, 1, 1),
        IdFide = idFide,
    };

    /// <summary>Líneas del CSV sin el último salto de línea.</summary>
    private static string[] Lineas(params Alumno[] alumnos) =>
        ExportarTorneo.GenerarCsv(alumnos, Hoy).Split("\r\n")[..^1];

    [Fact]
    public void Primera_fila_son_los_encabezados_en_orden() =>
        Assert.Equal("Apellido;Nombre;DNI;Fecha de nacimiento;Categoría;ID FIDE", Lineas()[0]);

    [Fact]
    public void Sin_alumnos_queda_solo_el_encabezado() => Assert.Single(Lineas());

    [Fact]
    public void Fila_completa_con_fecha_dd_MM_aaaa_y_categoria_del_anio()
    {
        var l = Lineas(Alumno("Pérez", "Juan", nacimiento: new DateOnly(2016, 5, 10), idFide: "123456"));
        Assert.Equal("Pérez;Juan;45123456;10/05/2016;Sub-12;123456", l[1]);
    }

    [Fact]
    public void Fecha_con_dia_y_mes_de_un_digito_lleva_cero_adelante() =>
        Assert.Contains(";03/01/2015;", Lineas(Alumno("Pérez", "Juan", nacimiento: new DateOnly(2015, 1, 3)))[1]);

    [Fact]
    public void Ordena_por_apellido_y_despues_nombre_sin_importar_acentos()
    {
        var l = Lineas(
            Alumno("Benítez", "Ana"),
            Alumno("Pérez", "Lucía"),
            Alumno("Álvarez", "Tomás"),
            Alumno("Pérez", "Ana"),
            Alumno("Núñez", "Sofía"));
        var apellidoNombre = l[1..].Select(f => f.Split(';')).Select(c => $"{c[0]} {c[1]}");
        Assert.Equal(new[] { "Álvarez Tomás", "Benítez Ana", "Núñez Sofía", "Pérez Ana", "Pérez Lucía" }, apellidoNombre);
    }

    [Fact]
    public void Dni_sale_sin_puntos() =>
        Assert.Equal("45123456", Lineas(Alumno("Pérez", "Juan", dni: "45.123.456"))[1].Split(';')[2]);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Id_fide_vacio_si_no_tiene(string? idFide) =>
        Assert.EndsWith(";Sub-12;", Lineas(Alumno("Pérez", "Juan", idFide: idFide))[1]);

    [Fact]
    public void Valor_con_punto_y_coma_va_entre_comillas() =>
        Assert.StartsWith("\"Pérez; Gómez\";Juan;", Lineas(Alumno("Pérez; Gómez", "Juan"))[1]);

    [Fact]
    public void Valor_con_comillas_va_entre_comillas_y_duplicadas() =>
        Assert.StartsWith("Pérez;\"Juan \"\"Juanchi\"\"\";", Lineas(Alumno("Pérez", "Juan \"Juanchi\""))[1]);

    [Fact]
    public void Valor_con_salto_de_linea_va_entre_comillas() =>
        Assert.Equal("\"Juan\nCarlos\"", ExportarTorneo.Escapar("Juan\nCarlos"));

    [Fact]
    public void Valor_comun_no_lleva_comillas() => Assert.Equal("Muñoz", ExportarTorneo.Escapar("Muñoz"));

    [Fact]
    public void Nombre_sugerido_con_la_fecha() => Assert.Equal("torneo-2027-03-15.csv", ExportarTorneo.NombreSugerido(Hoy));

    [Fact]
    public void Archivo_en_utf8_con_bom_y_acentos_intactos()
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"cuotasclub-torneo-{Guid.NewGuid():N}.csv");
        try
        {
            ExportarTorneo.Guardar(ruta, [Alumno("Núñez", "Sofía")], Hoy);
            var bytes = File.ReadAllBytes(ruta);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
            var texto = new UTF8Encoding(false).GetString(bytes[3..]);
            Assert.Contains("Núñez;Sofía;", texto);
            Assert.Contains("Categoría", texto);
        }
        finally
        {
            File.Delete(ruta);
        }
    }
}
