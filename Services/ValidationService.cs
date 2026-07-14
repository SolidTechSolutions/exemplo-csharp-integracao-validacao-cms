using System.Text.Json;

namespace SolidSign.Examples;

/// <summary>
/// [EN]    CMS/CAdES signature validation service — calls POST /solidsign/dsig/validation/verify-cms.
///         Supports DETACHED signatures: when OriginalPath is configured, the corresponding original
///         files are sent alongside the .p7s/.p7b/.p7m signatures.
/// [PT-BR] Serviço de validação de assinatura CMS/CAdES — chama POST /solidsign/dsig/validation/verify-cms.
///         Suporta assinaturas DETACHED: quando OriginalPath estiver configurado, os arquivos originais
///         correspondentes são enviados junto com as assinaturas .p7s/.p7b/.p7m.
/// </summary>
public class ValidationService(IConfiguration cfg, HttpClient http)
{
    private string BaseUrl => cfg["SolidSign:Api:BaseUrl"]!.TrimEnd('/');
    private string Auth    => cfg["SolidSign:Api:Authorization"]!;

    // ── Batch endpoint ────────────────────────────────────────────────────────

    public async Task<string?> ValidateBatchAsync(string inputPath, string outputPath)
    {
        // [EN]    Collect CMS signature files (.p7s, .p7b, .p7m)
        // [PT-BR] Coleta arquivos de assinatura CMS (.p7s, .p7b, .p7m)
        var cmsFiles = Directory.GetFiles(inputPath, "*.p7s")
            .Concat(Directory.GetFiles(inputPath, "*.p7b"))
            .Concat(Directory.GetFiles(inputPath, "*.p7m"))
            .ToArray();

        if (cmsFiles.Length == 0) { Console.WriteLine($"No CMS files (.p7s/.p7b/.p7m) found in {inputPath}"); return null; }

        var originalPath = cfg["SolidSign:Batch:OriginalPath"];

        using var form = new MultipartFormDataContent();
        int i = 0;
        foreach (var fp in cmsFiles)
        {
            form.Add(new StreamContent(File.OpenRead(fp)), $"document[{i}]", Path.GetFileName(fp));

            // [EN]    Attach matching original file if OriginalPath is configured (CAdES DETACHED)
            // [PT-BR] Anexa o arquivo original correspondente se OriginalPath estiver configurado (CAdES DETACHED)
            if (!string.IsNullOrWhiteSpace(originalPath))
            {
                var baseName = Path.GetFileNameWithoutExtension(fp);
                var origCandidates = Directory.GetFiles(originalPath, $"{baseName}.*")
                    .Where(f => !f.EndsWith(".p7s", StringComparison.OrdinalIgnoreCase)
                             && !f.EndsWith(".p7b", StringComparison.OrdinalIgnoreCase)
                             && !f.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                if (origCandidates.Length > 0)
                    form.Add(new StreamContent(File.OpenRead(origCandidates[0])), $"originalFile[{i}]", Path.GetFileName(origCandidates[0]));
            }

            i++;
        }

        var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/solidsign/dsig/validation/verify-cms") { Content = form };
        req.Headers.TryAddWithoutValidation("Authorization", Auth);
        var resp = await http.SendAsync(req);
        if (!resp.IsSuccessStatusCode) { Console.Error.WriteLine($"SolidSign error {(int)resp.StatusCode}: {await resp.Content.ReadAsStringAsync()}"); return null; }

        var json = await resp.Content.ReadAsStringAsync();
        Directory.CreateDirectory(outputPath);
        var outPath = Path.Combine(outputPath, $"validation_report_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.json");
        await File.WriteAllTextAsync(outPath, JsonSerializer.Serialize(JsonDocument.Parse(json).RootElement, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Validation complete. Report saved to: {outPath}");
        return outPath;
    }

    // ── Form endpoint ─────────────────────────────────────────────────────────

    /// <param name="authorization">Bearer token for the SolidSign API.</param>
    /// <param name="baseUrl">Base URL of the SolidSign API.</param>
    /// <param name="documents">CMS signature files (.p7s/.p7b/.p7m).</param>
    /// <param name="originalFiles">
    /// [EN]    Optional original files for CAdES DETACHED validation.
    ///         Each entry at index i is matched to document[i].
    /// [PT-BR] Arquivos originais opcionais para validação CAdES DETACHED.
    ///         Cada entrada no índice i é associada ao document[i].
    /// </param>
    public async Task<JsonElement?> ValidateFormAsync(
        string authorization, string baseUrl,
        IEnumerable<IFormFile> documents,
        IEnumerable<IFormFile>? originalFiles = null)
    {
        using var form = new MultipartFormDataContent();
        int i = 0;
        foreach (var d in documents)
        {
            var ms = new MemoryStream(); await d.CopyToAsync(ms); ms.Position = 0;
            form.Add(new StreamContent(ms), $"document[{i++}]", d.FileName);
        }

        if (originalFiles is not null)
        {
            int j = 0;
            foreach (var orig in originalFiles)
            {
                var ms = new MemoryStream(); await orig.CopyToAsync(ms); ms.Position = 0;
                form.Add(new StreamContent(ms), $"originalFile[{j++}]", orig.FileName);
            }
        }

        var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl.TrimEnd('/')}/solidsign/dsig/validation/verify-cms") { Content = form };
        req.Headers.TryAddWithoutValidation("Authorization", authorization);
        var resp = await http.SendAsync(req);
        if (!resp.IsSuccessStatusCode) { Console.Error.WriteLine($"SolidSign error {(int)resp.StatusCode}"); return null; }
        return JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement;
    }
}
