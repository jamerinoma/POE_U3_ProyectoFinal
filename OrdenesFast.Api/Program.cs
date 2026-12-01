using System.Data;
using Microsoft.Data.SqlClient;
using OrdenesFast.Api;
using OrdenesFast.Contracts;
using RepoDb;

GlobalConfiguration.Setup().UseSqlServer();
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<SqlStore>();
builder.Services.AddSingleton<Sesiones>();
var app = builder.Build();
app.Urls.Add("http://127.0.0.1:5187");
app.Use(async (ctx,next) =>
{
    try
    {
        if (ctx.Request.Path.StartsWithSegments("/api") &&
            ctx.Request.Path.Value is not "/api/auth/login" and not "/api/health")
        {
            var sesion = ctx.RequestServices.GetRequiredService<Sesiones>()
                .Obtener(ctx.Request.Headers.Authorization.ToString());
            if (sesion is null)
            {
                ctx.Response.StatusCode=401;
                await ctx.Response.WriteAsJsonAsync(new { error="La sesión expiró o no existe. Inicia sesión nuevamente." });
                return;
            }
            var db = ctx.RequestServices.GetRequiredService<SqlStore>();
            var active = db.One<UsuarioRow>("SELECT IdUsuario,Usuario,Nombre,Rol,ClaveHash,Activo,DebeCambiarClave FROM dbo.Usuarios WHERE IdUsuario=@Id",new {Id=sesion.IdUsuario});
            if (active is null || !active.Activo || active.Rol!=sesion.Rol)
            {
                ctx.RequestServices.GetRequiredService<Sesiones>().Revocar(sesion.IdUsuario);
                ctx.Response.StatusCode=401;
                await ctx.Response.WriteAsJsonAsync(new { error="El acceso fue revocado." });
                return;
            }
            if (active.DebeCambiarClave && !ctx.Request.Path.StartsWithSegments("/api/auth/password"))
            {
                ctx.Response.StatusCode=403;
                await ctx.Response.WriteAsJsonAsync(new { error="Debes cambiar la contraseña inicial antes de continuar." });
                return;
            }
            ctx.Items["OrdenesFastUser"] = sesion;
        }
        await next();
    }
    catch (SqlException ex)
    {
        app.Logger.LogError(ex,"Error SQL en {Path}",ctx.Request.Path);
        if (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = ex.Number is 2601 or 2627 ? 409 : 500;
            await ctx.Response.WriteAsJsonAsync(new { error=ex.Number is 2601 or 2627 ? "Ya existe un registro con esos datos." : "Error de base de datos. Verifica la conexión y los datos." });
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex,"Error en {Path}",ctx.Request.Path);
        if (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode=500;
            await ctx.Response.WriteAsJsonAsync(new { error="No se pudo completar la operación." });
        }
    }
});

