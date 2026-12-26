using System.Text.Json.Serialization;
using ConexaoSolidaria.API.Campanhas;
using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.API.Identidade;
using ConexaoSolidaria.Infrastructure.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    // Nenhuma rota recebe arquivo: 64 KB sobram para o maior JSON.
    options.Limits.MaxRequestBodySize = 64 * 1024;
});
builder.AddSerilogConfig();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddIdentidade();
builder.Services.AddCampanhas();
builder.Services.AddAutenticacaoConfig();
builder.Services.AddLimiteDeRequisicoes(builder.Configuration);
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
// Depois do UseStatusCodePages, que dá corpo a 401, 403 e 429. O limite vem antes para barrar sem custo de autenticação.
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseCharsetConhecido();
app.MapHealthChecksConfig();
app.MapAuthEndpoints();
app.MapDoadoresEndpoints();
app.MapCampanhasEndpoints();
app.MapPainelEndpoints();

app.Run();

public partial class Program;
