using Cartly.Infrastructure;
using Cartly.MigrationService;
using Cartly.ServiceDefaults;

// Applies the EF Core migrations to the cartly database, then exits. The AppHost starts the API only
// once it has exited successfully (WaitForCompletion), locally and in the Compose deployment.
var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddApplicationDatabase(builder.Configuration);
builder.Services.AddHostedService<MigrationWorker>();

await builder.Build().RunAsync();
