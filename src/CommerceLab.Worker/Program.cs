using CommerceLab.Infrastructure;
using CommerceLab.Infrastructure.Persistence;
using CommerceLab.Worker;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.AddCommerceLab();
builder.Services.AddOptions<WorkerOptions>()
    .BindConfiguration("Worker")
    .Validate(
        options => options.OrderPollingInterval > TimeSpan.Zero && options.CatalogSyncInterval > TimeSpan.Zero,
        "The Worker intervals must be positive.")
    .ValidateOnStart();
builder.Services.AddSingleton<OrderPlacedHandler>();
builder.Services.AddHostedService<OrderQueueWorker>();
builder.Services.AddHostedService<CatalogSyncWorker>();

IHost host = builder.Build();
await host.InitializeDevelopmentDatabaseAsync();
await host.RunAsync();
