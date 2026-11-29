// @module: reStation.Core.CdRom.PsxCdRom.Cdda
// @purpose: Redbook CD-DA audio playback (CdlPlay/Pause/GetTN/GetTD), track-relative CdlGetlocP, and multi-track PCM streaming (T3).
// @depends-on: reStation.Core.DiscIngestion.DiscManifest, reStation.Core.CdRom.PsxCdRomTiming
// @exports: PsxCdRom (cdda partial)

using reStation.Core.DiscIngestion;

namespace reStation.Core.CdRom;

public sealed partial class PsxCdRom
{
    private readonly byte[] _cddaSectorBuf = new byte[2352];
    private bool _cddaPlaying;
    private long _nextCddaCycle = long.MaxValue;
    private DiscManifest? _cachedCddaManifest;
    private DiscTrackEntry? _cachedCddaTrack;

    public bool IsCddaPlaying => _cddaPlaying;
    public long CddaSectorsPlayed { get; private set; }
    public int CurrentTrackNumber => ResolveCurrentTrack()?.TrackNumber ?? 1;

    private DiscTrackEntry? ResolveCurrentTrack()
    {
        DiscManifest? manifest = _manifest;
        if (manifest is null) return null;
        DiscTrackEntry? cached = _cachedCddaTrack;
        if (ReferenceEquals(_cachedCddaManifest, manifest) && cached is not null &&
            _seekLba >= cached.StartLba && (cached.SectorCount == 0 || _seekLba < cached.StartLba + cached.SectorCount))
        {
            return cached;
        }
        DiscTrackEntry? resolved = manifest.FindTrackByLba(_seekLba);
        _cachedCddaManifest = manifest;
        _cachedCddaTrack = resolved;
        return resolved;
    }

    private DiscTrackEntry? FindTrackByNumber(int trackNum)
    {
        if (_manifest is null) return null;
        List<DiscTrackEntry> tracks = _manifest.Tracks;
        for (int i = 0; i < tracks.Count; i++)
        {
            if (tracks[i].TrackNumber == trackNum) return tracks[i];
        }
        return null;
    }

    private void StartCddaPlayback(byte trackBcd)
    {
        _reading = false;
        if (trackBcd != 0)
        {
            DiscTrackEntry? target = FindTrackByNumber(BcdToInt(trackBcd));
            if (target is not null)
                _seekLba = target.StartLba;
        }
        _cddaPlaying = true;
        _nextCddaCycle = _cpu.TotalCycles + PsxCdRomTiming.CyclesPerSectorSingleSpeed;
    }

    private void PauseOrStopPlayback(bool isStop)
    {
        _reading = false;
        _cddaPlaying = false;
        _nextCddaCycle = long.MaxValue;
        if (isStop)
        {
            _cpu.Spu.ResetXaState();
            _cpu.Spu.ResetCddaState();
        }
    }

    private void TickCdda(long totalCycles)
    {
        if (!_cddaPlaying || totalCycles < _nextCddaCycle) return;

        StreamCurrentCddaSector();
        _seekLba++;
        CddaSectorsPlayed++;
        _nextCddaCycle = totalCycles + PsxCdRomTiming.CyclesPerSectorSingleSpeed;

        DiscTrackEntry? cur = ResolveCurrentTrack();
        if (_manifest is not null && _manifest.Tracks.Count > 0 && cur is null && _seekLba >= _manifest.ComputeLeadOutLba())
        {
            _cddaPlaying = false;
            _nextCddaCycle = long.MaxValue;
            QueueIrq(0x04, [BuildStat()]); // End-of-disc lead-out notification
            return;
        }

        if ((_mode & 0x04) != 0 && _irqFlag == 0)
        {
            byte[] resp = new byte[8];
            resp[0] = BuildStat();
            WriteGetlocPReport(resp.AsSpan(1), 7);
            QueueIrq(0x01, resp);
        }
    }

