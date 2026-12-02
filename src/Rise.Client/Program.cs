using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Radzen;
using Rise.Client;

try
{
    var builder = WebAssemblyHostBuilder.CreateDefault(args);

    builder.RootComponents.Add<App>("#app");
    builder.RootComponents.Add<HeadOutlet>("head::after");

    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.BrowserConsole(outputTemplate: "[{Timestamp:HH:mm:ss}{Level:u3}]{Message:lj} {NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Starting web application");

    // The API is served from the same origin as the client (also in Docker); "BackendUrl" in wwwroot/appsettings.json can override it.
    var backendUrl = new Uri(builder.Configuration["BackendUrl"] ?? builder.HostEnvironment.BaseAddress);

    builder.Services
        .AddClientServices()
        .AddApiClients(backendUrl);

    // radzen html editor for the email templates, its dialogs need the radzen services
    builder.Services.AddRadzenComponents();

    // radzen html editor for the email templates, its dialogs need the radzen services
    builder.Services.AddRadzenComponents();

    await builder.Build().RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "An exception occurred while creating the WASM host");
    throw;
}
