using VRise.Network;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>Writes the first <c>limit</c> events of one code to parse_errors.log; changes nothing else.</summary>
    public class LogOnlyEventHandler : EventPacketHandler<LogOnlyEvent>
    {
        private readonly int code;
        private readonly string tag;
        private readonly int limit;
        private int logged;

        public LogOnlyEventHandler(int code, string tag, int limit) : base(code)
        {
            this.code = code;
            this.tag = tag;
            this.limit = limit;
        }

        protected override Task OnActionAsync(LogOnlyEvent value)
        {
            if (logged < limit)
            {
                logged++;
                VRise.Tools.ParseErrorLogger.LogWarning(tag, $"{code} {value.Values}");
            }
            return Task.CompletedTask;
        }
    }
}
