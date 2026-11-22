using Robust.Shared.GameStates;

namespace Content.Shared.Holosign
{
    [RegisterComponent, NetworkedComponent]
    public sealed partial class HolosignBarrierComponent : Component
    {
        /// <summary>
        /// Solution to notify Holoprojector about holobarrier remove.
        /// </summary>
        [ViewVariables]
        public EntityUid Holoprojector = new();
    }
}
