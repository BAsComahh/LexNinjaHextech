using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using HextechRunes;
using LexNinja2.LexNinja2Code.Api;
using LexNinja2.LexNinja2Code.Cards.Basics;
using LexNinja2.LexNinja2Code.Cards.Commons;
using LexNinja2.LexNinja2Code.Cards.Rares;
using LexNinja2.LexNinja2Code.Character;
using LexNinja2.LexNinja2Code.Powers;
using LexNinja2.LexNinja2Code.Singleton;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.SecondaryResources;

namespace LexNinjaHextech;

internal static class LexHextechPatches
{
    private const string NinjutsuUse = "renShu";
    private static readonly Type Catalog = typeof(HextechRunesApi).Assembly.GetType("HextechRunes.HextechCatalog", true)!;
    private static readonly Type LedgerRuntime = typeof(SecondaryResourcePlayLedgerRuntime);
    private static readonly FieldInfo ActiveScopesField = Field(LedgerRuntime, "ActiveBindingScopes");
    private static readonly MethodInfo TryGetScopes = Method(ActiveScopesField.FieldType, "TryGetValue",
        [typeof(CardModel), ActiveScopesField.FieldType.GetGenericArguments()[1].MakeByRefType()]);
    private static readonly PropertyInfo ScopeLedger = AccessTools.DeclaredProperty(
        ActiveScopesField.FieldType.GetGenericArguments()[1].GetGenericArguments()[0], "Ledger")
        ?? throw new MissingMemberException("RitsuLib ledger binding scope", "Ledger");
    private static readonly AccessTools.FieldRef<CardEnergyCost, CardModel> CostCard =
        AccessTools.FieldRefAccess<CardEnergyCost, CardModel>("_card");

    private static readonly MethodInfo ApplySelfWeak = Method(
        AccessTools.TypeByName("BaseLib.Utils.CommonActions") ?? throw new TypeLoadException("BaseLib.Utils.CommonActions"),
        "ApplySelf", [typeof(PlayerChoiceContext), typeof(CardModel), typeof(bool)], [typeof(WeakPower)]);
    private static readonly Func<PlayerChoiceContext, CardModel, bool, Task<WeakPower?>> ApplyWeak =
        ApplySelfWeak.CreateDelegate<Func<PlayerChoiceContext, CardModel, bool, Task<WeakPower?>>>();
    private static readonly MethodInfo SpendKela = Method(typeof(LexKela), nameof(LexKela.Spend),
        [typeof(Player), typeof(int), typeof(CardModel), typeof(AbstractModel)]);
    private static readonly MethodInfo AddGeneratedCard = Method(typeof(CardPileCmd), nameof(CardPileCmd.AddGeneratedCardToCombat),
        [typeof(CardModel), typeof(PileType), typeof(Player), typeof(CardPilePosition)]);
    private static readonly MethodInfo GainBlock = Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock),
        [typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool)]);
    private static readonly MethodInfo DamageCreature = Method(typeof(CreatureCmd), nameof(CreatureCmd.Damage),
        [typeof(PlayerChoiceContext), typeof(Creature), typeof(decimal), typeof(ValueProp),
            typeof(Creature), typeof(CardModel), typeof(CardPlay)]);
    private static readonly MethodInfo GetAmountToSpend = Method(typeof(CardEnergyCost), nameof(CardEnergyCost.GetAmountToSpend), []);
    private static readonly MethodInfo SandWallMoveNext = MoveNext(typeof(SandWall), nameof(SandWall.AfterPlayerTurnStart));
    private static readonly FieldInfo SandWallContext = Field(SandWallMoveNext.DeclaringType!, "choiceContext");
    private static readonly ConditionalWeakTable<CardModel, SciencePayment> SciencePayments = new();
    [ThreadStatic] private static SciencePayment? _capturingPayment;

    private sealed class SciencePayment(CardModel card)
    {
        internal CardModel Card { get; } = card;
        internal decimal Reduction { get; set; }
    }

    internal static MethodInfo RuneVisibleInUi { get; } = Method(Catalog, "IsPlayerRuneTypeShownInUi", [typeof(Type)]);
    internal static MethodInfo RunePoolKey { get; } = Method(Catalog, "GetPlayerRunePoolKey", [typeof(RelicModel)]);

    private static readonly MethodInfo? NinjaAudioPlayInternal =
        AccessTools.DeclaredMethod(typeof(NinjaAudio), "PlayInternal",
            [typeof(string), typeof(float), typeof(float), typeof(bool)]);

    private static readonly (MethodInfo Target, string? Prefix, string? Postfix, string? Transpiler)[] Bindings =
    [
        (MoveNext(typeof(ShakeShakeHands), "OnPlay"), null, null, nameof(ShakeHandsUpgrade)),
        (MoveNext(typeof(ScienceSingleton), nameof(ScienceSingleton.AfterCardPlayed)), null, null, nameof(FuelSaving)),
        (MoveNext(typeof(CardModel), nameof(CardModel.SpendResources)), null, null, nameof(IndustrialRevolution)),
        (Method(typeof(ScienceSingleton), nameof(ScienceSingleton.TryModifyEnergyCostInCombat)),
            null, nameof(CaptureScienceReduction), null),
        (MoveNext(typeof(AngrySnakeBite), "OnPlay"), null, null, nameof(AngrySnakeBiteUpgrade)),
        (MoveNext(typeof(GonnaEatShit), "OnPlay"), null, null, nameof(OldEightBurger)),
        (SandWallMoveNext, null, null, nameof(IAmSandWall)),
        (Method(typeof(SecondaryResourcePaymentResolver), "ResolveLine"),
            nameof(FreeNinjutsuCard), nameof(InfiniteChakra), null),
        (RuneVisibleInUi, null, nameof(EasterEggUiVisibility), null),
        (AccessTools.PropertyGetter(typeof(CardPoolModel), nameof(CardPoolModel.AllCards))
            ?? throw new MissingMemberException(nameof(CardPoolModel), nameof(CardPoolModel.AllCards)),
            null, nameof(FilterEasterEggCardPool), null)
    ];

    internal static void Apply()
    {
        var harmony = new Harmony(LexHextechMod.Id);
        foreach (var (target, prefix, postfix, transpiler) in Bindings)
            harmony.Patch(target, PatchMethod(prefix), PatchMethod(postfix), PatchMethod(transpiler));

        if (NinjaAudioPlayInternal is null)
        {
            Log.Warn("[LexNinjaHextech] NinjaAudio.PlayInternal not found; reversed voice playback disabled.");
            return;
        }
        try
        {
            harmony.Patch(NinjaAudioPlayInternal, transpiler: PatchMethod(nameof(ReverseNinjaAudio)));
        }
        catch (Exception error)
        {
            Log.Warn($"[LexNinjaHextech] Reversed voice patch skipped: {error.Message}");
        }
    }

