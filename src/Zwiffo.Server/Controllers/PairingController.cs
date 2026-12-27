using Microsoft.AspNetCore.Mvc;
using Zwiffo.Server.Services;

namespace Zwiffo.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PairingController : ControllerBase
{
    private readonly SessionService _sessionService;

    public PairingController(SessionService sessionService)
    {
        _sessionService = sessionService;
    }

    [HttpGet("create-token")]
    public ActionResult CreateToken()
    {
        var token = _sessionService.CreatePairingToken();
        return Ok(new { token });
    }

    [HttpPost("validate")]
    public ActionResult ValidateToken([FromBody] ValidateTokenRequest request)
    {
        var pairing = _sessionService.GetPendingPairing(request.Token);
        if (pairing == null)
        {
            return BadRequest(new { error = "Invalid or expired token" });
        }

        return Ok(new { valid = true, expiresAt = pairing.ExpiresAt });
    }

    [HttpPost("approve")]
    public ActionResult ApprovePairing([FromBody] ApprovePairingRequest request)
    {
        try
        {
            var sessionId = _sessionService.ApprovePairing(request.Token, request.DeviceName);
            return Ok(new { sessionId });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("sessions")]
    public ActionResult GetSessions([FromHeader] string session)
    {
        if (!_sessionService.ValidateSession(session))
        {
            return Unauthorized();
        }

        var sessions = _sessionService.GetAllSessions();
        return Ok(sessions);
    }

    [HttpGet("check-status")]
    public ActionResult CheckPairingStatus([FromQuery] string token)
    {
        // Check if this token has been approved (session created)
        var sessionId = _sessionService.GetSessionByToken(token);

        if (sessionId != null)
        {
            return Ok(new { approved = true, sessionId });
        }

        return Ok(new { approved = false, sessionId = (string?)null });
    }
}

public class ValidateTokenRequest
{
    public string Token { get; set; } = string.Empty;
}

public class ApprovePairingRequest
{
    public string Token { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
}
