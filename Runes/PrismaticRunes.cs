using HextechRunes;
using LexNinja2.LexNinja2Code.Api;
using LexNinja2.LexNinja2Code.Cards.Rares;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Combat.SecondaryResources;
using LexCharacter = LexNinja2.LexNinja2Code.Character.LexNinja2;

namespace LexNinjaHextech;

public sealed class AllArtsUnifiedRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "myriadManifestationsRune.png";

    public override bool TryModifyKeywordsInCombat(CardModel card, ISet<CardKeyword> keywords)
    {
        if (card.Owner != Owner || !(keywords.Contains(NinjaKeyword.Hand) || keywords.Contains(NinjaKeyword.Blade)
            || keywords.Contains(NinjaKeyword.Science) || card is HandOfGreed
            || card.Tags.Contains(CardTag.OstyAttack) || card.Tags.Contains(CardTag.Shiv)))
            return false;

        bool addedHand = keywords.Add(NinjaKeyword.Hand);
        return keywords.Add(NinjaKeyword.Blade) || addedHand;
    }
}

public sealed class DoubleCastRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "echoRune.png";

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount) =>
        card.Owner == Owner && LexHextechPatches.HasActiveNinjutsu(card) ? playCount + 1 : playCount;
}

public sealed class InfiniteChakraRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "infiniteLoopRune.png";
}

public sealed class GrandmasterShinobiRune : LexHextechRelicBase
{
    private HandBladeStyleTracker _style;
    private HandBladeStyle _freeStyle;
    private HashSet<CardPlay>? _pendingDraws;
    protected override string HextechIconFile => "bladeWaltzRune.png";

    public override Task BeforeCombatStart()
    {
        _pendingDraws = null;
        _style = default;
        _freeStyle = HandBladeStyle.None;
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side, ICombatState combatState)
    {
        if (side == Owner.Creature.Side)
        {
            _style = default;
            _freeStyle = HandBladeStyle.None;
        }
        return Task.CompletedTask;
    }

    public override Task AfterTurnEnd(PlayerChoiceContext context, CombatSide side)
    {
        if (side == Owner.Creature.Side)
            _freeStyle = HandBladeStyle.None;
        return Task.CompletedTask;
    }

    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        bool free = card.Owner == Owner && _freeStyle != HandBladeStyle.None
            && !card.EnergyCost.CostsX && (_freeStyle & HandBladeStyleTracker.GetStyle(card)) != 0;
        modifiedCost = free ? 0 : originalCost;
        return free;
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Card.Owner != Owner)
            return Task.CompletedTask;

        var style = HandBladeStyleTracker.GetStyle(play.Card);
        if (style == HandBladeStyle.None)
            return Task.CompletedTask;

        if (_style.Record(style))
            (_pendingDraws ??= new(ReferenceEqualityComparer.Instance)).Add(play);

        _freeStyle = style switch
        {
            HandBladeStyle.Hand => HandBladeStyle.Blade,
            HandBladeStyle.Blade => HandBladeStyle.Hand,
            _ => HandBladeStyle.Both
        };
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

public sealed class RepeaterRune : LexHextechRelicBase
{
    private Type? _previousCard;
    private HashSet<CardPlay>? _pendingRewards;
    protected override string HextechIconFile => "doubleExistenceRune.png";

    public override Task BeforeCombatStart()
    {
        _pendingRewards = null;
        _previousCard = null;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Card.Owner != Owner)
            return Task.CompletedTask;

        var cardType = play.Card.GetType();
        bool matched = _previousCard == cardType;
        _previousCard = cardType;
        if (!matched)
            return Task.CompletedTask;

        (_pendingRewards ??= new(ReferenceEqualityComparer.Instance)).Add(play);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (_pendingRewards?.Remove(play) != true)
            return;

        Flash();
        LexHextechAudio.Play(LexHextechAudio.More);
        await PlayerCmd.GainEnergy(1, Owner);
        await LexKela.Gain(Owner, 1, this);
        await CardPileCmd.Draw(context, 1, Owner);
    }
}

