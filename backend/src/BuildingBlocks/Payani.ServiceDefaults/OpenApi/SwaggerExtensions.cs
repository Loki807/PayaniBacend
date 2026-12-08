using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;

namespace Payani.ServiceDefaults.OpenApi;

public static class SwaggerExtensions
{
    private const string BearerScheme = "Bearer";

    /// <summary>Swagger/OpenAPI document with a JWT bearer button, for one service.</summary>
    public static IHostApplicationBuilder AddPayaniSwagger(this IHostApplicationBuilder builder, string title, string description)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = title,
                Version = "v1",
                Description = description,
            });

            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste the access token returned by POST /api/identity/auth/verify-otp.",
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, document)] = [],
            });

            options.CustomSchemaIds(OpenApiNaming.SchemaId);
            options.CustomOperationIds(OpenApiNaming.OperationId);
            options.SchemaFilter<EnumNamesSchemaFilter>();
            options.SupportNonNullableReferenceTypes();
            options.NonNullableReferenceTypesAsRequired();
        });

        return builder;
    }

    /// <summary>Serves /swagger in Development, or when OpenApi:Enabled is true.</summary>
    public static WebApplication UsePayaniSwagger(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!app.Environment.IsDevelopment() && !app.Configuration.GetValue("OpenApi:Enabled", false))
        {
            return app;
        }

        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "v1");
            options.DisplayRequestDuration();
        });
        return app;
    }
}
