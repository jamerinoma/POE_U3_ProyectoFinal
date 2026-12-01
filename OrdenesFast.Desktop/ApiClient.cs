using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class ApiClient
{
    private readonly HttpClient _client;
    public LoginOut? Sesion { get; private set; }
    public ApiClient()
    {
        string file=Path.Combine(AppContext.BaseDirectory,"api.json");
        string url="http://127.0.0.1:5187/";
        if(File.Exists(file))
        {
            using var json=JsonDocument.Parse(File.ReadAllText(file));
            if(json.RootElement.TryGetProperty("BaseUrl",out var p)) url=p.GetString()??url;
        }
        _client=new HttpClient{BaseAddress=new Uri(url),Timeout=TimeSpan.FromSeconds(20)};
    }
    public async Task<LoginOut> Login(string usuario,string clave)
    {
        var sesion=await Post<LoginOut>("api/auth/login",new LoginIn{Usuario=usuario,Clave=clave});
        Sesion=sesion;
        _client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",sesion.Token);
        return sesion;
    }
    public async Task Logout()
    {
        try { if(Sesion is not null) await Post<ServerMessage>("api/auth/logout",new{}); }
        finally { Sesion=null;_client.DefaultRequestHeaders.Authorization=null; }
    }
    public async Task<T> Get<T>(string path)
    {
        using var response=await _client.GetAsync(path);
        return await Read<T>(response);
    }
    public async Task<T> Post<T>(string path,object value)
    {
        using var response=await _client.PostAsJsonAsync(path,value);
        return await Read<T>(response);
    }
    public async Task<T> Put<T>(string path,object value)
    {
        using var response=await _client.PutAsJsonAsync(path,value);
        return await Read<T>(response);
    }
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        if(!response.IsSuccessStatusCode)
        {
            string message=$"La operación no pudo completarse (HTTP {(int)response.StatusCode}).";
            try
            {
                using var error=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if(error.RootElement.TryGetProperty("error",out var prop)) message=prop.GetString()??message;
                else if(error.RootElement.TryGetProperty("title",out var title)) message=title.GetString()??message;
            }
            catch {  }
            throw new InvalidOperationException(message);
        }
        var data=await response.Content.ReadFromJsonAsync<T>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return data??throw new InvalidOperationException("La API devolvió una respuesta vacía.");
    }
}
public sealed class CreatedId { public int IdOrden { get; set; } }
public sealed class ServerMessage { public string Mensaje { get; set; } = ""; }
