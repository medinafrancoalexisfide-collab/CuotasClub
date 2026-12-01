using CuotasClub.Data;
using CuotasClub.Models;
using CuotasClub.Repositories;

namespace CuotasClub.Services;

/// <summary>Alta y edición de alumnos con todas las validaciones (campos + DNI único).</summary>
public class AlumnoService(Database db)
{
    private readonly AlumnoRepository _repo = new(db);
    private readonly GrupoFamiliarRepository _grupos = new(db);

    /// <summary>
    /// Valida y guarda (inserta si Id = 0, si no actualiza). Lanza <see cref="ReglaNegocioException"/> con todos los errores juntos.
    /// </summary>
    /// <param name="nuevoGrupoFamiliar">Si viene, crea un grupo familiar con ese nombre y pone al alumno en él.</param>
    public void Guardar(Alumno a, DateOnly? hoy = null, string? nuevoGrupoFamiliar = null)
    {
        a.Dni = AlumnoValidador.NormalizarDni(a.Dni);
        var errores = AlumnoValidador.Validar(a, hoy);
        if (AlumnoValidador.DniValido(a.Dni) && _repo.ExisteDni(a.Dni, a.Id == 0 ? null : a.Id))
            errores.Add("Ya hay un alumno con ese DNI.");
        if (errores.Count > 0) throw new ReglaNegocioException(string.Join(Environment.NewLine, errores));
        if (!string.IsNullOrWhiteSpace(nuevoGrupoFamiliar)) a.GrupoFamiliarId = _grupos.Crear(nuevoGrupoFamiliar);
        if (a.Id == 0) _repo.Insertar(a); else _repo.Actualizar(a);
        _grupos.BorrarVacios(); // si era el último de su grupo anterior
    }

    /// <summary>Grupos familiares con integrantes, para elegir en la ficha.</summary>
    public List<GrupoFamiliar> ListarGruposFamiliares() => _grupos.Listar();

    /// <summary>Nombre sugerido para un grupo nuevo: "Familia Pérez".</summary>
    public static string NombreGrupoSugerido(string apellido) =>
        string.IsNullOrWhiteSpace(apellido) ? "Familia" : $"Familia {apellido.Trim()}";
}
