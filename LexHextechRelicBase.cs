using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Godot;
using HextechRunes;
using LexNinja2.LexNinja2Code.Api;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Logging;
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

    private static readonly AsyncLocal<int> ReverseDepth = new();
    private static readonly Dictionary<(string Path, int MixRate), AudioStreamWav> Reversed = new();
    private static readonly Queue<(string Path, int MixRate)> CacheOrder = new();

    internal static bool IsReversing => ReverseDepth.Value > 0;

    internal static IDisposable BeginReverseScope()
    {
        ReverseDepth.Value++;
        return new ReverseScope();
    }

    private sealed class ReverseScope : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            if (ReverseDepth.Value > 0)
                ReverseDepth.Value--;
        }
    }

    internal static AudioStream GetReversedOrOriginal(string path, AudioStream original)
    {
        if (original is null)
            return original!;

        try
        {
            double length = original.GetLength();
            if (length is <= 0 or > 15)
                return original;

            int mixRate = (int)MathF.Round(AudioServer.GetMixRate());
            if (mixRate <= 0)
                return original;
            var key = (path, mixRate);
            if (Reversed.TryGetValue(key, out var cached))
                return cached;

            var data = ReverseFrames(original, length, mixRate);
            if (data.Length == 0)
                return original;

            var reversed = new AudioStreamWav
            {
                Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = true, MixRate = mixRate,
                LoopMode = AudioStreamWav.LoopModeEnum.Disabled, Data = data
            };
            if (Reversed.Count == 96)
                Reversed.Remove(CacheOrder.Dequeue());
            CacheOrder.Enqueue(key);
            Reversed.Add(key, reversed);
            return reversed;
        }
        catch (Exception error)
        {
            Log.Warn($"[LexNinjaHextech] Reversed audio fallback for '{path}': {error.Message}");
            return original;
        }
    }

    private static byte[] ReverseFrames(AudioStream original, double length, int mixRate)
    {
        // Godot's mixer trims the last few WAV frames. Native stereo PCM needs no resampling.
        if (original is AudioStreamWav { Stereo: true, Format: AudioStreamWav.FormatEnum.Format16Bits } wav
            && wav.MixRate == mixRate)
        {
            var data = wav.Data;
            MemoryMarshal.Cast<byte, int>(data).Reverse();
            return data;
        }

        // Fill backwards by stereo frame, bounded even when the source loops natively.
        int maxFrames = (int)Math.Ceiling(length * mixRate);
        var bytes = new byte[maxFrames * 4];
        int offset = bytes.Length;
        using var playback = original.InstantiatePlayback();
        if (playback is null)
            return [];
        playback.Start(0.0);
        while (playback.IsPlaying() && offset > 0)
        {
            var frames = playback.MixAudio(1.0f, Math.Min(4096, offset / 4));
            if (frames.Length == 0)
                break;
            foreach (var frame in frames)
            {
                offset -= 4;
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(offset), Pcm16(frame.X));
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(offset + 2), Pcm16(frame.Y));
            }
        }
        playback.Stop();
        return offset == 0 ? bytes : bytes[offset..];
    }

    private static short Pcm16(float sample) => (short)MathF.Round(Math.Clamp(sample, -1f, 1f) * short.MaxValue);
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
