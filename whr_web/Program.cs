using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using whr_web;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
await builder.Build().RunAsync();
