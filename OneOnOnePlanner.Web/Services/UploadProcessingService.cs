using OneOnOnePlanner.Domain;
using OneOnOnePlanner.Domain.Services;

namespace OneOnOnePlanner.Web.Services;

public class UploadProcessingService
{
    private readonly PlannerService _plannerService;
    private readonly IConfiguration _configuration;

    public UploadProcessingService(PlannerService plannerService, IConfiguration configuration)
    {
        _plannerService = plannerService;
        _configuration = configuration;
    }

    public async Task<UploadResult> ProcessAsync(Stream surveyCsvStream)
    {
        var result = new UploadResult();

        try
        {
            var availabilitySection = _configuration.GetSection("Availability");
            if (!availabilitySection.Exists())
            {
                result.Errors.Add("Availability configuration not found in appsettings.");
                return result;
            }

            var availabilityRoot = new AvailabilityRoot();
            availabilitySection.Bind(availabilityRoot);
            var availability = new AvailabilityFile { Availability = availabilityRoot };

            var csvContent = await ReadStreamAsStringAsync(surveyCsvStream);
            var (responses, problems) = _plannerService.ParseSurveyCsv(csvContent);

            var planningResult = _plannerService.BuildPlan(availability, responses, problems);

            result.Plan = planningResult;
            result.IsSuccessful = !planningResult.Problems.Any(p =>
                p.Type.Equals("Csv", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Processing failed: {ex.Message}");
        }

        return result;
    }

    private static async Task<string> ReadStreamAsStringAsync(Stream stream)
    {
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }
}

public class UploadResult
{
    public bool IsSuccessful { get; set; }
    public PlanningResult? Plan { get; set; }
    public List<string> Errors { get; set; } = [];
}
