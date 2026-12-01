using CuotasClub.Data;
using CuotasClub.Models;
using CuotasClub.Repositories;
using CuotasClub.Services;
using Microsoft.Data.Sqlite;

namespace CuotasClub.Tests;

/// <summary>CC-103: una base de la versión 3 (sin descuento por hermanos) se actualiza sola al abrirla, sin perder datos.</summary>
public class MigracionV4Tests : IDisposable
{
    private readonly string _ruta = Path.Combine(Path.GetTempPath(), $"cuotasclub-v3-{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { File.Delete(_ruta); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }

    /// <summary>Así eran las tablas en la versión 3, con un alumno, su pago de enero y la configuración inicial.</summary>
    private const string BaseVersion3 = """
        CREATE TABLE Alumnos (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, Nombre TEXT NOT NULL, Apellido TEXT NOT NULL, Dni TEXT NOT NULL UNIQUE,
            FechaNacimiento TEXT NOT NULL, IdFide TEXT NULL, Celular TEXT NULL,
            TipoSocio TEXT NOT NULL DEFAULT 'Activo' CHECK (TipoSocio IN ('Activo','Cadete')),
            ResponsableNombre TEXT NULL, ResponsableCelular TEXT NULL, FechaAlta TEXT NOT NULL, FechaBaja TEXT NULL,
            Observaciones TEXT NULL, CHECK (FechaBaja IS NULL OR FechaBaja >= FechaAlta));
        CREATE TABLE Ausencias (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, AlumnoId INTEGER NOT NULL REFERENCES Alumnos (Id),
            FechaBaja TEXT NOT NULL, FechaRegreso TEXT NOT NULL, CHECK (FechaRegreso > FechaBaja));
        CREATE TABLE Pagos (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, AlumnoId INTEGER NOT NULL REFERENCES Alumnos (Id),
            Anio INTEGER NOT NULL, Mes INTEGER NOT NULL CHECK (Mes BETWEEN 1 AND 12), Monto INTEGER NOT NULL CHECK (Monto > 0),
            PorcentajeClub REAL NOT NULL CHECK (PorcentajeClub BETWEEN 0 AND 100), FechaPago TEXT NOT NULL,
            MedioPago TEXT NOT NULL CHECK (MedioPago IN ('Efectivo','Transferencia','Mercado Pago')),
            Anulado INTEGER NOT NULL DEFAULT 0 CHECK (Anulado IN (0,1)));
        CREATE UNIQUE INDEX UX_Pagos_AlumnoMes ON Pagos (AlumnoId, Anio, Mes) WHERE Anulado = 0;
        CREATE TABLE Gastos (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, Fecha TEXT NOT NULL,
            Categoria TEXT NOT NULL CHECK (Categoria IN ('Transporte','Materiales','Otros')),
            Descripcion TEXT NOT NULL DEFAULT '', Monto INTEGER NOT NULL CHECK (Monto > 0));
        CREATE TABLE PreciosCuota (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, VigenteDesdeAnio INTEGER NOT NULL,
            VigenteDesdeMes INTEGER NOT NULL CHECK (VigenteDesdeMes BETWEEN 1 AND 12), Monto INTEGER NOT NULL CHECK (Monto > 0),
            UNIQUE (VigenteDesdeAnio, VigenteDesdeMes));
        CREATE TABLE PorcentajesClub (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, VigenteDesdeAnio INTEGER NOT NULL,
            VigenteDesdeMes INTEGER NOT NULL CHECK (VigenteDesdeMes BETWEEN 1 AND 12),
            Porcentaje REAL NOT NULL CHECK (Porcentaje BETWEEN 0 AND 100), UNIQUE (VigenteDesdeAnio, VigenteDesdeMes));
        CREATE TABLE Configuracion (Clave TEXT PRIMARY KEY, Valor TEXT NULL);

        INSERT INTO Alumnos (Nombre, Apellido, Dni, FechaNacimiento, TipoSocio, FechaAlta)
            VALUES ('Juan', 'Pérez', '40000001', '2016-05-10', 'Cadete', '2027-01-01');
        INSERT INTO Pagos (AlumnoId, Anio, Mes, Monto, PorcentajeClub, FechaPago, MedioPago)
            VALUES (1, 2027, 1, 2000000, 30, '2027-01-05', 'Efectivo');
        INSERT INTO PreciosCuota (VigenteDesdeAnio, VigenteDesdeMes, Monto) VALUES (2027, 1, 2000000);
        INSERT INTO PorcentajesClub (VigenteDesdeAnio, VigenteDesdeMes, Porcentaje) VALUES (2027, 1, 30);
        INSERT INTO Configuracion (Clave, Valor) VALUES
            ('VersionEsquema', '3'), ('InicioCobros', '2027-01'), ('ArranqueRevisado', '1'),
            ('SincronizacionPendiente', '0'), ('NombreClub', 'Club viejo'), ('NombreTaller', 'Taller');
        """;

    private Database AbrirBaseVersion3()
    {
        using (var cn = new SqliteConnection($"Data Source={_ruta}"))
        {
            cn.Open();
            using var cmd = cn.CreateCommand();
            cmd.CommandText = BaseVersion3;
            cmd.ExecuteNonQuery();
        }
        SqliteConnection.ClearAllPools();
        var db = new Database(_ruta);
        db.Inicializar(new DateOnly(2027, 5, 1));
        return db;
    }

    private static string Escalar(Database db, string sql)
    {
        using var cn = db.AbrirConexion();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture)!;
    }

