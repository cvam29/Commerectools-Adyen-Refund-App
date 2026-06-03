using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Hosting;
using Refunds.Api;

// Refunds.Api — .NET 10 isolated-worker Azure Functions host (FunctionsApplication builder).
var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.Services.AddRefundsServices(builder.Configuration);

builder.Build().Run();
