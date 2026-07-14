namespace SolidSign.Examples;

// Minimal model — the full report is returned as-is via JsonDocument for maximum flexibility.
// Adapt to strongly-typed records as needed.
public record ValidationLink(string Rel, string Href);

public record ValidationReportsResponse(
    int DocumentCount,
    System.Text.Json.JsonElement? DocumentValidations);
