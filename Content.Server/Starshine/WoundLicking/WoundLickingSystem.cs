//using Content.Server.Disease.Components;
//using Content.Server.Disease;

using System.Linq;
using Content.Server.Popups;
using Content.Shared.Actions;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;
using WoundLickingActionEvent = Content.Shared.Starshine.WoundLicking.WoundLickingActionEvent;
using WoundLickingDoAfterEvent = Content.Shared.Starshine.WoundLicking.WoundLickingDoAfterEvent;

namespace Content.Server.Starshine.WoundLicking
{
    /// <summary>
    /// "Lick your or other felinid wounds. Reduce bleeding, but unsanitary and can cause diseases."
    /// </summary>
    public sealed partial class WoundLickingSystem : EntitySystem
    {
        [Dependency] private SharedDoAfterSystem _doAfterSystem = default!;
        [Dependency] private PopupSystem _popupSystem = default!;
//        [Dependency] private DiseaseSystem _disease = default!;
        [Dependency] private SharedActionsSystem _actionsSystem = default!;
        [Dependency] private IRobustRandom _random = default!;
        [Dependency] private BloodstreamSystem _bloodstreamSystem = default!;

        public override void Initialize()
        {
            base.Initialize();
            SubscribeLocalEvent<WoundLickingComponent, MapInitEvent>(OnMapInit);
            SubscribeLocalEvent<WoundLickingComponent, ComponentRemove>(OnRemove);
            SubscribeLocalEvent<WoundLickingComponent, WoundLickingDoAfterEvent>(OnDoAfter);
            SubscribeLocalEvent<WoundLickingComponent, WoundLickingActionEvent>(OnActionPerform);
        }

        private void OnMapInit(EntityUid uid, WoundLickingComponent comp, MapInitEvent args)
        {
            _actionsSystem.AddAction(uid, ref comp.WoundLickingActionEntity, comp.WoundLickingAction);
        }

        private void OnRemove(EntityUid uid, WoundLickingComponent comp, ComponentRemove args)
        {
            _actionsSystem.RemoveAction(uid, comp.WoundLickingActionEntity);
        }

        private void OnActionPerform(Entity<WoundLickingComponent> ent, ref WoundLickingActionEvent args)
        {
            if (args.Handled)
                return;

            args.Handled = true;
            var performer = args.Performer;
            //var target = args.Target;

            // Ensure components
            if (
                !TryComp<WoundLickingComponent>(performer, out var woundLicking) ||
                !TryComp<BloodstreamComponent>(performer, out var bloodstream) ||
                !TryComp<MobStateComponent>(performer, out var mobState)
            )
                return;

            // Check target
            if (mobState.CurrentState == MobState.Dead)
                return;

            // Check "CanApplyOnSelf" field
            /*if (performer == target & !woundLicking.CanApplyOnSelf)
            {
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-yourself-impossible"),
                    performer, Filter.Entities(performer), true);
                return;
            }

            // Check "CanApplyOnOther" field
            if (performer != target & !woundLicking.CanApplyOnOther)
            {
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-other-impossible"),
                    performer, Filter.Entities(performer), true);
                return;
            }
            */

            if (woundLicking.ReagentWhitelist.Any() &&
                !woundLicking.ReagentWhitelist.Contains(bloodstream.BloodReferenceSolution.FirstOrDefault().Reagent.Prototype)
            ) return;

            // Check bloodstream
            if (bloodstream.BleedAmount == 0)
            {
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-yourself-no-wounds"),
                    performer, performer);
                return;

                /*
                if (performer == target)
                {
                    _popupSystem.PopupEntity(Loc.GetString("lick-wounds-yourself-no-wounds"),
                        performer, performer);
                    return;
                }
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-performer-no-wounds", ("target", target)),
                    performer, performer);
                return;
                */
            }

            // Popup


