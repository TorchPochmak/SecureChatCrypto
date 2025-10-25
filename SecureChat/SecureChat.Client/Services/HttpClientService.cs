using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SecureChat.Client.Services;

public class HttpClientService
{
    private static readonly CookieContainer CookieContainer = new();
    private static readonly HttpClientHandler Handler = new()
    {
        CookieContainer = CookieContainer,
        UseCookies = true,
        AllowAutoRedirect = true,
        UseDefaultCredentials = false
    };

    private static readonly HttpClient Client = new(Handler)
    {
        BaseAddress = new Uri("http://localhost:8080")
    };

    static HttpClientService()
    {
        Client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    // No need for manual cookie saving as HttpClientHandler handles cookies automatically

    public static async Task<HttpResponseMessage> GetAsync(string url)
    {
        return await Client.GetAsync(url);
    }

    public static async Task<HttpResponseMessage> PostAsync<T>(string url, T data)
    {
        var json = JsonSerializer.Serialize(data);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await Client.PostAsync(url, content);
    }

    public static async Task<HttpResponseMessage> DeleteAsync(string url)
    {
        return await Client.DeleteAsync(url);
    }

    // Helper method to check if user is authenticated
    public static async Task<bool> IsAuthenticatedAsync()
    {
        try
        {
            var response = await Client.GetAsync("/api/Auth/me");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}