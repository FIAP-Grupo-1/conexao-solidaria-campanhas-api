using Serilog;
using Serilog.Formatting.Compact;

namespace ConexaoSolidaria.API.Configuration;

public static class SerilogConfig
{
    public static WebApplicationBuilder AddSerilogConfig(this WebApplicationBuilder builder)
    {
        // preserveStaticLogger: os testes sobem mais de um host no mesmo processo.
        builder.Services.AddSerilog(
            (services, logger) => logger
                .ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .WriteTo.Console(new RenderedCompactJsonFormatter()),
            preserveStaticLogger: true);

        return builder;
    }

    /// <summary>Uma linha por requisição, sem corpo e sem query string.</summary>
    public static WebApplication UseSerilogConfig(this WebApplication app)
    {
        app.UseSerilogRequestLogging(options =>
        {
            // Sem isto o middleware usa o logger estático, que está mudo, e nada é registrado.
            options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
            options.MessageTemplate =
                "HTTP {RequestMethod} {RequestPath} respondeu {StatusCode} em {Elapsed:0.0000} ms";
        });

        return app;
    }
}
