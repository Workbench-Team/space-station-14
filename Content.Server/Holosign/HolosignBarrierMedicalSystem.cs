using Content.Server.Popups;
using Content.Shared.Holosign;
using Content.Shared.Interaction;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;

namespace Content.Server.Holosign
{
    public sealed partial class HolosignBarrierMedicalSystem : EntitySystem
    {
        [Dependency] private IEntityManager _entManager = default!;
        [Dependency] private SharedInteractionSystem _interactionSystem = default!;

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<HolosignBarrierMedicalComponent, InteractHandEvent>(OnInteract);
        }

        private void OnInteract(EntityUid uid, HolosignBarrierMedicalComponent component, InteractHandEvent args)
        {
            if (!_interactionSystem.InRangeUnobstructed(args.User, args.Target))
                return;

            if (!_entManager.TryGetComponent(args.User, out ActorComponent? actor))
                return;
        }

    }
}
