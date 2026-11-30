using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace MS3DPRINT.Manager.Server.Tests;

public sealed class ServerBoundaryTests
{
    [Theory]
    [InlineData("192.0.2.10", 401)]
    [InlineData("192.0.2.11", 400)]
    public async Task Only_the_explicit_proxy_can_forward_https(string peer, int expectedStatus)
    {
        using var host = new ServerFixture();
        using var configured = host.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Server:TrustedProxyAddresses:0"] = "192.0.2.10" })));
        var response = await configured.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
            context.Request.Scheme = "http";
            context.Request.Method = "GET";
            context.Request.Path = "/api/v1/clients";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
        });
        Assert.Equal(expectedStatus, response.Response.StatusCode);
    }

    [Fact]
    public async Task Login_limit_applies_per_forwarded_address()
    {
        using var host = new ServerFixture();
        using var configured = host.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Server:TrustedProxyAddresses:0"] = "192.0.2.10" })));
        Task<HttpContext> Login(string client) => configured.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.10");
            context.Request.Scheme = "http";
            context.Request.Method = "POST";
            context.Request.Path = "/api/v1/auth/login";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
            context.Request.Headers["X-Forwarded-For"] = client;
            context.Request.Headers["X-MS3DFORGE-Client"] = "native";
            context.Request.ContentType = "application/json";
            var body = """{"name":"owner","password":"wrong"}"""u8.ToArray();
            context.Request.ContentLength = body.Length;
            context.Request.Body = new MemoryStream(body);
        });
        var status = 0;
        for (var i = 0; i < 21; i++) status = (await Login("198.51.100.1")).Response.StatusCode;
        Assert.Equal(429, status);
        Assert.NotEqual(429, (await Login("198.51.100.2")).Response.StatusCode);
    }

    [Fact]
    public async Task A_request_relayed_by_an_undeclared_proxy_is_refused()
    {
        // Behind an undeclared proxy everyone shares its address: the login limit would let anyone lock the owner out.
        using var host = new ServerFixture();
        var response = await host.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.20");
            context.Request.Scheme = "https";
            context.Request.Method = "GET";
            context.Request.Path = "/api/v1/clients";
            context.Request.Headers["X-Forwarded-For"] = "198.51.100.7";
        });
        Assert.Equal(421, response.Response.StatusCode);
    }

    [Fact]
    public async Task Health_is_minimal_and_private_routes_require_login()
    {
        using var host = new ServerFixture();
        using var client = host.Browser();
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.DoesNotContain(host.Root, await health.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/clients")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/v1/auth/register", null)).StatusCode);
    }

    [Fact]
    public async Task Non_health_requests_require_https()
    {
        using var host = new ServerFixture();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/clients")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }
}
