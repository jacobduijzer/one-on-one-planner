using OneOnOnePlanner.Domain;
using OneOnOnePlanner.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace OneOnOnePlanner.Web.Components.Pages;

public partial class Upload : ComponentBase
{
    [Inject]
    public UploadProcessingService UploadService { get; set; } = null!;

    private IBrowserFile? surveyFile;
    private UploadResult? uploadResult;
    private DateOnly week1Monday = DateOnly.FromDateTime(DateTime.Today);
    private string? statusMessage;
    private bool isProcessing;

    private void OnSurveyFileSelected(InputFileChangeEventArgs e)
    {
        surveyFile = e.File;
    }

    private async Task HandleUpload()
    {
        if (surveyFile == null)
        {
            statusMessage = "Please select a survey CSV file.";
            return;
        }

        isProcessing = true;
        statusMessage = "Processing files...";

        try
        {
            const long maxFileSize = 2 * 1024 * 1024;

            if (surveyFile.Size > maxFileSize)
            {
                statusMessage = "Survey CSV file is too large. Maximum 2 MB.";
                isProcessing = false;
                return;
            }

            using var surveyStream = surveyFile.OpenReadStream(maxFileSize);
            uploadResult = await UploadService.ProcessAsync(surveyStream);

            if (uploadResult.IsSuccessful)
            {
                statusMessage = $"Planning completed. Planned {uploadResult.Plan?.PlannedMeetings.Count ?? 0} meeting(s).";
            }
            else if (uploadResult.Errors.Count > 0 || uploadResult.Plan?.Problems.Count > 0)
            {
                statusMessage = "Planning completed with issues. Review the Problems table.";
            }
        }
        catch (Exception ex)
        {
            statusMessage = $"Upload failed: {ex.Message}";
        }
        finally
        {
            isProcessing = false;
        }
    }

    private string BuildIcsDownloadUrl(PlannedMeeting meeting)
    {
        var name = Uri.EscapeDataString(meeting.Name);
        var email = Uri.EscapeDataString(meeting.Email);
        var week = Uri.EscapeDataString(meeting.Slot.Week);
        var day = Uri.EscapeDataString(meeting.Slot.Day);
        var start = Uri.EscapeDataString(meeting.Slot.Start.ToString("HH:mm"));
        var end = Uri.EscapeDataString(meeting.Slot.End.ToString("HH:mm"));
        var weekStart = Uri.EscapeDataString(week1Monday.ToString("yyyy-MM-dd"));

        return $"/api/invites/meeting.ics?name={name}&email={email}&week={week}&day={day}&start={start}&end={end}&week1Monday={weekStart}";
    }

    private static int WeekOrder(string week) => week.ToLowerInvariant() switch
    {
        "week1" => 1,
        "week2" => 2,
        _ => 99
    };

    private static int DayOrder(string day) => day.ToLowerInvariant() switch
    {
        "monday" => 1,
        "tuesday" => 2,
        "wednesday" => 3,
        "thursday" => 4,
        "friday" => 5,
        _ => 99
    };
}
