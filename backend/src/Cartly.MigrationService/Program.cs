using Cartly.Infrastructure;
using Cartly.Infrastructure.Data;
using Cartly.Infrastructure.Identity;
using Cartly.MigrationService;
using Cartly.ServiceDefaults;
using Cartly.UseCases.Constants;
using Microsoft.AspNetCore.Identity;

// Applies the EF Core migrations to the cartly database, seeds the development accounts in
// Development, then exits. The AppHost starts the API only once it has exited successfully
// (WaitForCompletion), locally and in the Compose deployment.
var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

// The same context as the API (Npgsql, snake_case, Aspire's EF client integration), so both build
// the same model.
builder.AddApplicationDatabase(builder.Configuration);

if (builder.Environment.IsDevelopment())
{
    // What the seeding needs: Identity's UserManager, with its user and role stores.
    builder
        .Services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            // The user name is the email, as in the API.
            options.User.AllowedUserNameCharacters = string.Empty;
            // Length only, no composition rules, as in the API (Identity's defaults would refuse
            // the members' random passwords).
            options.Password.RequiredLength = PasswordConstants.MinLength;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
        })
        .AddRoles<IdentityRole<int>>()
        .AddEntityFrameworkStores<ApplicationDatabaseContext>();
}

builder.Services.AddHostedService<MigrationWorker>();

// The worker's own span ("Migrating database"), next to EF Core's and Npgsql's.
builder
    .Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource(MigrationWorker.ActivitySourceName));

await builder.Build().RunAsync();
