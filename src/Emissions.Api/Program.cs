var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

var app = builder.Build();

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

await app.RunAsync();

/// <summary>
/// Makes the entry point visible to integration tests (WebApplicationFactory&lt;Program&gt;).
/// </summary>
public partial class Program;
