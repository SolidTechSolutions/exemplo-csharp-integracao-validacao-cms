/**
 * [EN]    CMS/CAdES signature validation example — SolidSign API (ASP.NET Core 8 Minimal API).
 *         Supports DETACHED CAdES: batch reads originals from SolidSign:Batch:OriginalPath;
 *         form endpoint accepts optional "originalFile" field.
 *         Run  : dotnet run
 *         Batch: POST http://localhost:5195/api/cms/validate/batch
 *         Form : POST http://localhost:5195/api/cms/validate/form
 *
 * [PT-BR] Exemplo de validação de assinatura CMS/CAdES — API SolidSign (ASP.NET Core 8 Minimal API).
 *         Suporta CAdES DETACHED: batch lê originais de SolidSign:Batch:OriginalPath;
 *         endpoint form aceita campo opcional "originalFile".
 */
using SolidSign.Examples;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient<ValidationService>();
var app = builder.Build();

// ── Batch endpoint ──────────────────────────────────────────────────────────
app.MapPost("/api/cms/validate/batch", async (ValidationService svc, IConfiguration cfg) =>
{
    var inputPath  = cfg["SolidSign:Batch:InputPath"] ?? "";
    var outputPath = cfg["SolidSign:Batch:OutputPath"] ?? "";
    if (!Directory.Exists(inputPath))
        return Results.BadRequest(new { error = $"Invalid input path: {inputPath}" });
    var result = await svc.ValidateBatchAsync(inputPath, outputPath);
    return result is not null
        ? Results.Ok(new { message = $"Validation complete! Report saved to: {result}" })
        : Results.Problem("Validation failed. Check logs.");
});

// ── Form endpoint ───────────────────────────────────────────────────────────
app.MapPost("/api/cms/validate/form", async (HttpRequest req, ValidationService svc) =>
{
    var form          = await req.ReadFormAsync();
    var documents     = form.Files.GetFiles("document");
    var originalFiles = form.Files.GetFiles("originalFile");
    string? G(string k) => form.TryGetValue(k, out var v) ? v.ToString() : null;

    var report = await svc.ValidateFormAsync(
        G("authorization")!, G("baseUrl")!, documents,
        originalFiles.Any() ? originalFiles : null);

    return report is not null
        ? Results.Ok(report)
        : Results.Problem("Validation failed. Check logs.");
});

app.Run("http://0.0.0.0:5195");
