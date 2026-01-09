// Copyright (c) 2026, Phoenix Contact GmbH & Co. KG
// Licensed under the Apache License, Version 2.0

using Moryx.Model;
using Moryx.Runtime.Kernel;
using Moryx.Tools;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Moryx.Launcher;
using Moryx.Runtime.Modules;
using NLog.Web;
using NLog;
using System.Text.Json.Serialization;
using Moryx.Identity;
using Moryx.AspNetCore;

try
{
    // Initialize Logging
    LogManager.Setup().LoadConfigurationFromFile("Config/nlog.config");
    AppDomainBuilder.LoadAssemblies();

    var builder = WebApplication.CreateBuilder();

    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    var services = builder.Services;

    // Setup MORYX
    services.AddMoryxKernel();
    services.AddMoryxModels();
    services.AddMoryxModules();

    #region Startup ConfigureServices
    // IAM Integration -----------------
    var config = new ConfigurationBuilder().AddJsonFile("appsettings.Development.json", optional: false).Build();
    services.Configure<MoryxIdentityOptions>(config.GetSection(MoryxIdentityOptions.MoryxIdentity));

    services.AddAuthentication(MoryxIdentityDefaults.AuthenticationScheme)
        .AddMoryxIdentity();

    services.AddAuthorization();
    services.AddSingleton<IAuthorizationPolicyProvider, MoryxAuthorizationPolicyProvider>();
    services.AddSingleton<IAuthorizationMiddlewareResultHandler, MoryxIdentityResultHandler>();
    //----------------------------------

    services.AddSingleton<IShellNavigator, ShellNavigator>();

    services.AddOptions();

    services.AddCors(options =>
    {
        options.AddPolicy("CorsPolicy", builder => builder
        .WithOrigins("http://localhost:4200") // Angular app url for testing purposes
        .AllowAnyMethod()
        .AllowAnyHeader()
        .AllowCredentials());
    });

    services.AddRazorPages();

    services.AddControllers(options => options.Filters.Add<MoryxExceptionFilter>())
        .AddJsonOptions(jo => jo.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

    services.AddSwaggerGen(c =>
    {
        c.CustomOperationIds(api => ((ControllerActionDescriptor)api.ActionDescriptor).MethodInfo.Name);
        c.CustomSchemaIds(type => type.ToString());
    });
    #endregion

    var app = builder.Build();
    var env = app.Environment;

    #region Startup Configure App
    if (env.IsDevelopment())
    {
        app.UseDeveloperExceptionPage();

        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseStaticFiles();

    app.UseHttpsRedirection();

    app.UseRouting();

    if (env.IsDevelopment())
    {
        app.UseCors("CorsPolicy");
    }

    app.UseAuthorization();

    app.MapControllers().WithMetadata(new AllowAnonymousAttribute());
    app.MapRazorPages();

    #endregion

    app.Services.UseMoryxConfigurations("Config");

    var moduleManager = app.Services.GetRequiredService<IModuleManager>();
    await moduleManager.StartModulesAsync();

    app.Run();

    await moduleManager.StopModulesAsync();
}
finally
{
    // Ensure to flush and stop internal timers/threads before application-exit (Avoid segmentation fault on Linux)
    LogManager.Shutdown();
}
