using Helpdesk.Domain.Common;

namespace Helpdesk.Domain.Entities.Masters
{
    public class Role : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        // Fixed identifier. The three built-in codes are in RoleCodes.
        public string Code { get; set; } = string.Empty;

        public bool IsActive { get; set; }
    }
}