#if HEXTECH_SMOKE_TEST
    internal static bool AllPatchesBound() => Bindings.All(binding =>
    {
        var patches = Harmony.GetPatchInfo(binding.Target);
        return patches is not null && Matches(patches.Prefixes, binding.Prefix)
            && Matches(patches.Postfixes, binding.Postfix) && Matches(patches.Transpilers, binding.Transpiler);
    }) && NinjaAudioPlayInternal is not null
        && Harmony.GetPatchInfo(NinjaAudioPlayInternal) is { } audioPatches
        && Matches(audioPatches.Transpilers, nameof(ReverseNinjaAudio));

    private static bool Matches(IEnumerable<Patch> patches, string? name) =>
        name is null || patches.Any(patch => patch.owner == LexHextechMod.Id && patch.PatchMethod.Name == name);
#endif

    internal static bool HasActiveNinjutsu(CardModel card)
    {
        object?[] args = [card, null];
        if (TryGetScopes.Invoke(ActiveScopesField.GetValue(null), args) is true
            && args[1] is System.Collections.IList { Count: > 0 } scopes)
        {
            var ledger = (SecondaryResourcePlayLedger)ScopeLedger.GetValue(scopes[^1])!;
            return ledger.Activated(NinjutsuUse);
        }
        return false;
    }

    internal static bool TryConsumeScienceReduction(CardModel card, out decimal reduction)
    {
        if (SciencePayments.TryGetValue(card, out var payment) && SciencePayments.Remove(card))
        {
            reduction = payment.Reduction;
            return true;
        }
        reduction = 0;
        return false;
    }

    private static IEnumerable<CodeInstruction> ShakeHandsUpgrade(IEnumerable<CodeInstruction> instructions) =>
        ReplaceCall(instructions, ApplySelfWeak, nameof(ApplyShakeHandsWeak));

    private static Task<WeakPower?> ApplyShakeHandsWeak(PlayerChoiceContext context, CardModel card, bool silent) =>
        card.Owner.GetRelic<ShakeHandsUpgradeRune>() is not null
            ? Task.FromResult<WeakPower?>(null)
            : ApplyWeak(context, card, silent);

    private static IEnumerable<CodeInstruction> FuelSaving(IEnumerable<CodeInstruction> instructions) =>
        ReplaceCall(instructions, SpendKela, nameof(SpendScienceKela));

    private static Task<bool> SpendScienceKela(Player owner, int amount, CardModel? card, AbstractModel? source) =>
        owner.GetRelic<FuelSavingRune>()?.UseAllowance() == true
            ? Task.FromResult(true)
            : LexKela.Spend(owner, amount, card, source);

    private static IEnumerable<CodeInstruction> IndustrialRevolution(IEnumerable<CodeInstruction> instructions) =>
        ReplaceCall(instructions, GetAmountToSpend, nameof(ResolveEnergyPayment));

    private static int ResolveEnergyPayment(CardEnergyCost cost)
    {
        var card = CostCard(cost);
        if (cost.CostsX || card.Owner.GetRelic<IndustrialRevolutionRune>() is null)
            return cost.GetAmountToSpend();

        SciencePayments.Remove(card);
        var payment = new SciencePayment(card);
        var outerPayment = _capturingPayment;
        _capturingPayment = payment;
        try
        {
            int energy = cost.GetAmountToSpend();
            if (payment.Reduction > 0)
                SciencePayments.Add(card, payment);
            return energy;
        }
        finally
        {
            _capturingPayment = outerPayment;
        }
    }

    private static void CaptureScienceReduction(CardModel card, decimal originalCost, decimal modifiedCost, bool __result)
    {
        if (__result && _capturingPayment is { } payment && payment.Card == card)
            payment.Reduction = Math.Max(0, originalCost) - Math.Max(0, modifiedCost);
    }

    private static IEnumerable<CodeInstruction> AngrySnakeBiteUpgrade(IEnumerable<CodeInstruction> instructions) =>
        ReplaceCall(instructions, AddGeneratedCard, nameof(AddSnakeBiteClone));

    private static IEnumerable<CodeInstruction> OldEightBurger(IEnumerable<CodeInstruction> instructions) =>
        ReplaceCall(instructions, DamageCreature, nameof(EatOldEightBurger));

    private static async Task<IEnumerable<DamageResult>> EatOldEightBurger(PlayerChoiceContext context,
        Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target.Player?.GetRelic<OldEightBurgerRune>() is not { } rune)
            return await CreatureCmd.Damage(context, target, amount, props, dealer, cardSource, cardPlay);

        rune.Flash();
        LexHextechAudio.Play(LexHextechAudio.Happy);
        var runState = target.Player.RunState;
        var combatState = target.CombatState;
        decimal healAmount = Math.Floor(Hook.ModifyDamage(runState, combatState, target, dealer, amount, props,
            cardSource, cardPlay, ModifyDamageHookType.All, CardPreviewMode.None, out var modifiers));
        await Hook.AfterModifyingDamageAmount(runState, combatState, cardSource, modifiers);
        if (healAmount > 0m)
            await CreatureCmd.Heal(target, healAmount);
        return Array.Empty<DamageResult>();
    }

    private static Task<CardPileAddResult> AddSnakeBiteClone(CardModel card, PileType pile, Player? owner,
        CardPilePosition position) =>
        owner?.GetRelic<AngrySnakeBiteUpgradeRune>() is not null
            ? CardPileCmd.AddGeneratedCardToCombat(card, PileType.Draw, owner, CardPilePosition.Random)
            : CardPileCmd.AddGeneratedCardToCombat(card, pile, owner, position);

    private static IEnumerable<CodeInstruction> IAmSandWall(IEnumerable<CodeInstruction> instructions) =>
        ReplaceCall(instructions, GainBlock, nameof(GainSandWallBlock),
            new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, SandWallContext));

    private static async Task<decimal> GainSandWallBlock(Creature creature, decimal amount, ValueProp props,
        CardPlay? play, bool fast, PlayerChoiceContext context)
    {
        decimal block = await CreatureCmd.GainBlock(creature, amount, props, play, fast);
        if (block > 0 && creature.Player?.GetRelic<IAmSandWallRune>() is { } rune)
        {
            rune.Flash();
            LexHextechAudio.Play(LexHextechAudio.BigSandWall);
            await CreatureCmd.Damage(context, creature.CombatState!.HittableEnemies.ToArray(),
                block, ValueProp.Unpowered, creature);
        }
        return block;
    }

    private static bool IsNinjutsu(SecondaryResourceDefinition definition, SecondaryResourcePlayUse use) =>
        definition.Id == LexKela.Id && use.Id == NinjutsuUse && use.Kind == SecondaryResourceUseKind.OptionalSpend;

    private static void FreeNinjutsuCard(Player player, CardModel card, SecondaryResourceDefinition definition,
        ref SecondaryResourcePlayUse use)
    {
        if (IsNinjutsu(definition, use)
            && ((card is AngrySnakeBite && player.GetRelic<AngrySnakeBiteUpgradeRune>() is not null)
                || (card is GetPeopleTax && player.GetRelic<MoneyComeRune>() is not null)))
            use = use with { Cost = SecondaryResourceCost.Free };
    }

    private static void InfiniteChakra(Player player, CardModel card, SecondaryResourceDefinition definition,
        SecondaryResourcePlayUse use, ref SecondaryResourcePaymentLine __result)
    {
        if (!IsNinjutsu(definition, use))
            return;

        if (use.Cost.CostsX && player.GetRelic<RewindNinjutsuRune>()?.ReplayX(card) is int recordedX)
            __result = __result with { Activated = true, AmountToSpend = 0, Value = recordedX };
        else if (__result.Activated
            && (player.GetRelic<InfiniteChakraRune>() is not null
                || (NinjaHelper.IsHandRenShu(card) && player.GetRelic<ShakeHandsUpgradeRune>()?.HasFreeHandCharge == true)))
            __result = __result with { AmountToSpend = 0 };
    }

    private static IEnumerable<CodeInstruction> ReverseNinjaAudio(IEnumerable<CodeInstruction> instructions) =>
        ReplaceCall(instructions, Method(typeof(AudioStreamPlayer), "set_Stream", [typeof(AudioStream)]),
            nameof(SetAudioStream), new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldarg_3));

    private static void SetAudioStream(AudioStreamPlayer player, AudioStream stream, string path, bool loop)
    {
        var selected = stream;
        if (LexHextechAudio.IsReversing && !loop)
        {
            try
            {
                selected = LexHextechAudio.GetReversedOrOriginal(path, stream);
            }
            catch (Exception error)
            {
                Log.Warn($"[LexNinjaHextech] Reversed audio error for '{path}': {error.Message}");
                selected = stream;
            }
        }
        player.Stream = selected;
    }

    private static void EasterEggUiVisibility(Type runeType, ref bool __result)
    {
        if ((runeType == typeof(PeaShooterRune) || runeType == typeof(InfinitePeaFormRune))
            && LexHextechSettings.DisableEasterEggContent)
            __result = false;
    }

    private static void FilterEasterEggCardPool(CardPoolModel __instance, ref IEnumerable<CardModel> __result)
    {
        if (__instance is not LexNinja2CardPool)
            return;

        __result = LexHextechSettings.DisableEasterEggContent
            ? __result.Where(card => card is not HextechEasterEggCard).ToArray()
            : __result.Where(card => card.GetType().FullName
                is not ("LexNinjaLegacyCards.SheBuJin" or "LexNinjaLegacyCards.OhZombie")).ToArray();
    }

    private static List<CodeInstruction> ReplaceCall(IEnumerable<CodeInstruction> instructions, MethodInfo original,
        string replacement, params CodeInstruction[] extraArgs)
    {
        var code = instructions.ToList();
        int index = code.FindIndex(instruction => instruction.Calls(original));
        if (index < 0 || code.FindLastIndex(instruction => instruction.Calls(original)) != index)
            throw new InvalidOperationException($"Expected one call to {original} in the {replacement} patch.");

        var instruction = code[index];
        instruction.opcode = OpCodes.Call;
        instruction.operand = Method(typeof(LexHextechPatches), replacement);
        if (extraArgs.Length > 0)
        {
            extraArgs[0].labels.AddRange(instruction.labels);
            instruction.labels.Clear();
            code.InsertRange(index, extraArgs);
        }
        return code;
    }

    private static HarmonyMethod? PatchMethod(string? name) =>
        name is null ? null : new HarmonyMethod(Method(typeof(LexHextechPatches), name));

    private static MethodInfo MoveNext(Type type, string name) =>
        AccessTools.AsyncMoveNext(Method(type, name)) ?? throw new MissingMethodException(type.FullName, name + ".MoveNext");

    private static MethodInfo Method(Type type, string name, Type[]? args = null, Type[]? generics = null) =>
        AccessTools.DeclaredMethod(type, name, args, generics) ?? throw new MissingMethodException(type.FullName, name);

    private static FieldInfo Field(Type type, string name) =>
        AccessTools.DeclaredField(type, name) ?? throw new MissingFieldException(type.FullName, name);
}
