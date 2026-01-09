// Copyright (c) 2026, Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.UI;
using Microsoft.OpenApi.Models;
using Moryx.Configuration;
using Moryx.Identity.AccessManagement;
using Moryx.Launcher;
using Moryx.Runtime.Kernel;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
// Register the Swagger generator
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT containing userid claim",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Id = "Bearer",
                    Type = ReferenceType.SecurityScheme
                },
                UnresolvedReference = true
            },
            new List<string>()
        }
    });
    options.CustomOperationIds(api => ((ControllerActionDescriptor)api.ActionDescriptor).MethodInfo.Name);
}); // Dev

const string entraIdConfigName = "EntraId";
const string downstreamApiConfigName = "DownstreamApi";
if (builder.Configuration.GetSection(entraIdConfigName).Exists())
{
    IEnumerable<string> initialScopes = builder.Configuration["DownstreamApi:Scopes"]?.Split(' ');

    // If you want to use the OpenIdConnect scheme more than once, you have to specify here a custom name (e.g. "MicrosoftSingleSignOn") and use it in the controller where you want to use it for authentication
    builder.Services.AddMicrosoftIdentityWebAppAuthentication(builder.Configuration, entraIdConfigName,
            OpenIdConnectDefaults.AuthenticationScheme)
        .EnableTokenAcquisitionToCallDownstreamApi(initialScopes)
        .AddDownstreamApi("DownstreamApi", builder.Configuration.GetSection(downstreamApiConfigName))
        .AddInMemoryTokenCaches();
}

builder.Services.AddMoryxAccessManagement(
    builder.Configuration.GetSection("Jwt"),
    builder.Configuration.GetConnectionString("DefaultConnection"),
    corsOptions =>
    {
        corsOptions.AddPolicy("CorsPolicy", builder => builder
            .SetIsOriginAllowed(origin => true) // DO NOT USE IN PRODUCTION ENVIRONMENT!
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials());
    }
);

builder.Services.AddSingleton<IShellNavigator, ShellNavigator>();
builder.Services.AddSingleton<ConfigManager>();
builder.Services.AddSingleton((Func<IServiceProvider, IConfigManager>)((IServiceProvider x) => x.GetRequiredService<ConfigManager>()));

builder.Services.AddRazorPages()
    .AddMicrosoftIdentityUI();

var app = builder.Build();

await app.Migrate().Seed();

var applicationPath = Environment.GetEnvironmentVariable("ASPNETCORE_APPL_PATH");

app.Use((context, next) =>
{
    context.Request.PathBase = applicationPath;
    return next();
});

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
else
{
    app.UseMigrationsEndPoint();

    // Enable middleware to serve generated Swagger as a JSON endpoint.
    app.UseSwagger();

    // Enable middleware to serve swagger-ui (HTML, JS, CSS, etc.),
    // specifying the Swagger JSON endpoint.
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint($"{applicationPath}/swagger/v1/swagger.json", "IAM API V1");
    });
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.Services.UseMoryxConfigurations("Config");
app.UseMoryxAccessManagement("CorsPolicy");

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
