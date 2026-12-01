using DiscordRPC;
using System.Diagnostics.CodeAnalysis;

namespace p3rpc.rpc;

internal sealed class PresencePushScheduler
{
    public const long DebounceMs = 400;
    public const long MaxCoalesceMs = 1500;
    public const long MinPushIntervalMs = 1500;
    public const int RateLimitCount = 5;
    public const long RateLimitWindowMs = 20_000;

    private readonly Queue<long> _sentAtMs = new();
    private string _sentFingerprint = string.Empty;
    private string? _pendingFingerprint;
    private RichPresence? _pendingPayload;
    private long _pendingSinceMs;
    private long _lastChangeMs;
    private long _lastSentMs = long.MinValue;
    private bool _pendingImmediate;

    public bool HasPending => _pendingPayload != null;

    public void Offer(string fingerprint, RichPresence payload, long nowMs, bool immediate = false)
    {
        if (fingerprint == _pendingFingerprint)
        {
            if (immediate)
                _pendingImmediate = true;
            return;
        }

        if (fingerprint == _sentFingerprint)
        {
            ClearPending();
            return;
        }

        if (_pendingPayload == null)
            _pendingSinceMs = nowMs;

        _pendingFingerprint = fingerprint;
        _pendingPayload = payload;
        _lastChangeMs = nowMs;
        _pendingImmediate = immediate;
    }

    public bool TryTakeDue(long nowMs, [NotNullWhen(true)] out RichPresence? payload, out long waitedMs)
    {
        payload = null;
        waitedMs = 0;

        if (_pendingPayload == null)
            return false;

        if (!_pendingImmediate && nowMs - _lastChangeMs < DebounceMs && nowMs - _pendingSinceMs < MaxCoalesceMs)
            return false;

        if (_lastSentMs != long.MinValue && nowMs - _lastSentMs < MinPushIntervalMs)
            return false;

        while (_sentAtMs.Count > 0 && nowMs - _sentAtMs.Peek() >= RateLimitWindowMs)
            _sentAtMs.Dequeue();

        if (_sentAtMs.Count >= RateLimitCount)
            return false;

        _sentAtMs.Enqueue(nowMs);
        _lastSentMs = nowMs;
        payload = _pendingPayload;
        waitedMs = nowMs - _pendingSinceMs;
        _sentFingerprint = _pendingFingerprint!;
        ClearPending();
        return true;
    }

    public void Reset()
    {
        _sentAtMs.Clear();
        _sentFingerprint = string.Empty;
        _lastSentMs = long.MinValue;
        ClearPending();
    }

    private void ClearPending()
    {
        _pendingFingerprint = null;
        _pendingPayload = null;
        _pendingImmediate = false;
    }
}
