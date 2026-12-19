using HextechRunes;
using LexNinja2.LexNinja2Code.Api;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using LexCharacter = LexNinja2.LexNinja2Code.Character.LexNinja2;

namespace LexNinjaHextech;

internal static class LexHextechAudio
{
    internal const string BigSandWall = "BigSandWall.mp3";
    internal const string Happy = "Happy~.mp3";
    internal const string Hia = "Hia.mp3";
    internal const string Kfc = "KFC.mp3";
    internal const string LanBlade = "LanBlade.mp3";
    internal const string LexKelaPotion = "LexKelaPotion.mp3";
    internal const string Machine = "machine.mp3";
    internal const string More = "MORE!!!.mp3";
    internal const string MyMoney = "MyMoney.mp3";
    internal const string NanoExplosion = "NanoExplosion.mp3";
    internal const string Painful = "Painful.mp3";
    internal const string SharpenToKill = "SharpenToKill.mp3";
    internal const string SoCool = "SoCool.mp3";
    internal const string SpyPeaShooter = "SpyPeaShooter.mp3";
    internal const string XiangPiaoPiao = "XiangPiaoPiao.mp3";

    internal static readonly string[] AllRuneClips =
    [
        BigSandWall, Happy, Hia, Kfc, LanBlade, LexKelaPotion, Machine, More,
        MyMoney, NanoExplosion, Painful, SharpenToKill, SoCool, SpyPeaShooter, XiangPiaoPiao
    ];

    internal static string Path(string fileName) => $"res://LexNinja2/audio/{fileName}";

    internal static void Play(string fileName) => NinjaAudio.Play(Path(fileName));
}

public abstract class LexHextechRelicBase : HextechRelicBase
{
    protected abstract string HextechIconFile { get; }
    public override string PackedIconPath => $"res://HextechRunes/images/relics/{HextechIconFile}";
    protected override string BigIconPath => PackedIconPath;
    protected virtual bool IsEasterEgg => false;

    public override bool IsAvailableForPlayer(Player player) =>
        player.Character is LexCharacter && (!IsEasterEgg || !LexHextechSettings.DisableEasterEggContent);

    protected static async Task AddRandomNinjaFoodToHand(Player owner)
    {
        var candidates = ModelDb.CardPool<TokenCardPool>()
            .GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint)
            .Where(card => card.Tags.Contains(NinjaTags.Food));
        foreach (var card in CardFactory.GetDistinctForCombat(owner, candidates, 1, owner.RunState.Rng.CombatCardGeneration))
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, owner);
    }
}

[Flags]
internal enum HandBladeStyle
{
    None = 0,
    Hand = 1,
    Blade = 2,
    Both = Hand | Blade
}

internal struct HandBladeStyleTracker
{
    private HandBladeStyle _previous;

    public static HandBladeStyle GetStyle(CardModel card)
    {
        var style = HandBladeStyle.None;
        if (NinjaHelper.IsHandRenShu(card))
            style |= HandBladeStyle.Hand;
        if (NinjaHelper.IsBladeRenShu(card))
            style |= HandBladeStyle.Blade;
        return style;
    }

    public bool Record(HandBladeStyle style)
    {
        if (style == HandBladeStyle.None)
            return false;

        bool alternated = _previous != HandBladeStyle.None && (_previous | style) == HandBladeStyle.Both;
        _previous = style;
        return alternated;
    }
}
