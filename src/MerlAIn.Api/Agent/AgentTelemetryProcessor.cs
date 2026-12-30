using System.Diagnostics;
using OpenTelemetry;

namespace MerlAIn.Api.Agent;

/// <summary>Removes provider exception messages from exported agent spans.</summary>
internal sealed class AgentTelemetryProcessor : BaseProcessor<Activity>
{
    public override void OnEnd(Activity activity)
    {
        if (activity.Source.Name == RulesAgent.TelemetrySourceName)
        {
            if (activity.Status == ActivityStatusCode.Error)
            {
                activity.SetStatus(ActivityStatusCode.Error);
            }

            activity.SetTag("error.message", null);
        }
    }
}
