using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Emissions.Application;

/// <summary>Registers the Application layer services.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Every AbstractValidator<T> in this assembly becomes IValidator<T>.
        services.AddValidatorsFromAssembly(typeof(AssemblyReference).Assembly, ServiceLifetime.Singleton);
        return services;
    }
}
