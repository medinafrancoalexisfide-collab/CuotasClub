namespace CuotasClub.Models;

public class Pago
{
    private decimal? _precioLista;

    public int Id { get; set; }
    public int AlumnoId { get; set; }
    public int Anio { get; set; }
    /// <summary>1 a 12.</summary>
    public int Mes { get; set; }
    /// <summary>Monto cobrado: el precio vigente del mes, menos el descuento por hermanos si corresponde. Queda fijo.</summary>
    public decimal Monto { get; set; }
    /// <summary>% del club que rige para este pago (se fija al registrarlo, no cambia después). Se aplica sobre <see cref="Monto"/>.</summary>
    public decimal PorcentajeClub { get; set; }
    public DateOnly FechaPago { get; set; }
    public MedioPago MedioPago { get; set; }
    public bool Anulado { get; set; }

    /// <summary>Precio de la cuota antes del descuento por hermanos. Si no se cargó (pagos de antes de la v4), es el monto.</summary>
    public decimal PrecioLista
    {
        get => _precioLista ?? Monto;
        set => _precioLista = value;
    }

    /// <summary>% de descuento por hermanos aplicado a este pago (0 si no tuvo). Queda fijo.</summary>
    public decimal DescuentoHermanos { get; set; }

    /// <summary>Pesos descontados por hermanos (precio de lista − monto cobrado).</summary>
    public decimal MontoDescuento => PrecioLista - Monto;
}
