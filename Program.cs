using System.Text.Json;
using System.Text.Json.Serialization;

internal static class Program
{
    private const int MaxBody = 65_536;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        MaxDepth = 12
    };

    public static int Main(string[] args)
    {
        try
        {
            switch (args)
            {
                case ["demo"]: Print(Schedule.Build(Sample("cancel"))); break;
                case ["demo", var scenario]: Print(Schedule.Build(Sample(scenario))); break;
                case ["schedule", var path]:
                    using (var stream = File.OpenRead(path))
                    {
                        if (stream.Length > MaxBody) throw new ArgumentException("The input must fit within 64 KiB.");
                        Print(Schedule.Build(Deserialize(stream)));
                    }
                    break;
                case ["serve"]: Serve(8208); break;
                case ["serve", var text] when int.TryParse(text, out int port) && port is >= 1 and <= 65535:
                    Serve(port);
                    break;
                case ["self-test"]: Checks.Run(); break;
                default: throw new ArgumentException("Use demo [original|cancel|amend], schedule FILE, self-test, or serve [PORT].");
            }
            return 0;
        }
        catch (Exception error) when (error is ArgumentException or JsonException or IOException)
        {
            Console.Error.WriteLine("CloseCalendar: " + error.Message);
            return 1;
        }
    }

    private static Portfolio Deserialize(Stream stream) =>
        JsonSerializer.Deserialize<Portfolio>(stream, Json) ?? throw new ArgumentException("Supply a portfolio object.");

    private static void Print(Report report) => Console.WriteLine(JsonSerializer.Serialize(report, Json));

    public static Portfolio Sample(string scenario)
    {
        Contract[] contracts = [
            new("ORBIT", new DateOnly(2026, 10, 1), new DateOnly(2027, 1, 1), 9200),
            new("NOVA", new DateOnly(2026, 10, 15), new DateOnly(2027, 1, 15), 18400)
        ];
        Revision? revision = scenario switch
        {
            "original" => null,
            "cancel" => new Revision("ORBIT", new DateOnly(2026, 12, 1), "cancel"),
            "amend" => new Revision("ORBIT", new DateOnly(2026, 12, 1), "amend", 4500),
            _ => throw new ArgumentException("Choose original, cancel, or amend.")
        };
        return new Portfolio(contracts, revision);
    }

    private static void Serve(int port)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = MaxBody);
        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            await next(context);
        });
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapGet("/api/sample", (string? scenario) =>
        {
            try { return Results.Json(Sample(scenario ?? "cancel"), Json); }
            catch (ArgumentException error) { return Results.BadRequest(new { error = error.Message }); }
        });
        app.MapPost("/api/schedule", async (HttpRequest request) =>
        {
            try
            {
                var input = await JsonSerializer.DeserializeAsync<Portfolio>(request.Body, Json);
                return Results.Json(Schedule.Build(input ?? throw new ArgumentException("Supply a portfolio object.")), Json);
            }
            catch (BadHttpRequestException error)
            {
                return Results.Json(new { error = "The input must fit within 64 KiB." }, statusCode: error.StatusCode);
            }
            catch (Exception error) when (error is JsonException or ArgumentException)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        });
        app.Run("http://127.0.0.1:" + port);
    }
}
