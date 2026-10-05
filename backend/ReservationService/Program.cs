using ReservationService.Api.Middleware;
using ReservationService.Business;
using ReservationService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddBusiness(builder.Configuration)
    .AddInfrastructure(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("v1/swagger.json", "ReservationService v1");
    });
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
