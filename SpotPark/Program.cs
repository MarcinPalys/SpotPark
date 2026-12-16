using SpotPark.Application;
using SpotPark.BackgroundServices;
using SpotPark.Infrastructure;
using SpotPark.Infrastructure.Identity;
using SpotPark.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReact",
        policy => policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyMethod()
            .AllowAnyHeader());
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<UnpaidReservationCleanupService>();

var app = builder.Build();

// Roles + upgrade of accounts created before roles existed. A database outage must not stop the API.
try
{
    await IdentitySeeder.SeedAsync(app.Services);
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Identity seeding failed; roles will be created on the next start");
}

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseHttpsRedirection();
app.UseCors("AllowReact");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Lets integration tests start the API in memory (WebApplicationFactory<Program>).
public partial class Program;