    [Fact]
    public void Abre_migra_a_la_version_4_y_conserva_alumnos_y_pagos()
    {
        var db = AbrirBaseVersion3();

        Assert.Equal("4", Escalar(db, "SELECT Valor FROM Configuracion WHERE Clave = 'VersionEsquema'"));
        var alumno = Assert.Single(new AlumnoRepository(db).Listar());
        Assert.Equal("Pérez", alumno.Apellido);
        Assert.Null(alumno.GrupoFamiliarId);

        var pago = Assert.Single(new PagoRepository(db).ListarPorAlumno(alumno.Id));
        Assert.Equal(20000m, pago.Monto);
        Assert.Equal(20000m, pago.PrecioLista);       // se completa con el monto
        Assert.Equal(0m, pago.DescuentoHermanos);
        Assert.Equal(30m, pago.PorcentajeClub);
        Assert.Equal("20000", Escalar(db, "SELECT PrecioLista / 100 FROM Pagos WHERE Id = 1"));
        Assert.Equal("Club viejo", new ConfiguracionService(db).NombreClub);
    }

    [Fact]
    public void Despues_de_migrar_se_puede_usar_el_descuento_por_hermanos()
    {
        var db = AbrirBaseVersion3();
        var servicio = new AlumnoService(db);
        var juan = new AlumnoRepository(db).ObtenerPorId(1)!;
        servicio.Guardar(juan, new DateOnly(2027, 5, 1), nuevoGrupoFamiliar: "Familia Pérez");
        var ana = new Alumno
        {
            Nombre = "Ana", Apellido = "Pérez", Dni = "40000002", FechaNacimiento = new DateOnly(2018, 3, 1),
            FechaAlta = new DateOnly(2027, 2, 1), TipoSocio = TipoSocio.Cadete, GrupoFamiliarId = juan.GrupoFamiliarId,
        };
        servicio.Guardar(ana, new DateOnly(2027, 5, 1));
        new ConfiguracionService(db).GuardarDescuentoHermanos(2027, 1, 10m);

        var pago = new CuotaService(db).RegistrarPago(ana.Id, 2027, 3, new DateOnly(2027, 3, 5), MedioPago.Efectivo);
        Assert.Equal(18000m, pago.Monto);
    }

    [Fact]
    public void Abrirla_dos_veces_no_cambia_nada()
    {
        var db = AbrirBaseVersion3();
        db.Inicializar(new DateOnly(2027, 5, 1));

        Assert.Equal("1", Escalar(db, "SELECT COUNT(*) FROM pragma_table_info('Alumnos') WHERE name = 'GrupoFamiliarId'"));
        Assert.Equal("1", Escalar(db, "SELECT COUNT(*) FROM Pagos"));
        Assert.Equal("1", Escalar(db, "SELECT COUNT(*) FROM Alumnos"));
    }

    [Fact]
    public void Una_base_nueva_tiene_las_mismas_columnas_que_una_migrada()
    {
        var migrada = AbrirBaseVersion3();
        var nuevaRuta = Path.Combine(Path.GetTempPath(), $"cuotasclub-v4-{Guid.NewGuid():N}.db");
        try
        {
            var nueva = new Database(nuevaRuta);
            nueva.Inicializar(new DateOnly(2027, 5, 1));
            foreach (var tabla in new[] { "Alumnos", "Pagos" })
            {
                var sql = $"SELECT group_concat(name, ',') FROM (SELECT name FROM pragma_table_info('{tabla}') ORDER BY name)";
                Assert.Equal(Escalar(nueva, sql), Escalar(migrada, sql));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(nuevaRuta);
        }
    }
}
