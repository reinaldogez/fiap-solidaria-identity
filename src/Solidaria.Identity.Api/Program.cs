WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

await using WebApplication app = builder.Build();

await app.RunAsync();
