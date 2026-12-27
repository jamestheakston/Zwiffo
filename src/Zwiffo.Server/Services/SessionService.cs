using System.Collections.Concurrent;

namespace Zwiffo.Server.Services;

public class SessionService
{
    private readonly ConcurrentDictionary<string, DeviceSession> _sessions = new();
    private readonly ConcurrentDictionary<string, PendingPairing> _pendingPairings = new();
    private readonly ConcurrentDictionary<string, string> _tokenToSessionMap = new(); // Maps token to sessionId

    public string CreatePairingToken()
    {
        var token = Guid.NewGuid().ToString("N");
        var expiresAt = DateTime.UtcNow.AddMinutes(5);
        _pendingPairings[token] = new PendingPairing
        {
            Token = token,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt
        };
        return token;
    }

    public PendingPairing? GetPendingPairing(string token)
    {
        if (_pendingPairings.TryGetValue(token, out var pairing))
        {
            if (pairing.ExpiresAt > DateTime.UtcNow)
            {
                return pairing;
            }
            _pendingPairings.TryRemove(token, out _);
        }
        return null;
    }

    public string ApprovePairing(string token, string deviceName)
    {
        if (!_pendingPairings.TryRemove(token, out var pairing))
        {
            throw new InvalidOperationException("Invalid or expired pairing token");
        }

        var sessionId = Guid.NewGuid().ToString("N");
        _sessions[sessionId] = new DeviceSession
        {
            SessionId = sessionId,
            DeviceName = deviceName,
            CreatedAt = DateTime.UtcNow,
            LastActivity = DateTime.UtcNow
        };

        // Map token to session for status checking
        _tokenToSessionMap[token] = sessionId;

        return sessionId;
    }

    public DeviceSession? GetSession(string sessionId)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.LastActivity = DateTime.UtcNow;
            return session;
        }
        return null;
    }

    public bool ValidateSession(string sessionId)
    {
        return _sessions.ContainsKey(sessionId);
    }

    public IEnumerable<DeviceSession> GetAllSessions()
    {
        return _sessions.Values;
    }

    public void RemoveSession(string sessionId)
    {
        _sessions.TryRemove(sessionId, out _);
    }

    public string? GetSessionByToken(string token)
    {
        return _tokenToSessionMap.TryGetValue(token, out var sessionId) ? sessionId : null;
    }

    public void CleanupExpiredSessions()
    {
        var expired = _sessions.Where(s =>
            (DateTime.UtcNow - s.Value.LastActivity).TotalHours > 24
        ).ToList();

        foreach (var session in expired)
        {
            _sessions.TryRemove(session.Key, out _);
        }
    }
}

public class DeviceSession
{
    public string SessionId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime LastActivity { get; set; }
}

public class PendingPairing
{
    public string Token { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
