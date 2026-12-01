using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using OrdenesFast.Contracts;
using RepoDb;

namespace OrdenesFast.Api;

public sealed class SqlStore(IConfiguration config)
{
    private readonly string _connection = Build(config);
    private static string Build(IConfiguration c)
    {
        var password = c["SqlServer:Password"];
        if (string.IsNullOrWhiteSpace(password) || password=="COLOCA_AQUI_TU_CLAVE_SQL")
            throw new InvalidOperationException("Configura SqlServer:Password en OrdenesFast.Api/appsettings.json.");
        return new SqlConnectionStringBuilder
        {
            DataSource = c["SqlServer:Server"] ?? @"jm\SQLEXPRESS",
            InitialCatalog = c["SqlServer:Database"] ?? "OrdenesFastDB",
            UserID = c["SqlServer:User"] ?? "jaime_user",
            Password = password,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = c.GetValue("SqlServer:TrustServerCertificate", true),
            ConnectTimeout = 8,
            PersistSecurityInfo = false
        }.ConnectionString;
    }
    public SqlConnection Open() { var c = new SqlConnection(_connection); c.Open(); return c; }
    public List<T> List<T>(string sql, object? args = null)
    {
        using var c = Open();
        return c.ExecuteQuery<T>(sql, args!).ToList();
    }
    public T? One<T>(string sql, object? args = null) where T : class => List<T>(sql, args).FirstOrDefault();
    public int Run(string sql, object? args = null)
    {
        using var c = Open();
        return c.ExecuteNonQuery(sql, args!);
    }
}

public static class SecretHash
{
    public static string Create(string raw)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var derived = Rfc2898DeriveBytes.Pbkdf2(raw, salt, 210_000, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2:210000:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(derived)}";
    }
    public static bool Verify(string raw, string stored)
    {
        try
        {
            var parts = stored.Split(':');
            if (parts.Length != 4 || parts[0] != "pbkdf2") return false;
            if (!int.TryParse(parts[1], out int rounds) || rounds < 100_000 || rounds > 1_000_000) return false;
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var got = Rfc2898DeriveBytes.Pbkdf2(raw, salt, rounds, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(expected, got);
        }
        catch { return false; }
    }
}

public sealed class UsuarioRow
{
    public int IdUsuario { get; set; }
    public string Usuario { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Rol { get; set; } = "";
    public string ClaveHash { get; set; } = "";
    public bool Activo { get; set; }
    public bool DebeCambiarClave { get; set; }
}
public sealed class Sesion
{
    public int IdUsuario { get; init; }
    public string Usuario { get; init; } = "";
    public string Nombre { get; init; } = "";
    public string Rol { get; init; } = "";
    public DateTime Vence { get; init; }
    public bool DebeCambiarClave { get; init; }
}
public sealed class Sesiones
{
    private readonly ConcurrentDictionary<string, Sesion> _items = new();
    public string Crear(UsuarioRow user)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _items[token] = new Sesion { IdUsuario = user.IdUsuario, Usuario=user.Usuario, Nombre=user.Nombre,
            Rol=user.Rol, DebeCambiarClave=user.DebeCambiarClave, Vence=DateTime.UtcNow.AddHours(8) };
        return token;
    }
    public Sesion? Obtener(string? bearer)
    {
        if (string.IsNullOrWhiteSpace(bearer) || !bearer.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase)) return null;
        var token = bearer[7..].Trim();
        if (!_items.TryGetValue(token,out var user)) return null;
        if (user.Vence > DateTime.UtcNow) return user;
        _items.TryRemove(token,out _);
        return null;
    }
    public void CerrarToken(string? bearer)
    {
        if (string.IsNullOrWhiteSpace(bearer) || !bearer.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase)) return;
        _items.TryRemove(bearer[7..].Trim(), out _);
    }
    public void Revocar(int userId)
    {
        foreach(var pair in _items)
            if (pair.Value.IdUsuario==userId) _items.TryRemove(pair.Key,out _);
    }
}

public static class RequestAuth
{
    public static Sesion User(HttpContext ctx) => (Sesion)ctx.Items["OrdenesFastUser"]!;
    public static bool Has(HttpContext ctx,params string[] roles) => roles.Contains(User(ctx).Rol);
    public static IResult Denied() => Results.Json(new { error="No tienes permisos para esta operación." },statusCode:403);
    public static IResult Invalid(string error) => Results.BadRequest(new { error });
}
