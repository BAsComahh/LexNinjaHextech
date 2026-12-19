using LexNinja2.LexNinja2Code.Api;
using LexNinja2.LexNinja2Code.Cards.Ancients;
using LexNinja2.LexNinja2Code.Cards.Basics;
using LexNinja2.LexNinja2Code.Cards.Rares;
using LexNinja2.LexNinja2Code.Cards.Tokens;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.SecondaryResources;

namespace LexNinjaHextech;

public sealed class YiCutUpgradeRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "sweepingBladeRune.png";

    public override Task AfterDamageGiven(PlayerChoiceContext context, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (dealer != Owner.Creature || target.Side == dealer.Side || cardSource is not (YiCut or ShadeCrossSlash))
            return Task.CompletedTask;

        Flash();
        LexHextechAudio.Play(LexHextechAudio.LexKelaPotion);
        return LexKela.Gain(Owner, 1, this);
    }
}

public sealed class ShakeHandsUpgradeRune : LexHextechRelicBase, ISecondaryResourceHookListener
{
    private int _freeHandCharges;
    protected override string HextechIconFile => "slapRune.png";
    public override bool ShowCounter => _freeHandCharges > 0;
    public override int DisplayAmount => _freeHandCharges;
    internal bool HasFreeHandCharge => _freeHandCharges > 0;

    public override Task BeforeCombatStart()
    {
        _freeHandCharges = 0;
        UpdateChargeState();
        return Task.CompletedTask;
    }

    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        bool free = card.Owner == Owner && _freeHandCharges > 0 && !card.EnergyCost.CostsX && NinjaHelper.IsHandRenShu(card);
        modifiedCost = free ? 0 : originalCost;
        return free;
    }

    public decimal ModifySecondaryResourceCost(SecondaryResourceCostContext context, decimal cost)
    {
        if (context.Definition.Id != LexKela.Id || context.Card.Owner != Owner
            || _freeHandCharges <= 0 || !NinjaHelper.IsHandRenShu(context.Card))
            return cost;

        return 0m;
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Card.Owner == Owner && !play.IsAutoPlay && play.IsFirstInSeries
            && _freeHandCharges > 0 && CanUseFreeHand(play.Card))
        {
            _freeHandCharges--;
            Flash();
            LexHextechAudio.Play(LexHextechAudio.SoCool);
            UpdateChargeState();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Card.Owner == Owner && play.Card is ShakeShakeHands)
        {
            _freeHandCharges++;
            Flash();
            UpdateChargeState();
        }
        return Task.CompletedTask;
    }

    private static bool CanUseFreeHand(CardModel card) =>
        NinjaHelper.IsHandRenShu(card) && (!card.EnergyCost.CostsX || card.Tags.Contains(NinjaTags.Ninjutsu));

    private void UpdateChargeState()
    {
        Status = _freeHandCharges > 0 ? RelicStatus.Active : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }
}

public sealed class SleeveLanBladeRune : LexHextechRelicBase
{
    private int _bladePlays;
    protected override string HextechIconFile => "swordsmanshipRune.png";
    public override bool ShowCounter => true;
    public override int DisplayAmount => _bladePlays;

    public override Task BeforeCombatStart()
    {
        _bladePlays = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Card.Owner != Owner || !NinjaHelper.IsBladeRenShu(play.Card))
            return;

        _bladePlays = (_bladePlays + 1) % 3;
        InvokeDisplayAmountChanged();
        if (_bladePlays == 0)
        {
            Flash();
            LexHextechAudio.Play(LexHextechAudio.LanBlade);
            var blade = Owner.Creature.CombatState!.CreateCard<LanBlade>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(blade, PileType.Hand, Owner);
        }
    }
}

public sealed class FuelSavingRune : LexHextechRelicBase
{
    private bool _used;
    protected override string HextechIconFile => "recycleBinRune.png";

    public override Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player == Owner)
            _used = false;
        return Task.CompletedTask;
    }

    internal bool UseAllowance()
    {
        if (_used)
            return false;
        _used = true;
        Flash();
        LexHextechAudio.Play(LexHextechAudio.Machine);
        return true;
    }
}

public sealed class NinjutsuMomentumRune : LexHextechRelicBase, ISecondaryResourceHookListener
{
    protected override string HextechIconFile => "condensedRadianceRune.png";

    public async Task AfterSecondaryResourceChanged(SecondaryResourceChangeContext context)
    {
        if (context.Player != Owner || context.Definition.Id != LexKela.Id || context.Delta <= 0
            || context.Reason != SecondaryResourceChangeReason.Gain)
            return;

        await PowerCmd.Apply<VigorPower>(new ThrowingPlayerChoiceContext(), Owner.Creature,
            context.Delta, Owner.Creature, null);
    }
}

public sealed class NinjaDeliveryRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "firstAidKitRune.png";

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner || !IsOwnersFirstTurn)
            return Task.CompletedTask;

        Flash();
        LexHextechAudio.Play(LexHextechAudio.Kfc);
        return AddRandomNinjaFoodToHand(Owner);
    }
}

public sealed class PeaShooterRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "sowUpgradeRune.png";
    protected override bool IsEasterEgg => true;

    public override Task AfterObtained() =>
        CardPileCmd.Add(Owner.RunState.CreateCard<HextechSheBuJin>(Owner), PileType.Deck);

    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        bool match = card.Owner == Owner && card is HextechSheBuJin;
        modifiedCost = match ? 0 : originalCost;
        return match;
    }
}

public sealed class MoneyComeRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "collectorRune.png";

    public override Task AfterObtained()
    {
        LexHextechAudio.Play(LexHextechAudio.MyMoney);
        return CardPileCmd.Add(Owner.RunState.CreateCard<GetPeopleTax>(Owner), PileType.Deck);
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Card.Owner == Owner && play.Card is GetPeopleTax)
        {
            Flash();
            LexHextechAudio.Play(LexHextechAudio.MyMoney);
        }
        return Task.CompletedTask;
    }
}

public sealed class XiangPiaoPiaoRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "oceanDragonSoulRune.png";

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner || Owner.Creature.IsDead || LexKela.Get(Owner) > 0)
            return Task.CompletedTask;

        Flash();
        LexHextechAudio.Play(LexHextechAudio.XiangPiaoPiao);
        return LexKela.Gain(Owner, 2, this);
    }
}

public sealed class FrogFrogNanoRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "smokestackUpgradeRune.png";
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<PoisonPower>()];

    public override Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner != Owner || Owner.Creature.IsDead || Owner.Creature.CombatState is not { } combat)
            return Task.CompletedTask;

        var enemies = combat.HittableEnemies.ToArray();
        if (enemies.Length == 0)
            return Task.CompletedTask;

        var target = Owner.RunState.Rng.CombatTargets.NextItem(enemies)!;
        Flash();
        LexHextechAudio.Play(LexHextechAudio.NanoExplosion);
        return PowerCmd.Apply<PoisonPower>(choiceContext, target, 4, Owner.Creature, null);
    }
}
