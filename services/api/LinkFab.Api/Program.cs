var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet(
    "/health",
    () => Results.Ok(new { status = "ok", service = "linkfab-api" })
);

app.Run();

public partial class Program;
