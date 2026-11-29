// @module: reStation.Core.Audio.PsxSpu.Mixer
// @purpose: 44.1 kHz SPU voice + XA-ADPCM + Redbook CD-DA stereo mixing queue and Fast-Forward decimation (T3).
// @depends-on: System, reStation.Core.Audio.PsxSpu
// @exports: PsxSpu (mixer partial)

using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace reStation.Core.Audio;

public sealed partial class PsxSpu
{
    public const int CddaQueueCapacityFrames = 32_768;
    private const int CddaQueueMask = CddaQueueCapacityFrames - 1;
    private const int XaQueueMask = XaQueueCapacityFrames - 1;

    private readonly short[] _cddaQueue = new short[CddaQueueCapacityFrames * 2];
    private int _cddaHead, _cddaCount;
    private long _cddaDrops, _cddaFramesQueued;

    /// <summary>Decoded/streamed CD-DA frames waiting for the 44.1 kHz mixer.</summary>
    public int PendingCddaFrames => _cddaCount;

    /// <summary>Total Redbook CD-DA stereo frames queued since init/reset.</summary>
    public long CddaFramesQueued => Interlocked.Read(ref _cddaFramesQueued);

    /// <summary>CD-DA stereo frames dropped due to queue/output overflow.</summary>
    public long CddaDrops => Interlocked.Read(ref _cddaDrops);

    /// <summary>Enqueues one raw 2352-byte (588-frame) 44.1 kHz stereo 16-bit PCM Redbook CD-DA sector.</summary>
    public void SubmitCddaSector(ReadOnlySpan<byte> pcm2352)
    {
        int frames = pcm2352.Length / 4;
        if (frames <= 0) return;

        Interlocked.Add(ref _cddaFramesQueued, frames);
        int free = CddaQueueCapacityFrames - _cddaCount;
        if (frames > free && IsFastForwardDecimationActive)
        {
            int discardOldest = Math.Min(_cddaCount, frames - free);
            _cddaHead = (_cddaHead + discardOldest) & CddaQueueMask;
            _cddaCount -= discardOldest;
            free = CddaQueueCapacityFrames - _cddaCount;
        }

        int accepted = Math.Min(frames, free);
        int tail = (_cddaHead + _cddaCount) & CddaQueueMask;
        if (BitConverter.IsLittleEndian)
        {
            ReadOnlySpan<short> src = MemoryMarshal.Cast<byte, short>(pcm2352.Slice(0, accepted * 4));
            int firstFrames = Math.Min(accepted, CddaQueueCapacityFrames - tail);
            src.Slice(0, firstFrames * 2).CopyTo(_cddaQueue.AsSpan(tail * 2));
            int secondFrames = accepted - firstFrames;
            if (secondFrames > 0)
                src.Slice(firstFrames * 2).CopyTo(_cddaQueue.AsSpan(0, secondFrames * 2));
        }
        else
        {
            for (int i = 0; i < accepted; i++)
            {
                int off = i * 4;
                short l = BinaryPrimitives.ReadInt16LittleEndian(pcm2352.Slice(off, 2));
                short r = BinaryPrimitives.ReadInt16LittleEndian(pcm2352.Slice(off + 2, 2));
                int slot = ((tail + i) & CddaQueueMask) * 2;
                _cddaQueue[slot] = l;
                _cddaQueue[slot + 1] = r;
            }
        }
        _cddaCount += accepted;
        if (accepted < frames) Interlocked.Add(ref _cddaDrops, frames - accepted);
    }

    /// <summary>Clears pending CD-DA audio samples (stop / disc-switch / quick-load).</summary>
    public void ResetCddaState()
    {
        _cddaHead = _cddaCount = 0;
    }

    /// <summary>
    /// Decimates buffered <see cref="Output"/> audio and trims excess pending XA/CD-DA frames after a <paramref name="multiplier"/>
    /// Fast-Forward burst (<c>2x..4x</c>) so host playback stays near real-time with <c>XaDrops == 0</c>.
    /// </summary>
    public int ResampleOrTrimFastForwardAudio(double multiplier)
    {
        double mult = double.IsFinite(multiplier) ? Math.Clamp(multiplier, 1.0, 4.0) : 2.0;
        _ = DiscardExcessXaFramesForFastForward(Math.Max(9408, XaQueueCapacityFrames / 2));
        _ = DiscardExcessCddaFramesForFastForward(Math.Max(9408, CddaQueueCapacityFrames / 2));
        if (mult <= 1.0) return 0;

        int evenSamples = Output.BufferedSamples & ~1;
        int totalFrames = evenSamples / 2;
        if (totalFrames <= 1) return 0;

        float[] scratch = _ffScratch ??= new float[RingCapacitySamples];
        int readCount = Math.Min(evenSamples, scratch.Length) & ~1;
        int got = Output.Read(scratch.AsSpan(0, readCount));
        int readFrames = got / 2;
        if (readFrames <= 0) return 0;

        int targetFrames = IsFastForwardDecimationActive
            ? Math.Min(readFrames, 1470)
            : Math.Clamp((int)Math.Round(readFrames / mult), 1, 1470);
        if (targetFrames >= readFrames)
        {
            _ = Output.Write(scratch.AsSpan(0, readFrames * 2));
            return 0;
        }

        double step = readFrames / (double)targetFrames;
        double pos = 0.0;
        int maxSrc = readFrames - 1;
        for (int i = 0; i < targetFrames; i++, pos += step)
        {
            int srcIdx = Math.Min(maxSrc, (int)pos) * 2;
            int dstIdx = i * 2;
            scratch[dstIdx] = scratch[srcIdx];
            scratch[dstIdx + 1] = scratch[srcIdx + 1];
        }
        _ = Output.Write(scratch.AsSpan(0, targetFrames * 2));
        return readFrames - targetFrames;
    }

