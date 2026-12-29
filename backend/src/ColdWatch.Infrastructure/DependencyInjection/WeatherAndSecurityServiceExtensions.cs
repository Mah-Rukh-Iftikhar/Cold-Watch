using ColdWatch.Application.Auth.Interfaces;
using ColdWatch.Infrastructure.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ColdWatch.Infrastructure.DependencyInjection;

public static class WeatherAndSecurityServiceExtensions
{
    public static IServiceCollection AddWeatherAndSecurity(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        return services;
    }
}