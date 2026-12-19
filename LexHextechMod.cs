using System.Reflection;
using HextechRunes;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib.Interop;
using LexCharacter = LexNinja2.LexNinja2Code.Character.LexNinja2;

namespace LexNinjaHextech;

[ModInitializer(nameof(Initialize))]
public static class LexHextechMod
{
    public const string Id = "LexNinjaHextech";
    internal const string PoolKey = "LEX_NINJA";

    public static void Initialize()
    {
        ModTypeDiscoveryHub.RegisterModAssembly(Id, Assembly.GetExecutingAssembly());
        LexHextechSettings.Initialize();
        LexHextechPatches.Apply();

        Register<YiCutUpgradeRune>(HextechRarityTier.Silver, 1, "OUTPUT");
        Register<ShakeHandsUpgradeRune>(HextechRarityTier.Silver, 2, "COMPREHENSIVE");
        Register<SleeveLanBladeRune>(HextechRarityTier.Silver, 3, "SWORDCRAFT");
        Register<FuelSavingRune>(HextechRarityTier.Silver, 4, "RESOURCE");
        Register<NinjutsuMomentumRune>(HextechRarityTier.Silver, 5, "OUTPUT");
        Register<NinjaDeliveryRune>(HextechRarityTier.Silver, 6, "COMPREHENSIVE");
        Register<PeaShooterRune>(HextechRarityTier.Silver, 7, "OUTPUT");
        Register<MoneyComeRune>(HextechRarityTier.Silver, 8, "ECONOMY");
        Register<XiangPiaoPiaoRune>(HextechRarityTier.Silver, 9, "RESOURCE");
        Register<FrogFrogNanoRune>(HextechRarityTier.Silver, 10, "POISON");
        Register<AngrySnakeBiteUpgradeRune>(HextechRarityTier.Gold, 11, "POISON");
        Register<IAmSandWallRune>(HextechRarityTier.Gold, 12, "OUTPUT");
        Register<IndustrialRevolutionRune>(HextechRarityTier.Gold, 13, "SURVIVAL");
        Register<HandBladeHarmonyRune>(HextechRarityTier.Gold, 14, "DRAW");
        Register<SharpenBladeRune>(HextechRarityTier.Gold, 15, "SWORDCRAFT");
        Register<CrazyThursdayVipRune>(HextechRarityTier.Gold, 16, "COMPREHENSIVE");
        Register<OldEightBurgerRune>(HextechRarityTier.Gold, 17, "SURVIVAL");
        Register<TooPainfulRune>(HextechRarityTier.Gold, 18, "OUTPUT");
        Register<AllArtsUnifiedRune>(HextechRarityTier.Prismatic, 19, "COMPREHENSIVE");
        Register<DoubleCastRune>(HextechRarityTier.Prismatic, 20, "COMPREHENSIVE");
        Register<InfiniteChakraRune>(HextechRarityTier.Prismatic, 21, "RESOURCE");
        Register<GrandmasterShinobiRune>(HextechRarityTier.Prismatic, 22, "COMPREHENSIVE");
        Register<RepeaterRune>(HextechRarityTier.Prismatic, 23, "RESOURCE");
        Register<InfinitePeaFormRune>(HextechRarityTier.Prismatic, 24, "COMPREHENSIVE");
        Register<ScareFormUpgradeRune>(HextechRarityTier.Prismatic, 25, "COMPREHENSIVE");
        Register<RewindNinjutsuRune>(HextechRarityTier.Prismatic, 26, "COMPREHENSIVE");
        HextechRunesInterop.RegisterConfigSectionTitle(Id, "LEX_NINJA_HEXTECH_SOURCE_TITLE");

#if HEXTECH_SMOKE_TEST
        RuntimeSmoke.Schedule();
#endif
    }

    private static void Register<T>(HextechRarityTier rarity, int order, string tagKey) where T : HextechRelicBase
    {
        HextechRunesApi.RegisterPlayerRune<T>(rarity, PlayerRuneFlags.None,
            characterPool: null, characterOrder: order, tagKey: tagKey, assetModId: Id);
        HextechRunesInterop.SetPlayerRuneCharacter(typeof(T), typeof(LexCharacter));
        HextechRunesInterop.SetPlayerRunePoolLabel(typeof(T), PoolKey);
    }
}
