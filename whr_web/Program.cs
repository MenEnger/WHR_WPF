using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using whr_web;
using whr_web.Game;
using whr_wpf.Model;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.Services.AddSingleton<Func<DifficultyLevelEnum, GameInfo>>(CoastalScenario.Start);
await builder.Build().RunAsync();
