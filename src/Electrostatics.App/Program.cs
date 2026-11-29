using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Electrostatics.App;
using Electrostatics.App.Services.Persistence;
using Electrostatics.App.Services.Scenes;
using Electrostatics.Application.Persistence;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped<IWorkspaceStore, BrowserWorkspaceStore>();
builder.Services.AddScoped<SceneLibrary>();
builder.Services.AddScoped<LabWorkspace>();

await builder.Build().RunAsync();