            //if (target == performer)
            //{
                // Applied on yourself
                var performerIdentity = Identity.Entity(performer, EntityManager);
                var otherFilter = Filter.Pvs(performer, entityManager: EntityManager)
                    .RemoveWhereAttachedEntity(e => e == performer);

                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-yourself-begin"),
                performer, performer);
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-yourself-other-begin", ("performer", performerIdentity)),
                    performer, otherFilter, true);
                /*
            }
            else
            {
                // Applied on someone else
                var targetIdentity = Identity.Entity(target, EntityManager);
                var performerIdentity = Identity.Entity(performer, EntityManager);
                var otherFilter = Filter.Pvs(performer, entityManager: EntityManager)
                    .RemoveWhereAttachedEntity(e => e == performer || e == target);

                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-performer-begin", ("target", targetIdentity)),
                performer, performer);
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-target-begin", ("performer", performerIdentity)),
                    target, target);
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-other-begin", ("performer", performerIdentity), ("target", targetIdentity)),
                    performer, otherFilter, true);
            }*/

            // DoAfter
            _doAfterSystem.TryStartDoAfter(new DoAfterArgs(EntityManager, performer, woundLicking.Delay, new WoundLickingDoAfterEvent(), performer, target: performer)
            {
                BreakOnMove = true,
                BreakOnDamage = true
            });
        }

        private void OnDoAfter(EntityUid uid, WoundLickingComponent comp, WoundLickingDoAfterEvent args)
        {
            if (args.Cancelled || args.Handled)
            {
                return;
            }
            if (TryComp<BloodstreamComponent>(args.Args.Target, out var bloodstream))
                LickWound(uid, (args.Args.Target.Value, bloodstream), comp);
        }

        private void LickWound(EntityUid performer, Entity<BloodstreamComponent> target, WoundLickingComponent comp)
        {
            // The more you heal, the more is disease chance
            // For 15 maxHeal and 50% diseaseChance
            //  Heal 15 > chance 50%
            //  Heal 7.5 > chance 25%
            //  Heal 0 > chance 0%

            var bloodstream = target.Comp;
            var healed = bloodstream.BleedAmount;
            if (comp.MaxHeal - bloodstream.BleedAmount < 0)
                healed = comp.MaxHeal;
/*            var chance = comp.DiseaseChance * (1 / comp.MaxHeal * healed);

            if (comp.DiseaseChance > 0f & comp.PossibleDiseases.Any())
            {
                if (TryComp<DiseaseCarrierComponent>(target, out var disCarrier))
                {
                    var diseaseName = comp.PossibleDiseases[_random.Next(0, comp.PossibleDiseases.Count)];
                    _disease.TryInfect(disCarrier, diseaseName, chance);
                }
            }
*/
            _bloodstreamSystem.TryModifyBleedAmount((target.Owner, bloodstream), -healed);

            if (performer == target.Owner)
            {
                // Applied on yourself
                var performerIdentity = Identity.Entity(performer, EntityManager);
                var otherFilter = Filter.Pvs(performer, entityManager: EntityManager)
                    .RemoveWhereAttachedEntity(e => e == performer);

                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-yourself-success"),
                performer, performer);
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-yourself-other-success", ("performer", performerIdentity)),
                    performer, otherFilter, true);
            }
            else
            {
                // Applied on someone else
                var targetIdentity = Identity.Entity(target, EntityManager);
                var performerIdentity = Identity.Entity(performer, EntityManager);
                var otherFilter = Filter.Pvs(performer, entityManager: EntityManager)
                    .RemoveWhereAttachedEntity(e => e == performer || e == target.Owner);

                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-performer-success", ("target", targetIdentity)),
                performer, performer);
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-target-success", ("performer", performerIdentity)),
                    target, target);
                _popupSystem.PopupEntity(Loc.GetString("lick-wounds-other-success", ("performer", performerIdentity), ("target", targetIdentity)),
                    performer, otherFilter, true);
            }
        }
    }
}
