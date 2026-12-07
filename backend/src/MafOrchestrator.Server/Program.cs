using System.Text.Json.Serialization;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Server.Adapters.Inbound.Http;
using MafOrchestrator.Server.Adapters.Outbound.Persistence;
using MafOrchestrator.Server.Composition;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(opts =>
{
    opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    opts.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.AddOpenApi();
builder.Services.AddHexagonalOrchestrator(builder.Configuration);

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000", "http://127.0.0.1:3000"];

builder.Services.AddCors(opts =>
{
    opts.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

app.UseExceptionHandler(errApp =>
{
    errApp.Run(async context =>
    {
        var ex = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var internalDetail = app.Environment.IsDevelopment()
            ? ex?.Message ?? "Unknown error"
            : "An unexpected error occurred.";
        var (status, title, errors) = ex switch
        {
            DomainValidationException dve => (StatusCodes.Status400BadRequest, dve.Message, dve.Errors),
            KeyNotFoundException knf => (StatusCodes.Status404NotFound, knf.Message, (IReadOnlyList<string>)[knf.Message]),
            UnauthorizedAccessException uae => (StatusCodes.Status401Unauthorized, uae.Message, (IReadOnlyList<string>)[uae.Message]),
            InvalidOperationException ioe => (StatusCodes.Status409Conflict, ioe.Message, (IReadOnlyList<string>)[ioe.Message]),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.", (IReadOnlyList<string>)[internalDetail])
        };

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(new
        {
            status,
            title,
            errors
        });
    });
});

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Apply pending EF Core migrations and seed starter workflows on startup (skip if using InMemory in tests)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetService<OrchestratorDbContext>();
    if (db is not null && db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
        var seeder = scope.ServiceProvider.GetRequiredService<StarterDataSeeder>();
        await seeder.SeedAsync();
    }
}

app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    service = "maf-agent-orchestrator",
    architecture = "hexagonal-monolith",
    framework = "Microsoft.Agents.AI"
})).WithTags("Health");

app.MapProviderEndpoints();
app.MapToolAndMcpEndpoints();
app.MapWorkflowEndpoints();
app.MapChannelEndpoints();

app.Run();

public partial class Program;