app.MapGet("/api/health",()=>Results.Ok(new { Estado="En línea", Producto="OrdenesFast API" }));
app.MapPost("/api/auth/login",(LoginIn input,SqlStore db,Sesiones sesions) =>
{
    if (string.IsNullOrWhiteSpace(input.Usuario) || string.IsNullOrWhiteSpace(input.Clave))
        return RequestAuth.Invalid("Usuario y contraseña son obligatorios.");
    var u=db.One<UsuarioRow>("SELECT IdUsuario,Usuario,Nombre,Rol,ClaveHash,Activo,DebeCambiarClave FROM dbo.Usuarios WHERE Usuario=@Usuario",new {Usuario=input.Usuario.Trim()});
    if (u is null || !u.Activo || !SecretHash.Verify(input.Clave,u.ClaveHash))
        return RequestAuth.Invalid("Credenciales incorrectas.");
    return Results.Ok(new LoginOut{ Token=sesions.Crear(u),Usuario=u.Usuario,Nombre=u.Nombre,Rol=u.Rol,DebeCambiarClave=u.DebeCambiarClave });
});
app.MapPost("/api/auth/logout",(HttpContext ctx,Sesiones sesiones) =>
{
    sesiones.CerrarToken(ctx.Request.Headers.Authorization.ToString());
    return Results.Ok(new { mensaje="Sesión cerrada." });
});
app.MapPost("/api/auth/password",(ChangePasswordIn input,HttpContext ctx,SqlStore db,Sesiones sessions) =>
{
    var s=RequestAuth.User(ctx);
    var u=db.One<UsuarioRow>("SELECT IdUsuario,ClaveHash,Usuario,Nombre,Rol,Activo,DebeCambiarClave FROM dbo.Usuarios WHERE IdUsuario=@Id",new {Id=s.IdUsuario});
    if(u is null || !SecretHash.Verify(input.Actual,u.ClaveHash)) return RequestAuth.Invalid("La contraseña actual es incorrecta.");
    if(input.Nueva.Length<10 || input.Nueva.Length>128 || input.Nueva==input.Actual) return RequestAuth.Invalid("Usa una clave nueva de 10 a 128 caracteres.");
    db.Run("UPDATE dbo.Usuarios SET ClaveHash=@Hash,DebeCambiarClave=0 WHERE IdUsuario=@Id",new {Hash=SecretHash.Create(input.Nueva),Id=s.IdUsuario});
    sessions.Revocar(s.IdUsuario);
    return Results.Ok(new { mensaje="Contraseña actualizada. Inicia sesión otra vez." });
});
app.MapGet("/api/users",(HttpContext ctx,SqlStore db)=> RequestAuth.Has(ctx,"ADMIN")
 ? Results.Ok(db.List<UserOut>("SELECT IdUsuario,Usuario,Nombre,Rol,Activo,DebeCambiarClave FROM dbo.Usuarios ORDER BY Nombre")) : RequestAuth.Denied());
app.MapPost("/api/users",(UserSave input,HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"ADMIN")) return RequestAuth.Denied();
    if(!ValidRole(input.Rol) || input.Usuario.Trim().Length is <3 or >40 || input.Nombre.Trim().Length is <3 or >100 || input.Clave.Length is <10 or >128)
        return RequestAuth.Invalid("Revisa usuario (3-40), nombre (3-100), rol y clave (mínimo 10 caracteres).");
    db.Run("INSERT INTO dbo.Usuarios(Usuario,Nombre,Rol,ClaveHash) VALUES(@Usuario,@Nombre,@Rol,@Hash)", new {Usuario=input.Usuario.Trim(),Nombre=input.Nombre.Trim(),Rol=input.Rol,Hash=SecretHash.Create(input.Clave)});
    return Results.Ok(new { mensaje="Usuario registrado; debe cambiar su clave al entrar." });
});
app.MapPut("/api/users/{id:int}",(int id,UserEdit input,HttpContext ctx,SqlStore db,Sesiones sessions)=>
{
    if(!RequestAuth.Has(ctx,"ADMIN")) return RequestAuth.Denied();
    if(!ValidRole(input.Rol) || input.Nombre.Trim().Length is <3 or >100) return RequestAuth.Invalid("Nombre o rol inválido.");
    if(id==RequestAuth.User(ctx).IdUsuario && (!input.Activo || input.Rol!="ADMIN")) return RequestAuth.Invalid("No puedes desactivar ni quitar tu propio rol administrador.");
    var current=db.One<UsuarioRow>("SELECT IdUsuario,Usuario,Nombre,Rol,ClaveHash,Activo,DebeCambiarClave FROM dbo.Usuarios WHERE IdUsuario=@Id",new {Id=id});
    if(current is null) return Results.NotFound();
    if(current.Rol=="ADMIN" && (!input.Activo || input.Rol!="ADMIN") &&
       db.List<int>("SELECT COUNT(*) FROM dbo.Usuarios WHERE Rol='ADMIN' AND Activo=1")[0]<2)
        return RequestAuth.Invalid("Debe permanecer al menos un administrador activo.");
    db.Run("UPDATE dbo.Usuarios SET Nombre=@Nombre,Rol=@Rol,Activo=@Activo WHERE IdUsuario=@Id",new {Nombre=input.Nombre.Trim(),Rol=input.Rol,Activo=input.Activo,Id=id});
    sessions.Revocar(id);
    return Results.Ok(new { mensaje="Usuario actualizado." });
});

