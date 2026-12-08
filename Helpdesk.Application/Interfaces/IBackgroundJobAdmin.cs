namespace Helpdesk.Application.Interfaces
{
    // Lets the admin screen see the recurring background jobs and start one by hand.
    // Implemented in Infrastructure on top of Hangfire; no Hangfire types leak into this layer.
    public interface IBackgroundJobAdmin
    {
        IReadOnlyList<BackgroundJobDto> GetRecurringJobs();

        // Queues the job to run now. Returns false when no job has that id.
        bool Trigger(string jobId);
    }

    public class BackgroundJobDto
    {
        public string Id { get; set; } = string.Empty;

        // What the job does, in plain words.
        public string Description { get; set; } = string.Empty;

        // Cron expression from the "Hangfire:Schedules" settings.
        public string Schedule { get; set; } = string.Empty;

        public DateTime? LastRunAt { get; set; }

        // "Succeeded", "Failed", "Processing"... Empty when the job has not run yet.
        public string LastRunState { get; set; } = string.Empty;

        public DateTime? NextRunAt { get; set; }

        public string? Error { get; set; }
    }
}
