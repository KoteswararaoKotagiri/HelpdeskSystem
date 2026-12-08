using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.API.Controllers
{

    // Background jobs for the admin screen: what is scheduled, when it last ran, and "run now".
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = RoleNames.Admin)]
    public class JobsController : ApiControllerBase
    {
        private readonly IBackgroundJobAdmin _jobs;

        public JobsController(IBackgroundJobAdmin jobs)
        {
            _jobs = jobs;
        }

        [HttpGet]
        public IActionResult GetJobs()
        {
            return Ok(_jobs.GetRecurringJobs());
        }

        [HttpPost("{jobId}/run")]
        public IActionResult RunNow(string jobId)
        {
            return _jobs.Trigger(jobId)
                ? Ok(new { message = "The job was started." })
                : Error(StatusCodes.Status404NotFound, "Job not found.");
        }
    }
}