app.MapPost("/api/users/{id:int}/reset",(int id,UserReset input,HttpContext ctx,SqlStore db,Sesiones sessions)=>
{
    if(!RequestAuth.Has(ctx,"ADMIN")) return RequestAuth.Denied();
    if(input.ClaveTemporal.Length is <10 or >128) return RequestAuth.Invalid("La clave temporal debe tener de 10 a 128 caracteres.");
    var target=db.One<UsuarioRow>("SELECT IdUsuario,Usuario,Nombre,Rol,ClaveHash,Activo,DebeCambiarClave FROM dbo.Usuarios WHERE IdUsuario=@Id",new {Id=id});
    if(target is null) return Results.NotFound();
    db.Run("UPDATE dbo.Usuarios SET ClaveHash=@Hash,DebeCambiarClave=1 WHERE IdUsuario=@Id",new {Hash=SecretHash.Create(input.ClaveTemporal),Id=id});
    sessions.Revocar(id);
    return Results.Ok(new { mensaje="Clave restablecida. El usuario deberá cambiarla al ingresar." });
});

app.MapGet("/api/categories",(SqlStore db)=>Results.Ok(db.List<Categoria>("SELECT IdCategoria,Nombre,Activa FROM dbo.Categorias ORDER BY Nombre")));
app.MapPost("/api/categories",(CategoriaSave input,HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"ADMIN")) return RequestAuth.Denied();
    if(input.Nombre.Trim().Length is <2 or >80) return RequestAuth.Invalid("Categoría entre 2 y 80 caracteres.");
    db.Run("INSERT INTO dbo.Categorias(Nombre,Activa) VALUES(@Nombre,@Activa)",new {Nombre=input.Nombre.Trim(),input.Activa});
    return Results.Ok(new { mensaje="Categoría creada." });
});
app.MapPut("/api/categories/{id:int}",(int id,CategoriaSave input,HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"ADMIN")) return RequestAuth.Denied();
    if(input.Nombre.Trim().Length is <2 or >80) return RequestAuth.Invalid("Categoría entre 2 y 80 caracteres.");
    int n=db.Run("UPDATE dbo.Categorias SET Nombre=@Nombre,Activa=@Activa WHERE IdCategoria=@Id",new {Nombre=input.Nombre.Trim(),input.Activa,Id=id});
    return n>0?Results.Ok(new { mensaje="Categoría actualizada." }):Results.NotFound();
});
app.MapGet("/api/products",(SqlStore db)=>Results.Ok(db.List<Producto>("""
    SELECT p.IdProducto,p.IdCategoria,c.Nombre AS Categoria,p.Nombre,p.PrecioReferencia,p.Activo
    FROM dbo.Productos p INNER JOIN dbo.Categorias c ON c.IdCategoria=p.IdCategoria ORDER BY c.Nombre,p.Nombre
    """)));
app.MapPost("/api/products",(ProductoSave input,HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"ADMIN")) return RequestAuth.Denied();
    if(input.Nombre.Trim().Length is <2 or >100 || input.PrecioReferencia < 0 || input.PrecioReferencia>9999999 || input.IdCategoria<1)
        return RequestAuth.Invalid("Datos del producto inválidos.");
    db.Run("INSERT INTO dbo.Productos(IdCategoria,Nombre,PrecioReferencia,Activo) VALUES(@IdCategoria,@Nombre,@PrecioReferencia,@Activo)",new {input.IdCategoria,Nombre=input.Nombre.Trim(),input.PrecioReferencia,input.Activo});
    return Results.Ok(new { mensaje="Producto creado." });
});
app.MapPut("/api/products/{id:int}",(int id,ProductoSave input,HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"ADMIN")) return RequestAuth.Denied();
    if(input.Nombre.Trim().Length is <2 or >100 || input.PrecioReferencia<0 || input.PrecioReferencia>9999999 || input.IdCategoria<1)
        return RequestAuth.Invalid("Datos del producto inválidos.");
    int count=db.Run("UPDATE dbo.Productos SET IdCategoria=@IdCategoria,Nombre=@Nombre,PrecioReferencia=@PrecioReferencia,Activo=@Activo WHERE IdProducto=@Id",new {input.IdCategoria,Nombre=input.Nombre.Trim(),input.PrecioReferencia,input.Activo,Id=id});
    return count>0?Results.Ok(new { mensaje="Producto actualizado." }):Results.NotFound();
});

