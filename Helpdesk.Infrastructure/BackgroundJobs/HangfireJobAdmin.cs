using Hangfire;
using Hangfire.Storage;
using Helpdesk.Application.Interfaces;

namespace Helpdesk.Infrastructure.BackgroundJobs
{
    // Reads the recurring jobs straight from Hangfire's storage, so the admin screen shows
    // what is really scheduled and when each job last ran.
    public class HangfireJobAdmin : IBackgroundJobAdmin
    {
        public IReadOnlyList<BackgroundJobDto> GetRecurringJobs()
        {
            using var connection = Connect();

            if (connection is null)
            {
                return new List<BackgroundJobDto>();
            }

            return connection.GetRecurringJobs()
                .OrderBy(job => job.Id)
                .Select(job => new BackgroundJobDto
                {
                    Id = job.Id,
                    Description = HangfireServiceExtensions.JobDescriptions.GetValueOrDefault(job.Id, string.Empty),
                    Schedule = job.Cron ?? string.Empty,
                    LastRunAt = job.LastExecution,
                    LastRunState = job.LastJobState ?? string.Empty,
                    NextRunAt = job.NextExecution,
                    Error = job.Error
                })
                .ToList();
        }

        public bool Trigger(string jobId)
        {
            using var connection = Connect();

            if (connection is null || connection.GetRecurringJobs().All(job => job.Id != jobId))
            {
                return false;
            }

            RecurringJob.TriggerJob(jobId);
            return true;
        }

        // Null when Hangfire is switched off (Hangfire:Enabled = false, used by the automated tests).
        private static IStorageConnection? Connect()
        {
            try
            {
                return JobStorage.Current.GetConnection();
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }
}
