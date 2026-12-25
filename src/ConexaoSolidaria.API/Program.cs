using System.Text.Json.Serialization;
using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.Infrastructure.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
builder.AddSerilogConfig();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddErros();
builder.Services.AddSwaggerConfig();
builder.Services.AddHealthChecksConfig();

var app = builder.Build();

// A ordem importa: o log da requisição precisa do id de correlação e do status já traduzido pelo tratador de exceções.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogConfig();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSwaggerConfig();
app.MapHealthChecksConfig();

app.Run();

public partial class Program;
