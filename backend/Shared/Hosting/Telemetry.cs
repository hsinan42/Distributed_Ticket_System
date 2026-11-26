using System.Diagnostics;

namespace Ticketing.Shared.Hosting;

public static class Telemetry
{
    public const string MessagingSourceName = "Ticketing.Messaging";

    public static readonly ActivitySource Messaging = new(MessagingSourceName);
}
