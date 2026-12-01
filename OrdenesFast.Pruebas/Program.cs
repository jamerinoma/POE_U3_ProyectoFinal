using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using OrdenesFast.Contracts;

var baseUrl="http://127.0.0.1:5187/";
var accounts=new Dictionary<string,(string User,string Password)>
{
    ["ADMIN"]=("admin",Environment.GetEnvironmentVariable("ORDENESFAST_ADMIN_TEST_PASSWORD")??"2026"),
    ["MESERO"]=("mesero",Environment.GetEnvironmentVariable("ORDENESFAST_MESERO_TEST_PASSWORD")??"2026"),
    ["COCINA"]=("cocina",Environment.GetEnvironmentVariable("ORDENESFAST_COCINA_TEST_PASSWORD")??"2026"),
    ["CAJERO"]=("cajero",Environment.GetEnvironmentVariable("ORDENESFAST_CAJERO_TEST_PASSWORD")??"2026")
};
var clients=new Dictionary<string,HttpClient>();
try
{
    foreach(var (rol,credential) in accounts)
    {
        var client=new HttpClient{BaseAddress=new Uri(baseUrl),Timeout=TimeSpan.FromSeconds(25)};
        using var response=await client.PostAsJsonAsync("api/auth/login",new LoginIn{Usuario=credential.User,Clave=credential.Password});
        if(!response.IsSuccessStatusCode)
        {
            Console.Error.WriteLine($"No se pudo iniciar sesión con {credential.User}. Ejecuta SQL/02_Usuarios_Demo.sql o actualiza las credenciales de prueba.");
            client.Dispose();return 2;
        }
        var user=await response.Content.ReadFromJsonAsync<LoginOut>();
        if(user is null || user.Rol!=rol || user.DebeCambiarClave)
        {
            Console.Error.WriteLine($"La cuenta {credential.User} no tiene el rol esperado o requiere cambio de contraseña.");
            client.Dispose();return 3;
        }
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",user.Token);
        clients.Add(rol,client);
    }
    var mesero=clients["MESERO"];
    var cocina=clients["COCINA"];
    var cajero=clients["CAJERO"];
    var admin=clients["ADMIN"];
    var products=await mesero.GetFromJsonAsync<List<Producto>>("api/products")??[];
    var categories=await mesero.GetFromJsonAsync<List<Categoria>>("api/categories")??[];
    var active=products.FirstOrDefault(p=>p.Activo && categories.Any(c=>c.IdCategoria==p.IdCategoria&&c.Activa));
    if(active is null)
    {
        Console.Error.WriteLine("Ejecuta SQL/01_Datos_Catalogo.sql antes de las pruebas.");return 4;
    }
    int orderId=0;
    var results=new List<(string Code,string Name,bool Pass)>();
    async Task Check(string code,string label,Func<Task<bool>> action)
    {
        bool success=false;
        try{success=await action();}
        catch(Exception ex){Console.Error.WriteLine($"{code}: {ex.Message}");}
        results.Add((code,label,success));
        Console.WriteLine($"{code} | {(success?"APROBADO":"FALLIDO")} | {label}");
    }
    await Check("CP-01","Registro válido por Mesero",async()=>
    {
        var order=new OrdenNueva{TipoServicio="PARA_LLEVAR",ClienteNombre="PRUEBA ACADÉMICA",
            ObservacionGeneral="Orden simulada - validación funcional",
            Lineas=[new LineaNueva{IdProducto=active.IdProducto,Cantidad=2,Observacion="Sin condimentos"}]};
        using var response=await mesero.PostAsJsonAsync("api/orders",order);
        if(response.StatusCode!=HttpStatusCode.Created)return false;
        var data=await response.Content.ReadFromJsonAsync<Created>();
        orderId=data?.IdOrden??0;
        return orderId>0;
    });
    await Check("CP-02","Cantidad negativa rechazada",async()=>
    {
        var input=new OrdenNueva{TipoServicio="PARA_LLEVAR",Lineas=[new LineaNueva{IdProducto=active.IdProducto,Cantidad=-1}]};
        using var response=await mesero.PostAsJsonAsync("api/orders",input);
        return response.StatusCode==HttpStatusCode.BadRequest;
    });
    await Check("CP-03","Orden sin productos rechazada",async()=>
    {
        using var response=await mesero.PostAsJsonAsync("api/orders",new OrdenNueva{TipoServicio="PARA_LLEVAR"});
        return response.StatusCode==HttpStatusCode.BadRequest;
    });
    await Check("CP-04","Persistencia del detalle",async()=>
    {
        if(orderId==0)return false;
        var detail=await mesero.GetFromJsonAsync<OrdenDetalle>($"api/orders/{orderId}");
        return detail is not null && detail.Lineas.Count==1 && detail.Lineas[0].Cantidad==2 && detail.Lineas[0].Observacion=="Sin condimentos";
    });
    await Check("CP-05","Consulta por número y estado",async()=>
    {
        if(orderId==0)return false;
        var rows=await mesero.GetFromJsonAsync<List<Orden>>($"api/orders?buscar={orderId}&estado=REGISTRADA");
        return rows?.Any(o=>o.IdOrden==orderId)??false;
    });
    await Check("RL-01","Mesero no puede ingresar a Caja",async()=>
    {
        using var response=await mesero.GetAsync("api/caja/queue");
        return response.StatusCode==HttpStatusCode.Forbidden;
    });
    await Check("RL-02","Administrador no puede ingresar a Caja",async()=>
    {
        using var response=await admin.GetAsync("api/caja/queue");
        return response.StatusCode==HttpStatusCode.Forbidden;
    });
    await Check("RL-03","Cocina no puede registrar órdenes",async()=>
    {
        var input=new OrdenNueva{TipoServicio="PARA_LLEVAR",Lineas=[new LineaNueva{IdProducto=active.IdProducto,Cantidad=1}]};
        using var response=await cocina.PostAsJsonAsync("api/orders",input);
        return response.StatusCode==HttpStatusCode.Forbidden;
    });
    await Check("CP-06","Mesero → Cocina → Caja con historial",async()=>
    {
        if(orderId==0)return false;
        foreach(var state in new[]{"EN_PREPARACION","LISTA"})
        {
            using var response=await cocina.PostAsJsonAsync($"api/orders/{orderId}/status",new CambiarEstado{EstadoNuevo=state});
            if(!response.IsSuccessStatusCode)return false;
        }
        using(var direct=await cajero.PostAsJsonAsync($"api/orders/{orderId}/status",new CambiarEstado{EstadoNuevo="ENTREGADA"}))
            if(direct.StatusCode!=HttpStatusCode.Forbidden)return false;
        using(var paid=await cajero.PostAsJsonAsync($"api/caja/orders/{orderId}/pay",new PagoIn{MetodoPago="EFECTIVO",MontoRecibido=2*active.PrecioReferencia+5m}))
            if(!paid.IsSuccessStatusCode)return false;
        var detail=await mesero.GetFromJsonAsync<OrdenDetalle>($"api/orders/{orderId}");
        return detail?.Cabecera.Estado=="ENTREGADA" && detail.Historial.Count==4
            && detail.Cobro?.Total==2*active.PrecioReferencia && detail.Cobro.Cambio==5m;
    });
    await Check("CP-07","Transición inválida rechazada",async()=>
    {
        if(orderId==0)return false;
        using var response=await cajero.PostAsJsonAsync($"api/orders/{orderId}/status",new CambiarEstado{EstadoNuevo="EN_PREPARACION"});
        return response.StatusCode==HttpStatusCode.BadRequest;
    });
    await Check("CP-08","Cobro duplicado rechazado",async()=>
    {
        if(orderId==0)return false;
        using var response=await cajero.PostAsJsonAsync($"api/caja/orders/{orderId}/pay",new PagoIn{MetodoPago="TARJETA",MontoRecibido=2*active.PrecioReferencia});
        return response.StatusCode==HttpStatusCode.BadRequest;
    });
    await Check("RL-05","Administrador no puede confirmar pagos",async()=>
    {
        if(orderId==0)return false;
        using var response=await admin.PostAsJsonAsync($"api/caja/orders/{orderId}/pay",new PagoIn{MetodoPago="TARJETA",MontoRecibido=2*active.PrecioReferencia});
        return response.StatusCode==HttpStatusCode.Forbidden;
    });
    await Check("RL-04","Cajero no puede registrar nuevas órdenes",async()=>
    {
        var input=new OrdenNueva{TipoServicio="PARA_LLEVAR",Lineas=[new LineaNueva{IdProducto=active.IdProducto,Cantidad=1}]};
        using var response=await cajero.PostAsJsonAsync("api/orders",input);
        return response.StatusCode==HttpStatusCode.Forbidden;
    });
    var now=DateTime.Now;
    var folder=Path.Combine(Environment.CurrentDirectory,"Evidencias");
    Directory.CreateDirectory(folder);
    var path=Path.Combine(folder,$"OrdenesFast_Pruebas_{now:yyyyMMdd_HHmmss}.csv");
    static string Escape(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
    var csv=new List<string>{"Codigo,Descripcion,Resultado,OrdenSimulada,Fecha"};
    csv.AddRange(results.Select(x=>$"{x.Code},{Escape(x.Name)},{(x.Pass?"APROBADO":"FALLIDO")},{orderId},{now:yyyy-MM-dd HH:mm:ss}"));
    await File.WriteAllLinesAsync(path,csv);
    Console.WriteLine($"\n{results.Count(x=>x.Pass)} / {results.Count} pruebas satisfactorias. Evidencia: {path}");
    return results.All(x=>x.Pass)?0:1;
}
finally
{
    foreach(var client in clients.Values)client.Dispose();
}

public sealed class Created { public int IdOrden { get; set; } }
