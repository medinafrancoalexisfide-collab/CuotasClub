namespace CuotasClub.Models;

/// <summary>Precio de la cuota a partir de un mes. Rige hasta que aparece otro precio con fecha posterior.</summary>
public class PrecioCuota
{
    public int Id { get; set; }
    public int VigenteDesdeAnio { get; set; }
    public int VigenteDesdeMes { get; set; }
    public decimal Monto { get; set; }

    /// <summary>Clave ordenable anio*100+mes (ej. 202701).</summary>
    public int ClaveDesde => VigenteDesdeAnio * 100 + VigenteDesdeMes;
}

/// <summary>% del club a partir de un mes. Rige hasta que aparece otro con fecha posterior.</summary>
public class PorcentajeClub
{
    public int Id { get; set; }
    public int VigenteDesdeAnio { get; set; }
    public int VigenteDesdeMes { get; set; }
    public decimal Porcentaje { get; set; }

    public int ClaveDesde => VigenteDesdeAnio * 100 + VigenteDesdeMes;
}

/// <summary>% de descuento por hermano a partir de un mes (misma vigencia que los precios).</summary>
public class DescuentoHermanos
{
    public int Id { get; set; }
    public int VigenteDesdeAnio { get; set; }
    public int VigenteDesdeMes { get; set; }
    public decimal Porcentaje { get; set; }

    public int ClaveDesde => VigenteDesdeAnio * 100 + VigenteDesdeMes;
}

/// <summary>Grupo de hermanos: desde el segundo hermano activo en un mes, pagan con descuento.</summary>
public class GrupoFamiliar
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    /// <summary>"Apellido, Nombre" de los integrantes, ordenados (solo para mostrar).</summary>
    public List<string> Integrantes { get; set; } = [];

    /// <summary>"Familia Pérez (Ana, Juan)".</summary>
    public string Descripcion => Integrantes.Count == 0 ? Nombre : $"{Nombre} ({string.Join(" · ", Integrantes)})";
}

/// <summary>Cuánto se cobra una cuota: precio de lista, % de descuento por hermanos y monto final.</summary>
public record CuotaCalculada(decimal PrecioLista, decimal PorcentajeDescuento, decimal Monto)
{
    public decimal Descuento => PrecioLista - Monto;
    public bool TieneDescuento => Descuento > 0;
}
