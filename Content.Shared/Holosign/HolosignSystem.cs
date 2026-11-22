using Content.Shared.Destructible; // Starshine-Using
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events; // Starshine-Using
using Content.Shared.Popups; // Starshine-Using
using Content.Shared.Power.EntitySystems; // Starshine-Using
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components; // Starshine-Using
using Content.Shared.Storage;
using Content.Shared.Verbs; // Starshine-Using
using Robust.Shared.Audio; // Starshine-Using
using Robust.Shared.Audio.Systems; // Starshine-Using
using Robust.Shared.Network;
using Robust.Shared.Utility; // Starshine-Using

namespace Content.Shared.Holosign;

public sealed partial class HolosignSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedPopupSystem _popupSystem = default!; // Starshine-Dependency-Start
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBatterySystem _battery = default!; // Starshine-Dependency-End

    // Starshine-Changes-Start
    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<HolosignProjectorComponent> ent, ref AfterInteractEvent args)
    {
        if (!args.CanReach)
        {
            _popupSystem.PopupEntity(Loc.GetString("holoprojector-component-player-cannot-reach-message"), args.User, args.User);
            return;
        }

        // Not a holosign or holosign what put on map by mapper.
        if(args.Target == null || !HasComp<HolosignBarrierComponent>(args.Target.Value))
        {
            return;
        }

        if(!ent.Comp.Children.Contains(args.Target.Value))
        {
            _popupSystem.PopupEntity(Loc.GetString("holoprojector-component-player-not-a-child"), args.User, args.User);
            return;
        }

        // Would be fun see removing holoprojection without holosign component.
        QueueDel(args.Target.Value);
        _popupSystem.PopupEntity(Loc.GetString("holoprojector-component-holosign-removed"), args.User, args.User);
        UpdateCellDrawState(ent, ent.Comp.Children.Count != 0);

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnUse(Entity<HolosignProjectorComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (ent.Comp.Children.Count == 0)
        {
            _popupSystem.PopupEntity(Loc.GetString("holoprojector-component-holosigns-none"), args.User, args.User);
            return;
        }

        ClearHolosignsVerb(ent);
        _popupSystem.PopupEntity(Loc.GetString("holoprojector-component-holosigns-cleared"), args.User, args.User);

        args.Handled = true;
    }
    // Starshine-Changes-End

    [SubscribeLocalEvent]
    private void OnExamine(Entity<HolosignProjectorComponent> ent, ref ExaminedEvent args)
    {
        // TODO: This should probably be using an itemstatus
        // TODO: I'm too lazy to do this rn but it's literally copy-paste from emag.
        //var charges = _powerCell.GetRemainingUses(ent.Owner, ent.Comp.ChargeUse); // Commented-Upstream
        //var maxCharges = _powerCell.GetMaxUses(ent.Owner, ent.Comp.ChargeUse); // Commented-Upstream

        var children = ent.Comp.Children.Count; // Starshine-Changes
        var max = ent.Comp.MaxSigns; // Starshine-Changes

        using (args.PushGroup(nameof(HolosignProjectorComponent)))
        {
            args.PushMarkup(Loc.GetString("holoprojector-component-examine", ("amount", children), ("max", max))); // Starshine-Changes

            // Commented-Upstream-Start
            //args.PushMarkup(Loc.GetString("limited-charges-charges-remaining", ("charges", charges)));

            //if (charges > 0 && charges == maxCharges)
            //{
            //    args.PushMarkup(Loc.GetString("limited-charges-max-charges"));
            //}
            // Commented-Upstream-End
        }
    }

    [SubscribeLocalEvent]
    private void OnBeforeInteract(Entity<HolosignProjectorComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled
            || !args.CanReach // prevent placing out of range
            || HasComp<StorageComponent>(args.Target) // if it's a storage component like a bag, we ignore usage so it can be stored
            || HasComp<HolosignBarrierComponent>(args.Target) // Starshine-Changes
            || !_powerCell.TryUseCharge(ent.Owner, ent.Comp.DrawRatePerHolo, user: args.User, predicted: true) // if no battery or no charge, doesn't work // Starshine-Changes: Replaced "ent.Comp.ChargeUse" with "ent.Comp.DrawRatePerHolo"
            )
            return;

        // Starshine-Changes-Start
        if(ent.Comp.Children.Count >= ent.Comp.MaxSigns)
        {
            _popupSystem.PopupEntity(Loc.GetString("holoprojector-component-holosigns-limit"), args.User, args.User);
        }
        else
        {
            // Starshine-Changes-End

            // overlapping of the same holo on one tile remains allowed to allow holofan refreshes
            if (ent.Comp.PredictedSpawn || _net.IsServer)
            {
                // Starshine-Changes: Added "var holoUid ="
                var holoUid = PredictedSpawnAtPosition(ent.Comp.SignProto, args.ClickLocation);

                // Starshine-Changes-Start
                var holoComp = EnsureComp<HolosignBarrierComponent>(holoUid);
                holoComp.Holoprojector = ent.Owner;
                ent.Comp.Children.Add(holoUid);
                UpdateCellDrawState(ent, ent.Comp.Children.Count != 0);
            }
            // Starshine-Changes-End

            args.Handled = true;
        }
    }

    // Starshine-Changes-Start
    private void ClearHolosignsVerb(Entity<HolosignProjectorComponent> ent)
    {
        UpdateCellDrawState(ent, false);

        // Should be cleared by OnChildRemove event?
        foreach (var child in ent.Comp.Children.ToArray())
        {
            if(!Deleted(child))
            {
                QueueDel(child);
            }
        }
    }

    private void UpdateCellDrawState(Entity<HolosignProjectorComponent> ent, bool activated)
    {
        _powerCell.TrySetDrawRate(ent.Owner, ent.Comp.DrawRatePerHolo * ent.Comp.Children.Count);
        _powerCell.SetDrawEnabled(ent.Owner, activated);
    }

    [SubscribeLocalEvent]
    private void OnOutOfPower(Entity<HolosignProjectorComponent> ent, ref PowerCellSlotEmptyEvent args)
    {
        if (ent.Comp.Children.Count == 0)
            return;

        if (_powerCell.TryGetBatteryFromSlot(ent.Owner, out var batteryEnt))
        {
            var drawComp = Comp<PowerCellDrawComponent>(ent.Owner);
            if (!_powerCell.TryUseCharge(ent.Owner, drawComp.DrawRate))
                _battery.SetCharge(batteryEnt.Value.AsNullable(), 0);
        }

        ClearHolosignsVerb(ent);
        _audio.PlayPvs(_audio.ResolveSound(new SoundPathSpecifier("/Audio/Machines/buzz-two.ogg")), ent.Owner);
        _popupSystem.PopupEntity(Loc.GetString("holoprojector-component-oop"),
            ent.Owner,
            PopupType.SmallCaution);
    }

    [SubscribeLocalEvent]
    private void OnRemove(Entity<HolosignProjectorComponent> ent, ref ComponentRemove args)
    {
        foreach (var child in ent.Comp.Children.ToArray())
        {
            if(!Deleted(child))
            {
                QueueDel(child);
            }
        }
    }

    [SubscribeLocalEvent]
    private void AddClearVerb(Entity<HolosignProjectorComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        if (ent.Comp.Children.Count == 0)
            return;

        Verb clear = new ()
        {
            Act = () => ClearHolosignsVerb(ent),
            Text = Loc.GetString("holoprojector-component-verb-clear"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/rotate_cw.svg.192dpi.png")),
            Priority = 1,
            CloseMenu = true, // allow for easy double rotations.
        };
        args.Verbs.Add(clear);
    }

    [SubscribeLocalEvent]
    private void OnChildRemove(Entity<HolosignBarrierComponent> ent, ref ComponentRemove args)
    {
        if(Deleted(ent.Comp.Holoprojector))
            return;

        // Holoprojector without Holoprojector component. BRUH
        if (!TryComp(ent.Comp.Holoprojector, out HolosignProjectorComponent? holoprojector))
            return;

        holoprojector.Children.Remove(ent.Owner);
        UpdateCellDrawState((ent.Comp.Holoprojector, holoprojector), holoprojector.Children.Count != 0);
    }

    [SubscribeLocalEvent]
    private void OnChildDestroyed(Entity<HolosignBarrierComponent> ent, ref DestructionEventArgs args)
    {
        if(Deleted(ent.Comp.Holoprojector))
            return;

        // Holoprojector without Holoprojector component. BRUH
        if (!TryComp(ent.Comp.Holoprojector, out HolosignProjectorComponent? holoprojector))
            return;

        holoprojector.Children.Remove(ent.Owner);
        UpdateCellDrawState((ent.Comp.Holoprojector, holoprojector), holoprojector.Children.Count != 0);
    }

    // Starshine-Changes-End
}
