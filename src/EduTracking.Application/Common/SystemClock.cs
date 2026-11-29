using EduTracking.Domain.Common;

namespace EduTracking.Application.Common;

internal sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
