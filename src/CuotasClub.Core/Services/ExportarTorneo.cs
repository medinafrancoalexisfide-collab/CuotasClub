using System.Text;
using CuotasClub.Models;
using CuotasClub.Repositories;

namespace CuotasClub.Services;

/// <summary>
/// CSV con los alumnos elegidos para inscribirlos en un torneo. Pensado para Excel en español:
/// separador ";", UTF-8 con BOM (acentos y ñ) y saltos de línea de Windows.
/// </summary>
public static class ExportarTorneo
{
    public const string Separador = ";";

    public static readonly string[] Encabezados = ["Apellido", "Nombre", "DNI", "Fecha de nacimiento", "Categoría", "ID FIDE"];

    /// <summary>"torneo-2027-03-15.csv".</summary>
    public static string NombreSugerido(DateOnly hoy) => $"torneo-{hoy:yyyy-MM-dd}.csv";

    /// <summary>Texto del CSV, ordenado por apellido y nombre. La categoría es la del año de <paramref name="hoy"/>.</summary>
    public static string GenerarCsv(IEnumerable<Alumno> alumnos, DateOnly hoy)
    {
        var sb = new StringBuilder();
        AgregarFila(sb, Encabezados);
        var ordenados = alumnos
            .OrderBy(a => a.Apellido, AlumnoRepository.Comparador)
            .ThenBy(a => a.Nombre, AlumnoRepository.Comparador);
        foreach (var a in ordenados)
        {
            AgregarFila(sb,
            [
                a.Apellido.Trim(),
                a.Nombre.Trim(),
                AlumnoValidador.NormalizarDni(a.Dni),
                Formato.Fecha(a.FechaNacimiento),
                CategoriaService.CalcularCategoria(a.FechaNacimiento, hoy.Year),
                a.IdFide?.Trim() ?? "",
            ]);
        }
        return sb.ToString();
    }

    /// <summary>Escribe el CSV en UTF-8 con BOM (si no, Excel muestra mal los acentos).</summary>
    public static void Guardar(string ruta, IEnumerable<Alumno> alumnos, DateOnly hoy) =>
        File.WriteAllText(ruta, GenerarCsv(alumnos, hoy), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

    /// <summary>Entre comillas (y con las comillas duplicadas) si tiene ";", comillas o saltos de línea.</summary>
    public static string Escapar(string valor) =>
        valor.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? "\"" + valor.Replace("\"", "\"\"") + "\"" : valor;

    private static void AgregarFila(StringBuilder sb, IEnumerable<string> valores) =>
        sb.Append(string.Join(Separador, valores.Select(Escapar))).Append("\r\n");
}
