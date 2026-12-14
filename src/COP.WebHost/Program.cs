using System;
using System.IO;
using System.Text.Json.Serialization;
using COP.Container;
using COP.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(opts =>
{
    opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

string solutionRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", ".."));
string pluginDir = Path.Combine(solutionRoot, "plugins");
ComponentContainer container = new(pluginDir);
container.DiscoverAndVerifyAssemblies();

WebApplication app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/components", () =>
{
    var list = container.GetAllComponents();
    return Results.Ok(new
    {
        pluginDirectory = container.PluginDirectory,
        totalAssemblies = list.Count,
        activeBindings = container.GetActiveSlotBindings(),
        components = list
    });
});

app.MapPost("/api/components/rescan", () =>
{
    int count = container.DiscoverAndVerifyAssemblies();
    return Results.Ok(new
    {
        discovered = count,
        components = container.GetAllComponents()
    });
});

app.MapPost("/api/components/activate", (ActivateComponentDto dto) =>
{
    var activated = container.ActivateComponent(dto.ComponentId);
    return Results.Ok(new
    {
        activated,
        activeBindings = container.GetActiveSlotBindings(),
        components = container.GetAllComponents()
    });
});

app.MapPost("/api/orders/execute", (OrderRequest request) =>
{
    OrderPipelineExecutionResult result = container.ExecuteOrderPipeline(request);
    return Results.Ok(result);
});

app.MapGet("/api/audit", () => Results.Ok(container.GetAuditLogs()));

app.Run("http://localhost:5188");

public sealed record ActivateComponentDto(string ComponentId);
