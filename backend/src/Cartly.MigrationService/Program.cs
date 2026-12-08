using Cartly.Infrastructure;
using Cartly.MigrationService;
using Cartly.ServiceDefaults;

// Applies the EF Core migrations to the cartly database, then exits. The AppHost starts the API only
// once it has exited successfully (WaitForCompletion), locally and in the Compose deployment.
var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

// The same context as the API (Npgsql, snake_case, Aspire's EF client integration), so both build
// the same model.
builder.AddApplicationDatabase(builder.Configuration);
builder.Services.AddHostedService<MigrationWorker>();

// The worker's own span ("Migrating database"), next to EF Core's and Npgsql's.
builder
    .Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource(MigrationWorker.ActivitySourceName));

await builder.Build().RunAsync();
