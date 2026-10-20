using System.Net.Http.Json;

namespace FactoryPulse.Web.Services;

/// <summary>Typed HttpClient for the FactoryPulse API. All dashboard data goes through here.</summary>
public sealed class FactoryPulseApiClient(HttpClient http, AuthState auth)
{
    public string HubUrl => new Uri(http.BaseAddress!, "/hubs/factory").ToString();
    public string BaseUrl => http.BaseAddress!.ToString().TrimEnd('/');
    public AuthState Auth => auth;

    /// <summary>Attach the JWT (if logged in) before a write request.</summary>
    private void EnsureAuthHeader()
    {
        http.DefaultRequestHeaders.Authorization = auth.Token is null
            ? null
            : new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth.Token);
    }

    public async Task<LoginResponse> LoginAsync(string username, string password)
    {
        using var response = await http.PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>()
            ?? throw new InvalidOperationException("Boş login cevabı.");
        auth.Login(login.Token, login.Username, login.Role);
        EnsureAuthHeader();
        return login;
    }

    public async Task<List<MachineDto>> GetMachinesAsync() =>
        await http.GetFromJsonAsync<List<MachineDto>>("/api/machines") ?? [];

    public async Task<List<ReadingDto>> GetLatestAsync(string machineCode = "LINE01") =>
        await http.GetFromJsonAsync<List<ReadingDto>>($"/api/machines/{machineCode}/latest") ?? [];

    public async Task<List<ReadingDto>> GetReadingsAsync(string tag, int limit = 60)
    {
        var readings = await http.GetFromJsonAsync<List<ReadingDto>>(
            $"/api/readings?tag={Uri.EscapeDataString(tag)}&limit={limit}") ?? [];
        readings.Reverse(); // API returns newest-first; chart wants oldest -> newest.
        return readings;
    }

    public async Task<List<AlarmDto>> GetAlarmsAsync(bool activeOnly = false, int limit = 20) =>
        await http.GetFromJsonAsync<List<AlarmDto>>($"/api/alarms?activeOnly={activeOnly}&limit={limit}") ?? [];

    public async Task AcknowledgeAlarmAsync(int id, string by = "dashboard")
    {
        EnsureAuthHeader();
        using var response = await http.PostAsJsonAsync($"/api/alarms/{id}/acknowledge", new { by });
        response.EnsureSuccessStatusCode();
    }

    public async Task<List<WorkOrderDto>> GetWorkOrdersAsync() =>
        await http.GetFromJsonAsync<List<WorkOrderDto>>("/api/workorders") ?? [];

    public async Task StartWorkOrderAsync(int id)
    {
        EnsureAuthHeader();
        using var response = await http.PostAsync($"/api/workorders/{id}/start", null);
        response.EnsureSuccessStatusCode();
    }

    public async Task CompleteWorkOrderAsync(int id)
    {
        EnsureAuthHeader();
        using var response = await http.PostAsync($"/api/workorders/{id}/complete", null);
        response.EnsureSuccessStatusCode();
    }

    public async Task<StatsDto?> GetStatsAsync() =>
        await http.GetFromJsonAsync<StatsDto>("/api/stats/overview");

    // ---- Phase 4: reports / OEE / downtime ----

    public async Task<OeeReportDto?> GetOeeAsync(int windowMinutes = 60) =>
        await http.GetFromJsonAsync<OeeReportDto>($"/api/reports/oee?windowMinutes={windowMinutes}");

    public async Task<List<ParetoItemDto>> GetParetoAsync(int windowMinutes = 240) =>
        await http.GetFromJsonAsync<List<ParetoItemDto>>($"/api/reports/downtime-pareto?windowMinutes={windowMinutes}") ?? [];

    public async Task<DailyReportDto?> GetDailyAsync() =>
        await http.GetFromJsonAsync<DailyReportDto>("/api/reports/daily");

    public async Task<List<DowntimeDto>> GetDowntimesAsync() =>
        await http.GetFromJsonAsync<List<DowntimeDto>>("/api/downtimes?limit=20") ?? [];

    public async Task StartDowntimeAsync(string reason)
    {
        EnsureAuthHeader();
        using var response = await http.PostAsJsonAsync("/api/downtimes",
            new { machineCode = "LINE01", reason });
        response.EnsureSuccessStatusCode();
    }

    public async Task EndDowntimeAsync(int id)
    {
        EnsureAuthHeader();
        using var response = await http.PostAsync($"/api/downtimes/{id}/end", null);
        response.EnsureSuccessStatusCode();
    }

    public string DailyExportUrl => $"{BaseUrl}/api/reports/daily/export.csv";
    public string DailyExcelUrl => $"{BaseUrl}/api/reports/daily/export.xlsx";
}
