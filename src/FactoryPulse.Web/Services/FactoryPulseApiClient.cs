using System.Net.Http.Json;

namespace FactoryPulse.Web.Services;

/// <summary>Typed HttpClient for the FactoryPulse API. All dashboard data goes through here.</summary>
public sealed class FactoryPulseApiClient(HttpClient http)
{
    public string HubUrl => new Uri(http.BaseAddress!, "/hubs/factory").ToString();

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
        using var response = await http.PostAsJsonAsync($"/api/alarms/{id}/acknowledge", new { by });
        response.EnsureSuccessStatusCode();
    }

    public async Task<List<WorkOrderDto>> GetWorkOrdersAsync() =>
        await http.GetFromJsonAsync<List<WorkOrderDto>>("/api/workorders") ?? [];

    public async Task StartWorkOrderAsync(int id)
    {
        using var response = await http.PostAsync($"/api/workorders/{id}/start", null);
        response.EnsureSuccessStatusCode();
    }

    public async Task CompleteWorkOrderAsync(int id)
    {
        using var response = await http.PostAsync($"/api/workorders/{id}/complete", null);
        response.EnsureSuccessStatusCode();
    }

    public async Task<StatsDto?> GetStatsAsync() =>
        await http.GetFromJsonAsync<StatsDto>("/api/stats/overview");
}
