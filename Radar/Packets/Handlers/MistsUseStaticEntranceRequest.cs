using VRise.Network;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    // Op 477 (OpenRadar operationcodes.go). OpenRadar's EventRouter.js onRequest only reacts
    // when [1] == 8, and treats "[2] present" as the lethal entrance. Neither rule is
    // documented upstream; both are copied as-is (unverified against B's game version).
    public class MistsUseStaticEntranceRequest : BaseOperation
    {
        public MistsUseStaticEntranceRequest(Dictionary<byte, object> parameters) : base(parameters)
        {
            IsEntranceUse = parameters.TryGetValue(1, out object kind) && kind != null
                            && long.TryParse(kind.ToString(), out long k) && k == 8;
            Lethal = parameters.ContainsKey(2);
        }

        public bool IsEntranceUse { get; }
        public bool Lethal { get; }
    }
}
