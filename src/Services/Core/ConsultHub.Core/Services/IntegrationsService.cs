using System.Net.Http.Json;
using ConsultHub.Logic.Integrations;
using ConsultHub.Shared.Http;

namespace ConsultHub.Core.Services;

public sealed record IntegrationDto(
    string Id, string Category, string Name, string Purpose, string Priority, string Status, string Owner,
    IReadOnlyList<string> EnvVars, string Link, string Note, bool? Configured, string? Problem);

/// <summary>Combines the master integration list with what each running service reports as configured (never any values).</summary>
public sealed class IntegrationsService(IHttpClientFactory httpFactory, IConfiguration config, ILogger<IntegrationsService> logger)
{
    private static readonly string[] Services = ["identity", "ai", "billing", "notifications"];
    private sealed record Report(string Id, bool Configured);

    public async Task<IReadOnlyList<IntegrationDto>> GetAsync(CancellationToken ct)
    {
        var reports = new Dictionary<string, List<bool>>();
        var unreachable = new HashSet<string>();

        foreach (var service in Services)
        {
            var url = config[$"Services:{char.ToUpper(service[0]) + service[1..]}"] ?? $"http://{service}:8080/";
            try
            {
                var http = httpFactory.CreateClient("integrations");
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(url), "internal/integrations"));
                request.Headers.Add(InternalApiKey.HeaderName, config[InternalApiKey.ConfigKey]);
                using var response = await http.SendAsync(request, ct);
                response.EnsureSuccessStatusCode();
                var items = await response.Content.ReadFromJsonAsync<List<Report>>(ct) ?? [];
                foreach (var r in items)
                {
                    if (!reports.TryGetValue(r.Id, out var list)) reports[r.Id] = list = [];
                    list.Add(r.Configured);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                logger.LogWarning("Integration status unavailable from {Service}: {Message}", service, ex.Message);
                unreachable.Add(service);
            }
        }

        return IntegrationCatalog.All.Select(i =>
        {
            bool? configured = null;
            string? problem = null;
            if (i.Status == IntegrationStatus.Implemented && i.Owner is not ("web" or "infra" or "none"))
            {
                if (reports.TryGetValue(i.Id, out var list)) configured = list.Any(x => x);
                else if (unreachable.Contains(i.Owner)) problem = $"The {i.Owner} service could not be reached.";
            }
            return new IntegrationDto(i.Id, i.Category, i.Name, i.Purpose, i.Priority.ToString(), i.Status.ToString(), i.Owner,
                i.EnvVars, i.Link, i.Note, configured, problem);
        }).ToList();
    }
}
