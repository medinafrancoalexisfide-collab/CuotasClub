using CuotasClub.Data;
using CuotasClub.Models;
using CuotasClub.Services;

namespace CuotasClub.Repositories;

/// <summary>Grupos de hermanos. Un alumno pertenece a uno o a ninguno (<see cref="Alumno.GrupoFamiliarId"/>).</summary>
public class GrupoFamiliarRepository(Database db)
{
    /// <summary>Grupos con al menos un integrante, ordenados por nombre, con los integrantes para mostrar.</summary>
    public List<GrupoFamiliar> Listar()
    {
        using var cn = db.AbrirConexion();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT g.Id, g.Nombre, a.Apellido, a.Nombre
            FROM GruposFamiliares g JOIN Alumnos a ON a.GrupoFamiliarId = g.Id
            """;
        var grupos = new Dictionary<int, GrupoFamiliar>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            int id = r.GetInt32(0);
            if (!grupos.TryGetValue(id, out var g)) grupos[id] = g = new GrupoFamiliar { Id = id, Nombre = r.GetString(1) };
            g.Integrantes.Add($"{r.GetString(2)}, {r.GetString(3)}");
        }
        foreach (var g in grupos.Values) g.Integrantes.Sort(AlumnoRepository.Comparador);
        return grupos.Values.OrderBy(g => g.Nombre, AlumnoRepository.Comparador).ToList();
    }

    /// <summary>Crea un grupo vacío y devuelve su Id.</summary>
    public int Crear(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) throw new ReglaNegocioException("El grupo familiar necesita un nombre.");
        using var cn = db.AbrirConexion();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "INSERT INTO GruposFamiliares (Nombre) VALUES ($n); SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$n", nombre.Trim());
        return (int)(long)cmd.ExecuteScalar()!;
    }

    /// <summary>Borra los grupos que se quedaron sin integrantes.</summary>
    public void BorrarVacios()
    {
        using var cn = db.AbrirConexion();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "DELETE FROM GruposFamiliares WHERE Id NOT IN (SELECT GrupoFamiliarId FROM Alumnos WHERE GrupoFamiliarId IS NOT NULL)";
        cmd.ExecuteNonQuery();
    }
}

/// <summary>Historial del % de descuento por hermano (misma lógica de vigencia que los precios). Sin cargar = sin descuento.</summary>
public class DescuentoHermanosRepository(Database db)
{
    public List<DescuentoHermanos> Listar()
    {
        using var cn = db.AbrirConexion();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT Id, VigenteDesdeAnio, VigenteDesdeMes, Porcentaje FROM DescuentosHermanos ORDER BY VigenteDesdeAnio, VigenteDesdeMes";
        var lista = new List<DescuentoHermanos>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            lista.Add(new DescuentoHermanos
            {
                Id = r.GetInt32(0),
                VigenteDesdeAnio = r.GetInt32(1),
                VigenteDesdeMes = r.GetInt32(2),
                Porcentaje = (decimal)r.GetDouble(3),
            });
        }
        return lista;
    }

    /// <summary>Guarda un % desde un mes (si ya había uno ese mismo mes, lo reemplaza). No modifica pagos ya registrados.</summary>
    public void Guardar(int desdeAnio, int desdeMes, decimal porcentaje)
    {
        if (desdeMes is < 1 or > 12) throw new ReglaNegocioException("El mes tiene que estar entre 1 y 12.");
        if (porcentaje is < 0 or >= 100) throw new ReglaNegocioException("El descuento por hermanos tiene que estar entre 0 y 99%.");
        using var cn = db.AbrirConexion();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO DescuentosHermanos (VigenteDesdeAnio, VigenteDesdeMes, Porcentaje) VALUES ($a, $m, $p)
            ON CONFLICT (VigenteDesdeAnio, VigenteDesdeMes) DO UPDATE SET Porcentaje = excluded.Porcentaje
            """;
        cmd.Parameters.AddWithValue("$a", desdeAnio);
        cmd.Parameters.AddWithValue("$m", desdeMes);
        cmd.Parameters.AddWithValue("$p", (double)porcentaje);
        cmd.ExecuteNonQuery();
    }

    /// <summary>% que rige en ese mes; 0 si no hay ninguno cargado para esa fecha.</summary>
    public decimal ObtenerVigente(int anio, int mes) => DescuentoHermanosCalculo.Vigente(Listar(), anio, mes);
}
