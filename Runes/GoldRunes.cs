using HextechRunes;
using LexNinja2.LexNinja2Code.Api;
using LexNinja2.LexNinja2Code.Cards.Commons;
using LexNinja2.LexNinja2Code.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using LexCharacter = LexNinja2.LexNinja2Code.Character.LexNinja2;

namespace LexNinjaHextech;

public sealed class AngrySnakeBiteUpgradeRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "snakebiteUpgradeRune.png";
}

public sealed class IAmSandWallRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "tanksShieldRune.png";
}

public sealed class IndustrialRevolutionRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "tankEngineRune.png";

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Card.Owner == Owner && !play.IsAutoPlay && play.IsFirstInSeries
            && LexHextechPatches.TryConsumeScienceReduction(play.Card, out var reduction))
        {
            Flash();
            LexHextechAudio.Play(LexHextechAudio.Machine);
            await CreatureCmd.GainBlock(Owner.Creature, reduction * 4, ValueProp.Unpowered, play);
        }
    }
}

public sealed class HandBladeHarmonyRune : LexHextechRelicBase
{
    private HandBladeStyleTracker _style;
    private HashSet<CardPlay>? _pendingDraws;
    protected override string HextechIconFile => "chainInSleeveRune.png";

    public override Task BeforeCombatStart()
    {
        _pendingDraws = null;
        _style = default;
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side, ICombatState combatState)
    {
        if (side == Owner.Creature.Side)
            _style = default;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Card.Owner == Owner && _style.Record(HandBladeStyleTracker.GetStyle(play.Card)))
            (_pendingDraws ??= new(ReferenceEqualityComparer.Instance)).Add(play);
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (_pendingDraws?.Remove(play) != true)
            return Task.CompletedTask;

        Flash();
        LexHextechAudio.Play(LexHextechAudio.Hia);
        return CardPileCmd.Draw(context, 1, Owner);
    }
}

public sealed class SharpenBladeRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "hundredRefinementsRune.png";

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Card.Owner != Owner || !NinjaHelper.IsBladeRenShu(play.Card))
            return Task.CompletedTask;

        Flash();
        LexHextechAudio.Play(LexHextechAudio.SharpenToKill);
        return PowerCmd.Apply<BladePowerUp>(context, Owner.Creature, 1, Owner.Creature, play.Card);
    }
}

public sealed class CrazyThursdayVipRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "goldCardCustomerRune.png";

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner)
            return Task.CompletedTask;

        Flash();
        LexHextechAudio.Play(LexHextechAudio.Kfc);
        return AddRandomNinjaFoodToHand(Owner);
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play) =>
        play.Card.Owner == Owner && play.Card.Tags.Contains(NinjaTags.Food)
            ? PowerCmd.Apply<StrengthPower>(context, Owner.Creature, 1, Owner.Creature, play.Card)
            : Task.CompletedTask;
}

public sealed class OldEightBurgerRune : CardUpgradeRuneBase<GonnaEatShit>
{
    public override string PackedIconPath => "res://HextechRunes/images/relics/ourHealingRune.png";
    protected override string BigIconPath => PackedIconPath;

    protected override bool IsAvailableForCharacter(Player player) => player.Character is LexCharacter;
}

public sealed class TooPainfulRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "deathWarrantRune.png";
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (Owner.Creature.CombatState is null || power.Owner != Owner.Creature || Owner.Creature.IsDead)
            return Task.CompletedTask;
        if (power is ITemporaryPower || amount == 0m || power.GetTypeForAmount(amount) != PowerType.Debuff)
            return Task.CompletedTask;
        if (amount < 0m && applier == Owner.Creature && cardSource is null)
            return Task.CompletedTask;

        return TriggerPain(choiceContext);
    }

    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner.Creature || target.IsDead || target.CombatState is null || result.UnblockedDamage <= 0)
            return Task.CompletedTask;

        bool selfInflicted = dealer == Owner.Creature || (dealer is null && cardSource?.Owner == Owner);
        return selfInflicted ? TriggerPain(choiceContext) : Task.CompletedTask;
    }

    private async Task TriggerPain(PlayerChoiceContext context)
    {
        Flash();
        LexHextechAudio.Play(LexHextechAudio.Painful);
        await LexKela.Gain(Owner, 2, this);
        await PowerCmd.Apply<StrengthPower>(context, Owner.Creature, 1, Owner.Creature, null);
    }
}