app.MapGet("/api/dashboard",(SqlStore db)=>Results.Ok(db.One<Dashboard>("""
   SELECT
    (SELECT COUNT(*) FROM dbo.Ordenes WHERE Estado='REGISTRADA') AS Registradas,
    (SELECT COUNT(*) FROM dbo.Ordenes WHERE Estado='EN_PREPARACION') AS EnPreparacion,
    (SELECT COUNT(*) FROM dbo.Ordenes WHERE Estado='LISTA') AS Listas,
    (SELECT COUNT(*) FROM dbo.Ordenes WHERE Estado='ENTREGADA' AND Fecha>=CONVERT(date,GETDATE()) AND Fecha<DATEADD(day,1,CONVERT(date,GETDATE()))) AS EntregadasHoy,
    (SELECT COUNT(*) FROM dbo.Ordenes WHERE Estado='CANCELADA' AND Fecha>=CONVERT(date,GETDATE()) AND Fecha<DATEADD(day,1,CONVERT(date,GETDATE()))) AS CanceladasHoy,
    (SELECT COUNT(*) FROM dbo.Ordenes WHERE Fecha>=CONVERT(date,GETDATE()) AND Fecha<DATEADD(day,1,CONVERT(date,GETDATE()))) AS TotalHoy
   """)));

const string ordenSelect="""
    SELECT o.IdOrden,o.Fecha,o.Estado,o.TipoServicio,o.NumeroMesa,o.ClienteNombre,o.ClienteTelefono,o.ObservacionGeneral,
      u.Nombre AS CreadoPor,(SELECT COUNT(*) FROM dbo.OrdenDetalles d WHERE d.IdOrden=o.IdOrden) AS Productos,
      (SELECT COALESCE(SUM(d.Cantidad),0) FROM dbo.OrdenDetalles d WHERE d.IdOrden=o.IdOrden) AS Unidades,
      (SELECT COALESCE(SUM(d.Cantidad*d.PrecioUnitario),0) FROM dbo.OrdenDetalles d WHERE d.IdOrden=o.IdOrden) AS Total,
      CAST(CASE WHEN EXISTS(SELECT 1 FROM dbo.Cobros c WHERE c.IdOrden=o.IdOrden) THEN 1 ELSE 0 END AS BIT) AS Pagada
    FROM dbo.Ordenes o JOIN dbo.Usuarios u ON o.IdUsuarioCreacion=u.IdUsuario
    """;