    private void StreamCurrentCddaSector()
    {
        int read = 0;
        DiscTrackEntry? track = ResolveCurrentTrack();
        if (track is not null && !string.IsNullOrWhiteSpace(track.SourceFile))
        {
            long sectorOffsetInTrack = (long)(_seekLba - track.StartLba) * 2352L;
            long byteOffset = track.FileByteOffset + sectorOffsetInTrack;
            read = ReadSourceFileBytes(track.SourceFile, byteOffset, _cddaSectorBuf);
            if (read <= 0 && !string.IsNullOrWhiteSpace(_manifest?.PrimaryImagePath))
                read = ReadSourceFileBytes(_manifest.PrimaryImagePath, (long)_seekLba * 2352L, _cddaSectorBuf);
        }
        else if (!string.IsNullOrWhiteSpace(_manifest?.PrimaryImagePath))
        {
            read = ReadSourceFileBytes(_manifest.PrimaryImagePath, (long)_seekLba * 2352L, _cddaSectorBuf);
        }

        if (read < _cddaSectorBuf.Length)
            _cddaSectorBuf.AsSpan(read).Clear();

        if (!_muted)
            _cpu.Spu.SubmitCddaSector(_cddaSectorBuf);
    }

    private int ReadSourceFileBytes(string path, long offset, Span<byte> dst)
    {
        if (offset < 0) return 0;
        if (!_openStreams.TryGetValue(path, out FileStream? fs))
        {
            if (!File.Exists(path)) return 0;
            fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
            _openStreams[path] = fs;
        }
        if (fs.Position != offset) fs.Seek(offset, SeekOrigin.Begin);
        int total = 0;
        while (total < dst.Length)
        {
            int n = fs.Read(dst[total..]);
            if (n <= 0) break;
            total += n;
        }
        return total;
    }

    private byte[] BuildGetlocPResponse()
    {
        byte[] resp = new byte[8];
        WriteGetlocPReport(resp, 8);
        return resp;
    }

    private void WriteGetlocPReport(Span<byte> dst, int count)
    {
        LbaToBcd(_seekLba, out byte am, out byte asBcd, out byte af);
        DiscTrackEntry? track = ResolveCurrentTrack();
        if (track is null || (_manifest is not null && _manifest.Tracks.Count <= 1 && track.StartLba == 0))
        {
            dst[0] = 0x01; dst[1] = 0x01;
            dst[2] = am; dst[3] = asBcd; dst[4] = af;
            dst[5] = am; dst[6] = asBcd;
            if (count > 7) dst[7] = af;
            return;
        }

        uint relLba = _seekLba >= track.StartLba ? _seekLba - track.StartLba : 0U;
        LbaToRelativeBcd(relLba, out byte rm, out byte rs, out byte rf);
        dst[0] = ToBcd(track.TrackNumber); dst[1] = 0x01;
        dst[2] = rm; dst[3] = rs; dst[4] = rf;
        dst[5] = am; dst[6] = asBcd;
        if (count > 7) dst[7] = af;
    }

    private void HandleGetTn()
    {
        int first = 1, last = 1;
        if (_manifest is { Tracks.Count: > 0 })
        {
            first = _manifest.Tracks[0].TrackNumber;
            last = _manifest.Tracks[^1].TrackNumber;
        }
        QueueIrq(0x03, [BuildStat(), ToBcd(first), ToBcd(last)]);
    }

    private void HandleGetTd(byte trackBcd)
    {
        int trackNum = BcdToInt(trackBcd);
        if (trackNum == 0)
        {
            uint endLba = _manifest?.ComputeLeadOutLba() ?? 150U;
            LbaToBcd(endLba, out byte em, out byte es, out _);
            QueueIrq(0x03, [BuildStat(), em, es]);
            return;
        }

        if (_manifest is { Tracks.Count: > 0 })
        {
            DiscTrackEntry? track = FindTrackByNumber(trackNum);
            if (track is null)
            {
                QueueIrq(0x05, [0x11, 0x10]);
                return;
            }
            LbaToBcd(track.StartLba, out byte tm, out byte ts, out _);
            QueueIrq(0x03, [BuildStat(), tm, ts]);
            return;
        }

        if (trackNum == 1)
        {
            LbaToBcd(0U, out byte tm, out byte ts, out _);
            QueueIrq(0x03, [BuildStat(), tm, ts]);
            return;
        }

        QueueIrq(0x05, [0x11, 0x10]);
    }

    private static int BcdToInt(byte bcd) => (bcd >> 4) * 10 + (bcd & 0x0F);

    private static void LbaToRelativeBcd(uint relLba, out byte mBcd, out byte sBcd, out byte fBcd)
    {
        int total = (int)relLba;
        mBcd = ToBcd(total / (75 * 60));
        sBcd = ToBcd((total / 75) % 60);
        fBcd = ToBcd(total % 75);
    }
}
