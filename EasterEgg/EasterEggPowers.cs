using LexNinja2.LexNinja2Code.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace LexNinjaHextech;

[RegisterPower(Inherit = true)]
public abstract class HextechEasterEggPower : ModPowerTemplate
{
    protected abstract string IconName { get; }
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerAssetProfile AssetProfile
    {
        get
        {
            var path = EasterEggAssets.TexturePath(IconName);
            return new PowerAssetProfile(IconPath: path, BigIconPath: path);
        }
    }
}

public sealed class HextechPeaShooterPower : HextechEasterEggPower
{
    protected override string IconName => "PeaShooter84";

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || !participants.Contains(Owner))
            return;

        EasterEggAssets.PlayAudio("ShootOnThis.mp3");
        await Shoot(context, Owner.HasPower<ShitPower>() ? 4 : 2);
    }

    internal async Task Shoot(PlayerChoiceContext context, int damage)
    {
        if (!Owner.IsAlive)
            return;

        Flash();
        for (int i = 0, shots = Amount; i < shots; i++)
        {
            var targets = CombatState.HittableEnemies.ToArray();
            if (targets.Length == 0)
                break;
            var target = Owner.Player!.RunState.Rng.CombatTargets.NextItem(targets)!;
            await CreatureCmd.Damage(context, target, damage, ValueProp.Unpowered, Owner);
        }
    }
}

public sealed class HextechZombiePower : HextechEasterEggPower
{
    protected override string IconName => "Zombie84";

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || !participants.Contains(Owner)
            || Owner.Player?.GetRelic<InfinitePeaFormRune>() is null)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount * 2, ValueProp.Unpowered, null);
    }
}
