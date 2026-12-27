using Microsoft.AspNetCore.HttpOverrides;
using RechLee.API.Extensions;
using RechLee.API.Hubs;
using RechLee.API.Options;
using RechLee.Application;
using RechLee.Infrastructure;
using RechLee.Infrastructure.Persistence.Seed;

namespace RechLee.API;

public partial class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddApplication();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddApiServices(builder.Configuration);

        var app = builder.Build();

        var forwardedHeadersOptions = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        };
        forwardedHeadersOptions.KnownIPNetworks.Clear();
        forwardedHeadersOptions.KnownProxies.Clear();

        app.UseForwardedHeaders(forwardedHeadersOptions);

        app.UseExceptionHandler();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();

        app.UseCors(CorsOptions.PolicyName);

        app.UseAuthentication();

        app.UseAuthorization();

        app.UseRateLimiter();

        app.MapControllers();
        app.MapHub<ChatHub>("/hubs/chat");

        // Uygulama açılışında şifreler tanımlıysa SeedData'yı idempotent olarak çalıştırır.
        using (var scope = app.Services.CreateScope())
        {
            var seedData = scope.ServiceProvider.GetRequiredService<SeedData>();
            await seedData.SeedAsync(app.Lifetime.ApplicationStopping);
        }

        await app.RunAsync();
    }
}
