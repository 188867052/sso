public partial class Program
{
    private static async Task Main(string[] args)
    {
        var publishedWebRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            WebRootPath = Directory.Exists(publishedWebRoot) ? publishedWebRoot : null
        });

        ConfigureServices(builder);
        var app = builder.Build();
        ConfigurePipeline(app);
        await InitializeAsync(app, builder.Configuration);
        app.Run();
    }
}