public sealed class InfinitePeaFormRune : LexHextechRelicBase
{
    protected override string HextechIconFile => "orbSymbiosisRune.png";
    protected override bool IsEasterEgg => true;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner || !IsOwnersFirstTurn)
            return;

        Flash();
        LexHextechAudio.Play(LexHextechAudio.SpyPeaShooter);
        var combat = Owner.Creature.CombatState!;
        CardModel[] cards = [combat.CreateCard<HextechSheBuJin>(Owner), combat.CreateCard<HextechOhZombie>(Owner)];
        foreach (var card in cards)
        {
            CardCmd.Upgrade(card);
            card.EnergyCost.SetThisCombat(0);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
        }
    }
}

public sealed class ScareFormUpgradeRune : AutoPlayFormsAtCombatStartRuneBase<ScareForm>
{
    public override string PackedIconPath => "res://HextechRunes/images/relics/demonFormUpgradeRune.png";
    protected override string BigIconPath => PackedIconPath;

    protected override bool IsAvailableForCharacter(Player player) => player.Character is LexCharacter;
}

public sealed class RewindNinjutsuRune : LexHextechRelicBase
{
    private sealed record Entry(CardModel Dupe, Creature? Target, int KelaX);

    private List<Entry> _recorded = [];
    private bool _recordingOpen;
    private Entry? _activeReplay;

    protected override string HextechIconFile => "ultimateRefreshRune.png";
    public override bool ShowCounter => _recorded.Count > 0;
    public override int DisplayAmount => _recorded.Count;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _recorded = [];
    }

    public override Task BeforeCombatStart() => ResetRecording();
    public override Task AfterCombatEnd(CombatRoom room) => ResetRecording();

    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side, ICombatState combatState) =>
        side == Owner.Creature.Side ? ResetRecording(open: true) : Task.CompletedTask;

    private Task ResetRecording(bool open = false)
    {
        _recorded.Clear();
        _recordingOpen = open;
        _activeReplay = null;
        UpdateCounter();
        return Task.CompletedTask;
    }

    private void UpdateCounter()
    {
        Status = ShowCounter ? RelicStatus.Active : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (_recordingOpen && play.Card.Owner == Owner && play.IsFirstInSeries
            && play.SecondaryResources().Activated("renShu"))
        {
            _recorded.Add(new Entry(play.Card.CreateDupe(Owner), play.Target, play.SecondaryResources().Value(LexKela.Id)));
            UpdateCounter();
        }
        return Task.CompletedTask;
    }

    internal int? ReplayX(CardModel card) =>
        _activeReplay is { } entry && ReferenceEquals(card, entry.Dupe) ? entry.KelaX : null;

    public override async Task BeforeTurnEnd(PlayerChoiceContext context, CombatSide side)
    {
        if (side != Owner.Creature.Side || !_recordingOpen || _recorded.Count == 0)
            return;

        var entries = _recorded.ToArray();
        _recorded.Clear();
        _recordingOpen = false;
        UpdateCounter();
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || Owner.Creature.CombatState is not { } combat)
            return;

        Flash();
        using var reverse = LexHextechAudio.BeginReverseScope();
        for (int i = entries.Length - 1; i >= 0; i--)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var entry = entries[i];
            var target = entry.Dupe.TargetType switch
            {
                TargetType.AnyEnemy when entry.Target is { IsAlive: true, IsHittable: true } enemy
                    && combat.HittableEnemies.Contains(enemy) => enemy,
                TargetType.AnyAlly when entry.Target is { IsAlive: true, IsPlayer: true } ally
                    && ally != Owner.Creature && combat.Allies.Contains(ally) => ally,
                _ => null
            };
            _activeReplay = entry;
            try
            {
                await CardCmd.AutoPlay(context, entry.Dupe, target);
            }
            finally
            {
                _activeReplay = null;
                if (entry.Dupe.Pile?.IsCombatPile == true)
                    await CardPileCmd.RemoveFromCombat(entry.Dupe, skipVisuals: true);
            }
        }
    }
}