app.MapGet("/api/orders",(string? estado,string? buscar,HttpContext ctx,SqlStore db)=>
{
    if(!string.IsNullOrWhiteSpace(estado) && !ValidState(estado)) return RequestAuth.Invalid("Estado inválido.");
    string term=(buscar??"").Trim(); if(term.Length>80) return RequestAuth.Invalid("El filtro es demasiado extenso.");
    var session=RequestAuth.User(ctx);
    var list=db.List<Orden>(ordenSelect+" WHERE (@Estado='' OR o.Estado=@Estado) AND (@Buscar='' OR CAST(o.IdOrden AS VARCHAR(20)) LIKE '%'+@Buscar+'%' OR ISNULL(o.ClienteNombre,'') LIKE '%'+@Buscar+'%') AND (@Rol='ADMIN' OR (@Rol='MESERO' AND o.IdUsuarioCreacion=@Actor) OR (@Rol='COCINA' AND o.Estado IN ('REGISTRADA','EN_PREPARACION','LISTA')) OR (@Rol='CAJERO')) ORDER BY o.Fecha DESC,o.IdOrden DESC OFFSET 0 ROWS FETCH NEXT 500 ROWS ONLY",new {Estado=estado??"",Buscar=term,Rol=session.Rol,Actor=session.IdUsuario});
    return Results.Ok(list);
});
app.MapGet("/api/orders/{id:int}",(int id,HttpContext ctx,SqlStore db)=>
{
    var session=RequestAuth.User(ctx);
    var ord=db.One<Orden>(ordenSelect+" WHERE o.IdOrden=@Id AND (@Rol='ADMIN' OR (@Rol='MESERO' AND o.IdUsuarioCreacion=@Actor) OR (@Rol='COCINA' AND o.Estado IN ('REGISTRADA','EN_PREPARACION','LISTA')) OR (@Rol='CAJERO'))",new {Id=id,Rol=session.Rol,Actor=session.IdUsuario});
    if(ord is null) return Results.NotFound();
    return Results.Ok(new OrdenDetalle {
        Cabecera=ord,
        Lineas=db.List<LineaOrden>("SELECT IdDetalle,ProductoNombre AS Producto,Cantidad,Observacion,PrecioUnitario,CAST(Cantidad*PrecioUnitario AS DECIMAL(12,2)) AS Importe FROM dbo.OrdenDetalles WHERE IdOrden=@Id ORDER BY IdDetalle",new {Id=id}),
        Cobro=db.One<PagoOut>("SELECT c.IdCobro,c.IdOrden,c.MetodoPago,c.Total,c.MontoRecibido,c.Cambio,c.Fecha,u.Nombre AS Cajero FROM dbo.Cobros c JOIN dbo.Usuarios u ON u.IdUsuario=c.IdUsuarioCajero WHERE c.IdOrden=@Id",new {Id=id}),
        Historial=db.List<HistorialEstado>("SELECT h.IdHistorial,h.EstadoAnterior,h.EstadoNuevo,h.Fecha,u.Nombre AS Usuario,h.Motivo FROM dbo.HistorialEstados h JOIN dbo.Usuarios u ON h.IdUsuario=u.IdUsuario WHERE h.IdOrden=@Id ORDER BY h.IdHistorial DESC",new {Id=id})
    });
});
app.MapPost("/api/orders",(OrdenNueva input,HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"MESERO")) return RequestAuth.Denied();
    if(input.TipoServicio is not "MESA" and not "PARA_LLEVAR") return RequestAuth.Invalid("Selecciona Mesa o Para llevar.");
    if((input.TipoServicio=="MESA" && (input.NumeroMesa is null or <1 or >999)) || (input.TipoServicio=="PARA_LLEVAR" && input.NumeroMesa is not null))
        return RequestAuth.Invalid("El número de mesa debe indicarse solo para servicio en mesa.");
    if(input.Lineas is null || input.Lineas.Count is <1 or >50) return RequestAuth.Invalid("La orden debe tener de 1 a 50 renglones.");
    if(input.Lineas.Any(l=>l.IdProducto<1 || l.Cantidad is <1 or >99 || (l.Observacion?.Length??0)>250)) return RequestAuth.Invalid("Producto, cantidad u observación no válidos.");
    if((input.ClienteNombre?.Length??0)>100 || (input.ClienteTelefono?.Length??0)>25 || (input.ObservacionGeneral?.Length??0)>300)
        return RequestAuth.Invalid("Un dato de cliente u observación es demasiado extenso.");
    using var c=db.Open(); using var tx=c.BeginTransaction(IsolationLevel.ReadCommitted);
    try
    {
        var id=ScalarInt(c,tx,"""
            INSERT INTO dbo.Ordenes(TipoServicio,NumeroMesa,ClienteNombre,ClienteTelefono,ObservacionGeneral,IdUsuarioCreacion)
            VALUES(@Tipo,@Mesa,@Cliente,@Telefono,@Nota,@Usuario); SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,new {Tipo=input.TipoServicio,Mesa=input.NumeroMesa,Cliente=TrimOrNull(input.ClienteNombre),Telefono=TrimOrNull(input.ClienteTelefono),Nota=TrimOrNull(input.ObservacionGeneral),Usuario=RequestAuth.User(ctx).IdUsuario});
        foreach(var line in input.Lineas)
        {
            string producto;
            decimal precio;
            using(var cmd=Cmd(c,tx,"SELECT p.Nombre,p.PrecioReferencia FROM dbo.Productos p JOIN dbo.Categorias cat ON cat.IdCategoria=p.IdCategoria WHERE p.IdProducto=@Id AND p.Activo=1 AND cat.Activa=1",new {Id=line.IdProducto}))
            {
                using var reader=cmd.ExecuteReader();
                if(!reader.Read()) {reader.Close();tx.Rollback();return RequestAuth.Invalid("La orden contiene un producto inexistente o inactivo. Actualiza el catálogo.");}
                producto=reader.GetString(0);
                precio=reader.GetDecimal(1);
            }
            Execute(c,tx,"INSERT INTO dbo.OrdenDetalles(IdOrden,IdProducto,ProductoNombre,Cantidad,Observacion,PrecioUnitario) VALUES(@Orden,@Producto,@Nombre,@Cantidad,@Nota,@Precio)",
                new {Orden=id,Producto=line.IdProducto,Nombre=producto,Cantidad=line.Cantidad,Nota=TrimOrNull(line.Observacion),Precio=precio});
        }
        Execute(c,tx,"INSERT INTO dbo.HistorialEstados(IdOrden,EstadoAnterior,EstadoNuevo,IdUsuario,Motivo) VALUES(@Id,NULL,'REGISTRADA',@Usuario,N'Creación de orden')",new {Id=id,Usuario=RequestAuth.User(ctx).IdUsuario});
        tx.Commit(); return Results.Created($"/api/orders/{id}",new { idOrden=id });
    }
    catch { tx.Rollback(); throw; }
});
app.MapPost("/api/orders/{id:int}/status",(int id,CambiarEstado input,HttpContext ctx,SqlStore db)=>
{
    if(!ValidState(input.EstadoNuevo) || input.EstadoNuevo=="REGISTRADA") return RequestAuth.Invalid("Estado de destino inválido.");
    if((input.Motivo?.Length??0)>250) return RequestAuth.Invalid("Motivo demasiado extenso.");
    if(input.EstadoNuevo=="CANCELADA" && string.IsNullOrWhiteSpace(input.Motivo))
        return RequestAuth.Invalid("Debes indicar un motivo de cancelación.");
    using var c=db.Open(); using var tx=c.BeginTransaction(IsolationLevel.ReadCommitted);
    try
    {
        var previo=ScalarText(c,tx,"SELECT Estado FROM dbo.Ordenes WITH(UPDLOCK,ROWLOCK) WHERE IdOrden=@Id",new {Id=id});
        if(previo is null) {tx.Rollback();return Results.NotFound();}
        if(!ValidTransition(previo,input.EstadoNuevo)) {tx.Rollback();return RequestAuth.Invalid("Transición no permitida desde el estado actual.");}
        if(!RoleCanTransition(RequestAuth.User(ctx).Rol,previo,input.EstadoNuevo)) {tx.Rollback();return RequestAuth.Denied();}
        if(RequestAuth.User(ctx).Rol=="MESERO" && ScalarInt(c,tx,"SELECT COUNT(*) FROM dbo.Ordenes WHERE IdOrden=@Id AND IdUsuarioCreacion=@Usuario",new {Id=id,Usuario=RequestAuth.User(ctx).IdUsuario})==0) {tx.Rollback();return RequestAuth.Denied();}
        Execute(c,tx,"UPDATE dbo.Ordenes SET Estado=@Nuevo WHERE IdOrden=@Id AND Estado=@Anterior",new {Nuevo=input.EstadoNuevo,Id=id,Anterior=previo});
        Execute(c,tx,"INSERT INTO dbo.HistorialEstados(IdOrden,EstadoAnterior,EstadoNuevo,IdUsuario,Motivo) VALUES(@Id,@Anterior,@Nuevo,@UserId,@Motivo)",new {Id=id,Anterior=previo,Nuevo=input.EstadoNuevo,UserId=RequestAuth.User(ctx).IdUsuario,Motivo=TrimOrNull(input.Motivo)});
        tx.Commit();return Results.Ok(new { mensaje="Estado actualizado.",estado=input.EstadoNuevo });
    }
    catch {tx.Rollback();throw;}
});
app.MapGet("/api/kitchen/queue",(HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"COCINA")) return RequestAuth.Denied();
    var data=db.List<Orden>(ordenSelect+" WHERE o.Estado IN ('REGISTRADA','EN_PREPARACION','LISTA') ORDER BY CASE o.Estado WHEN 'REGISTRADA' THEN 0 WHEN 'EN_PREPARACION' THEN 1 ELSE 2 END,o.Fecha,o.IdOrden");
    return Results.Ok(data);
});
app.MapGet("/api/caja/queue",(HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"CAJERO")) return RequestAuth.Denied();
    var data=db.List<Orden>(ordenSelect+" WHERE o.Estado<>'CANCELADA' ORDER BY CASE o.Estado WHEN 'LISTA' THEN 0 WHEN 'EN_PREPARACION' THEN 1 WHEN 'REGISTRADA' THEN 2 ELSE 3 END,o.Fecha DESC,o.IdOrden DESC OFFSET 0 ROWS FETCH NEXT 500 ROWS ONLY");
    return Results.Ok(data);
});
app.MapPost("/api/caja/orders/{id:int}/pay",(int id,PagoIn input,HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"CAJERO")) return RequestAuth.Denied();
    if(input.MetodoPago is not "EFECTIVO" and not "TARJETA") return RequestAuth.Invalid("Selecciona efectivo o tarjeta.");
    if(input.MontoRecibido<0 || input.MontoRecibido>9999999.99m || decimal.Round(input.MontoRecibido,2)!=input.MontoRecibido)
        return RequestAuth.Invalid("El importe recibido debe ser positivo y tener como máximo dos decimales.");
    using var c=db.Open();using var tx=c.BeginTransaction(IsolationLevel.ReadCommitted);
    try
    {
        var estado=ScalarText(c,tx,"SELECT Estado FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE IdOrden=@Id",new {Id=id});
        if(estado is null){tx.Rollback();return Results.NotFound();}
        if(estado!="LISTA"){tx.Rollback();return RequestAuth.Invalid("Solo se puede cobrar una orden lista. Consulta el detalle mientras está en proceso.");}
        if(ScalarInt(c,tx,"SELECT COUNT(*) FROM dbo.Cobros WHERE IdOrden=@Id",new {Id=id})!=0)
        {tx.Rollback();return RequestAuth.Invalid("Esta orden ya tiene un cobro registrado.");}
        decimal total;
        using(var cmd=Cmd(c,tx,"SELECT COALESCE(SUM(CAST(Cantidad AS DECIMAL(12,2))*PrecioUnitario),0) FROM dbo.OrdenDetalles WHERE IdOrden=@Id",new {Id=id}))
            total=Convert.ToDecimal(cmd.ExecuteScalar());
        if(input.MontoRecibido<total){tx.Rollback();return RequestAuth.Invalid($"El pago recibido es menor que el total de ${total:0.00}.");}
        if(input.MetodoPago=="TARJETA" && input.MontoRecibido!=total){tx.Rollback();return RequestAuth.Invalid("Para tarjeta, el importe debe coincidir con el total.");}
        var cambio=input.MontoRecibido-total;
        int cajero=RequestAuth.User(ctx).IdUsuario;
        var cobroId=ScalarInt(c,tx,"""
            INSERT INTO dbo.Cobros(IdOrden,IdUsuarioCajero,MetodoPago,Total,MontoRecibido,Cambio)
            VALUES(@Id,@Cajero,@Metodo,@Total,@Recibido,@Cambio);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,new {Id=id,Cajero=cajero,Metodo=input.MetodoPago,Total=total,Recibido=input.MontoRecibido,Cambio=cambio});
        Execute(c,tx,"UPDATE dbo.Ordenes SET Estado='ENTREGADA' WHERE IdOrden=@Id AND Estado='LISTA'",new {Id=id});
        Execute(c,tx,"INSERT INTO dbo.HistorialEstados(IdOrden,EstadoAnterior,EstadoNuevo,IdUsuario,Motivo) VALUES(@Id,'LISTA','ENTREGADA',@Usuario,N'Cuenta cancelada en Caja')",new {Id=id,Usuario=cajero});
        tx.Commit();
        return Results.Ok(new { IdCobro=cobroId,IdOrden=id,MetodoPago=input.MetodoPago,Total=total,MontoRecibido=input.MontoRecibido,Cambio=cambio,Mensaje="Cuenta cancelada. Orden entregada." });
    }
    catch{tx.Rollback();throw;}
});
app.MapGet("/api/caja/resumen",(HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"CAJERO")) return RequestAuth.Denied();
    return Results.Ok(new {
        Pendientes=db.List<int>("SELECT COUNT(*) FROM dbo.Ordenes WHERE Estado='LISTA'").First(),
        EntregadasHoy=db.List<int>("SELECT COUNT(*) FROM dbo.Ordenes WHERE Estado='ENTREGADA' AND Fecha >= CONVERT(date,GETDATE()) AND Fecha < DATEADD(day,1,CONVERT(date,GETDATE()))").First()
    });
});
app.MapGet("/api/reports/orders",(DateOnly? desde,DateOnly? hasta,HttpContext ctx,SqlStore db)=>
{
    if(!RequestAuth.Has(ctx,"ADMIN")) return RequestAuth.Denied();
    var from=desde??DateOnly.FromDateTime(DateTime.Today.AddDays(-6));
    var to=hasta??DateOnly.FromDateTime(DateTime.Today);
    if(from>to || to.DayNumber-from.DayNumber>365) return RequestAuth.Invalid("El rango debe ser de 0 a 365 días.");
    return Results.Ok(db.List<ReporteFila>("""
       SELECT CAST(o.Fecha AS date) AS Dia,o.Estado,o.TipoServicio,COUNT(*) AS Ordenes,COALESCE(SUM(s.Unidades),0) AS Unidades
       FROM dbo.Ordenes o
       CROSS APPLY (SELECT COALESCE(SUM(d.Cantidad),0) AS Unidades FROM dbo.OrdenDetalles d WHERE d.IdOrden=o.IdOrden) s
       WHERE o.Fecha>=@Desde AND o.Fecha<DATEADD(day,1,@Hasta)
       GROUP BY CAST(o.Fecha AS date),o.Estado,o.TipoServicio ORDER BY Dia DESC,o.Estado,o.TipoServicio
       """,new {Desde=from.ToDateTime(TimeOnly.MinValue),Hasta=to.ToDateTime(TimeOnly.MinValue)}));
});
app.Run();

