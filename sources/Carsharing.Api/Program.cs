// <copyright file="Program.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api
{
    using System;
    using Carsharing.Api.Data;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.OpenApi;

    /// <summary>Точка входа REST API каршеринга.</summary>
    public sealed class Program
    {
        private Program()
        {
        }

        /// <summary>Настраивает и запускает приложение.</summary>
        /// <param name="args">Параметры запуска.</param>
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            var services = builder.Services;
            services.AddDbContext<CarsharingDb>(options =>
                options.UseNpgsql(builder.Configuration.GetConnectionString("Carsharing")));
            services.AddSingleton(TimeProvider.System);
            services.AddScoped<WriteTransaction>();
            services.AddControllers(options => options.Filters.AddService<WriteTransaction>());
            services.AddProblemDetails();
            services.AddExceptionHandler<ApiErrors>();
            services.AddAuthentication("ApiKey").AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, KeyHandler>("ApiKey", null);
            services.AddAuthorization();
            services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
            {
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new System.Collections.Generic.Dictionary<string, IOpenApiSecurityScheme>(StringComparer.Ordinal);
                document.Components.SecuritySchemes["ApiKey"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    Name = "X-Api-Key",
                    In = ParameterLocation.Header,
                };
                document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("ApiKey", document)] = [] }];
                return System.Threading.Tasks.Task.CompletedTask;
            }));

            var app = builder.Build();
            if (args is ["--migrate"])
            {
                using var scope = app.Services.CreateScope();
                scope.ServiceProvider.GetRequiredService<CarsharingDb>().Database.Migrate();
                return;
            }

            app.UseExceptionHandler();
            app.UseStatusCodePages();
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
                app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Carsharing API v1"));
            }
            else
            {
                app.UseHttpsRedirection();
            }

            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers().RequireAuthorization();
            app.Run();
        }
    }
}
