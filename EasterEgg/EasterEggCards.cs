using Godot;
using LexNinja2.LexNinja2Code.Api;
using LexNinja2.LexNinja2Code.Character;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace LexNinjaHextech;

[RegisterCard(typeof(LexNinja2CardPool), Inherit = true)]
public abstract class HextechEasterEggCard(int cost, CardRarity rarity)
    : ModCardTemplate(cost, CardType.Skill, rarity, TargetType.Self)
{
    protected bool PowersCoexist => Owner.GetRelic<InfinitePeaFormRune>() is not null;

    protected async Task ApplyStacks<TPrimary, TOpposite>(PlayerChoiceContext context, int gain)
        where TPrimary : PowerModel
        where TOpposite : PowerModel
    {
        var owner = Owner.Creature;
        int primary = owner.GetPowerAmount<TPrimary>();
        int opposite = owner.GetPowerAmount<TOpposite>();
        if (PowersCoexist)
        {
            int target = Math.Max(primary, opposite) + gain;
            await PowerCmd.Apply<TPrimary>(context, owner, target - primary, owner, this);
            await PowerCmd.Apply<TOpposite>(context, owner, target - opposite, owner, this);
            return;
        }

        if (opposite > 0)
            await PowerCmd.Remove<TOpposite>(owner);
        await PowerCmd.Apply<TPrimary>(context, owner, gain + opposite, owner, this);
    }
}

public sealed class HextechSheBuJin() : HextechEasterEggCard(1, CardRarity.Common)
{
    public override CardAssetProfile AssetProfile => EasterEggAssets.Portrait("SheBuJin");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<HextechPeaShooterPower>(2)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<HextechPeaShooterPower>(), HoverTipFactory.FromPower<HextechZombiePower>()];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        EasterEggAssets.PlayAudio("SheBuJin.mp3");
        await ApplyStacks<HextechPeaShooterPower, HextechZombiePower>(
            context, DynamicVars[nameof(HextechPeaShooterPower)].IntValue);
        if (Owner.Creature.GetPower<HextechPeaShooterPower>() is { } power)
            await power.Shoot(context, 2);
    }

    protected override void OnUpgrade() => DynamicVars[nameof(HextechPeaShooterPower)].UpgradeValueBy(1);
}

public sealed class HextechOhZombie() : HextechEasterEggCard(1, CardRarity.Uncommon)
{
    public override CardAssetProfile AssetProfile => EasterEggAssets.Portrait("OhZombie");
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<HextechZombiePower>(2)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<HextechZombiePower>(), HoverTipFactory.FromPower<HextechPeaShooterPower>()];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        EasterEggAssets.PlayAudio("OhZombie.mp3");
        await ApplyStacks<HextechZombiePower, HextechPeaShooterPower>(
            context, DynamicVars[nameof(HextechZombiePower)].IntValue);
        await CreatureCmd.GainBlock(Owner.Creature, Owner.Creature.GetPowerAmount<HextechZombiePower>() * 2,
            ValueProp.Unpowered, play);
    }

    protected override void OnUpgrade() => DynamicVars[nameof(HextechZombiePower)].UpgradeValueBy(1);
}

internal static class EasterEggAssets
{
    internal static string TexturePath(string name)
    {
        var original = $"res://{LexHextechMod.Id}/original/{name}.res";
        return ResourceLoader.Exists(original) ? original : $"res://{LexHextechMod.Id}/art/{name}.res";
    }

    internal static CardAssetProfile Portrait(string name)
    {
        var path = TexturePath(name);
        return new CardAssetProfile(PortraitPath: path, BetaPortraitPath: path);
    }

    internal static void PlayAudio(string name) => LexHextechAudio.Play(name);
}
