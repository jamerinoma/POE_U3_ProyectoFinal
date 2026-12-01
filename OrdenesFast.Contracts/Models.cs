namespace OrdenesFast.Contracts;

public sealed class LoginIn { public string Usuario { get; set; } = ""; public string Clave { get; set; } = ""; }
public sealed class LoginOut { public string Token { get; set; } = ""; public string Nombre { get; set; } = ""; public string Usuario { get; set; } = ""; public string Rol { get; set; } = ""; public bool DebeCambiarClave { get; set; } }
public sealed class ChangePasswordIn { public string Actual { get; set; } = ""; public string Nueva { get; set; } = ""; }
public sealed class UserOut { public int IdUsuario { get; set; } public string Usuario { get; set; } = ""; public string Nombre { get; set; } = ""; public string Rol { get; set; } = ""; public bool Activo { get; set; } public bool DebeCambiarClave { get; set; } }
public sealed class UserSave { public string Usuario { get; set; } = ""; public string Nombre { get; set; } = ""; public string Rol { get; set; } = "MESERO"; public string Clave { get; set; } = ""; }
public sealed class UserReset { public string ClaveTemporal { get; set; } = ""; }
public sealed class UserEdit { public string Nombre { get; set; } = ""; public string Rol { get; set; } = "MESERO"; public bool Activo { get; set; } = true; }
public sealed class Categoria { public int IdCategoria { get; set; } public string Nombre { get; set; } = ""; public bool Activa { get; set; } }
public sealed class CategoriaSave { public string Nombre { get; set; } = ""; public bool Activa { get; set; } = true; }
public sealed class Producto { public int IdProducto { get; set; } public int IdCategoria { get; set; } public string Categoria { get; set; } = ""; public string Nombre { get; set; } = ""; public decimal PrecioReferencia { get; set; } public bool Activo { get; set; } }
public sealed class ProductoSave { public int IdCategoria { get; set; } public string Nombre { get; set; } = ""; public decimal PrecioReferencia { get; set; } public bool Activo { get; set; } = true; }
public sealed class LineaNueva { public int IdProducto { get; set; } public int Cantidad { get; set; } public string? Observacion { get; set; } }
public sealed class OrdenNueva { public string TipoServicio { get; set; } = "MESA"; public int? NumeroMesa { get; set; } public string? ClienteNombre { get; set; } public string? ClienteTelefono { get; set; } public string? ObservacionGeneral { get; set; } public List<LineaNueva> Lineas { get; set; } = []; }
public sealed class Orden { public int IdOrden { get; set; } public DateTime Fecha { get; set; } public string Estado { get; set; } = ""; public string TipoServicio { get; set; } = ""; public int? NumeroMesa { get; set; } public string? ClienteNombre { get; set; } public string? ClienteTelefono { get; set; } public string? ObservacionGeneral { get; set; } public string CreadoPor { get; set; } = ""; public int Productos { get; set; } public int Unidades { get; set; } public decimal Total { get; set; } public bool Pagada { get; set; } }
public sealed class LineaOrden { public int IdDetalle { get; set; } public string Producto { get; set; } = ""; public int Cantidad { get; set; } public string? Observacion { get; set; } public decimal PrecioUnitario { get; set; } public decimal Importe { get; set; } }
public sealed class HistorialEstado { public int IdHistorial { get; set; } public string? EstadoAnterior { get; set; } public string EstadoNuevo { get; set; } = ""; public DateTime Fecha { get; set; } public string Usuario { get; set; } = ""; public string? Motivo { get; set; } }
public sealed class OrdenDetalle { public Orden Cabecera { get; set; } = new(); public List<LineaOrden> Lineas { get; set; } = []; public List<HistorialEstado> Historial { get; set; } = []; public PagoOut? Cobro { get; set; } }
public sealed class CambiarEstado { public string EstadoNuevo { get; set; } = ""; public string? Motivo { get; set; } }
public sealed class Dashboard { public int Registradas { get; set; } public int EnPreparacion { get; set; } public int Listas { get; set; } public int EntregadasHoy { get; set; } public int CanceladasHoy { get; set; } public int TotalHoy { get; set; } }
public sealed class ReporteFila { public DateTime Dia { get; set; } public string Estado { get; set; } = ""; public string TipoServicio { get; set; } = ""; public int Ordenes { get; set; } public int Unidades { get; set; } public decimal Total { get; set; } public bool Pagada { get; set; } }

public sealed class PagoIn { public string MetodoPago { get; set; } = "EFECTIVO"; public decimal MontoRecibido { get; set; } }
public sealed class PagoOut { public int IdCobro { get; set; } public int IdOrden { get; set; } public string MetodoPago { get; set; } = ""; public decimal Total { get; set; } public decimal MontoRecibido { get; set; } public decimal Cambio { get; set; } public DateTime Fecha { get; set; } public string Cajero { get; set; } = ""; }