    /// <summary>Advances one 44.1 kHz sample tick: steps voices, mixes XA + CD-DA (`cddaVolume`), and writes one stereo frame.</summary>
    public void TickSample()
    {
        int mixL = 0, mixR = 0, active = 0;
        SpuVoice[] voices = _voices;
        byte[] ram = Ram;
        for (int v = 0; v < VoiceCount; v++)
        {
            SpuVoice voice = voices[v];
            if (!voice.Active) continue;
            bool endedBefore = voice.ReachedEnd;
            voice.StepSample(ram, out int vl, out int vr);
            mixL += vl;
            mixR += vr;
            if (!endedBefore && voice.ReachedEnd) _endx |= 1U << v;
            if (voice.Active) active++;
        }
        ActiveVoiceCount = active;

        ushort cnt = _regs[0x1AA >> 1];
        bool spuEnabled = (cnt & 0x8000) != 0;
        bool voicesUnmuted = (cnt & 0x4000) != 0;
        bool cdEnabled = (cnt & 0x0001) != 0;
        if (!spuEnabled || !voicesUnmuted) { mixL = 0; mixR = 0; }

        double cdScaleL = _cdScaleL;
        double cdScaleR = _cdScaleR;
        bool cdAudible = spuEnabled && cdEnabled && (cdScaleL != 0.0 || cdScaleR != 0.0);
        bool carriesXa = false;
        if (_xaCount > 0)
        {
            int slot = _xaHead * 2;
            short rawL = _xaQueue[slot];
            short rawR = _xaQueue[slot + 1];
            _xaHead = (_xaHead + 1) & XaQueueMask;
            _xaCount--;
            if (cdAudible)
            {
                _lastXaL = rawL;
                _lastXaR = rawR;
                _xaRampLeft = XaRampFrames;
                mixL += FastScale(rawL, cdScaleL);
                mixR += FastScale(rawR, cdScaleR);
                carriesXa = true;
            }
            else
            {
                _xaRampLeft = 0;
                _lastXaL = _lastXaR = 0;
            }
        }
        else if (_xaRampLeft > 0)
        {
            if (cdAudible)
            {
                _xaRampLeft--;
                mixL += FastScale(_lastXaL * _xaRampLeft / XaRampFrames, cdScaleL);
                mixR += FastScale(_lastXaR * _xaRampLeft / XaRampFrames, cdScaleR);
                if (_xaRampLeft == 0) _lastXaL = _lastXaR = 0;
            }
            else
            {
                _xaRampLeft = 0;
                _lastXaL = _lastXaR = 0;
            }
        }

        if (_cddaCount > 0)
        {
            int slot = _cddaHead * 2;
            short cddaL = _cddaQueue[slot];
            short cddaR = _cddaQueue[slot + 1];
            _cddaHead = (_cddaHead + 1) & CddaQueueMask;
            _cddaCount--;
            if (cdAudible)
            {
                double cddaGain = Settings.CddaVolume;
                if (cddaGain != 0.0)
                {
                    mixL += FastScale(cddaL, cddaGain * cdScaleL);
                    mixR += FastScale(cddaR, cddaGain * cdScaleR);
                }
            }
        }

        if (!spuEnabled) { mixL = 0; mixR = 0; }
        else
        {
            mixL = FastScale(mixL, _mainScaleL);
            mixR = FastScale(mixR, _mainScaleR);
        }

        double vol = Settings.MasterVolume;
        if (vol != 1.0)
        {
            mixL = (int)(mixL * vol);
            mixR = (int)(mixR * vol);
        }
        _frame[0] = (short)Math.Clamp(mixL, short.MinValue, short.MaxValue);
        _frame[1] = (short)Math.Clamp(mixR, short.MinValue, short.MaxValue);
        if (IsFastForwardDecimationActive)
        {
            double mult = _fastForwardOverride.HasValue
                ? _fastForwardMultiplierOverride
                : NormalizeFastForwardMultiplier(Settings.FastForwardMultiplier, 2.0);
            _ffSampleAccum += 1.0;
            if (_ffSampleAccum + 1e-9 < mult) return;
            _ffSampleAccum -= mult;
            EnsureFastForwardOutputRoom();
        }
        if (Output.Write(_frame) < 2)
        {
            Interlocked.Increment(ref _outputOverflows);
            if (carriesXa) Interlocked.Increment(ref _xaDrops);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FastScale(int sample, double scale)
    {
        if (scale == 1.0 || sample == 0) return sample;
        int q16 = (int)(scale * 65536.0 + (scale >= 0.0 ? 0.5 : -0.5));
        return (int)(((long)sample * q16 + 32768L) >> 16);
    }

    private int DiscardExcessCddaFramesForFastForward(int maxRetainedFrames)
    {
        int limit = Math.Clamp(maxRetainedFrames, 0, CddaQueueCapacityFrames);
        if (_cddaCount <= limit) return 0;
        int discard = _cddaCount - limit;
        _cddaHead = (_cddaHead + discard) & CddaQueueMask;
        _cddaCount = limit;
        return discard;
    }
}