static bool ValidRole(string value)=>value is "ADMIN" or "MESERO" or "COCINA" or "CAJERO";
static bool ValidState(string value)=>value is "REGISTRADA" or "EN_PREPARACION" or "LISTA" or "ENTREGADA" or "CANCELADA";
static bool ValidTransition(string old,string next)=> (old,next) switch
{
    ("REGISTRADA","EN_PREPARACION")=>true,("REGISTRADA","CANCELADA")=>true,
    ("EN_PREPARACION","LISTA")=>true,
    ("LISTA","ENTREGADA")=>true,_=>false
};
static bool RoleCanTransition(string role,string old,string next)
{
    if(role=="COCINA") return (old=="REGISTRADA" && next=="EN_PREPARACION") || (old=="EN_PREPARACION" && next=="LISTA");
    if(role=="MESERO") return old=="REGISTRADA" && next=="CANCELADA";
    if(role=="CAJERO") return false;
    return false;
}
static string? TrimOrNull(string? value)=>string.IsNullOrWhiteSpace(value)?null:value.Trim();
static SqlCommand Cmd(SqlConnection c,SqlTransaction tx,string sql,object? args)
{
    var cmd=new SqlCommand(sql,c,tx);
    if(args is not null)
    foreach(var p in args.GetType().GetProperties())cmd.Parameters.AddWithValue("@"+p.Name,p.GetValue(args)??DBNull.Value);
    return cmd;
}
static int ScalarInt(SqlConnection c,SqlTransaction tx,string sql,object? a)
{
    using var cmd=Cmd(c,tx,sql,a);return Convert.ToInt32(cmd.ExecuteScalar());
}
static string? ScalarText(SqlConnection c,SqlTransaction tx,string sql,object? a)
{
    using var cmd=Cmd(c,tx,sql,a);var val=cmd.ExecuteScalar(); return val is null or DBNull?null:Convert.ToString(val);
}
static int Execute(SqlConnection c,SqlTransaction tx,string sql,object? a)
{
    using var cmd=Cmd(c,tx,sql,a);return cmd.ExecuteNonQuery();
}
