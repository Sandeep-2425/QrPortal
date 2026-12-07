namespace QRPortal.Api.Exceptions;

/// <summary>Base for expected, client-meaningful errors. The middleware maps StatusCode to the HTTP response.</summary>
public class AppException(string message, int statusCode = StatusCodes.Status400BadRequest, Exception? inner = null)
    : Exception(message, inner)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class NotFoundException(string message) : AppException(message, StatusCodes.Status404NotFound);

public sealed class ConflictException(string message) : AppException(message, StatusCodes.Status409Conflict);

public sealed class UnauthorizedException(string message = "Invalid credentials.")
    : AppException(message, StatusCodes.Status401Unauthorized);

/// <summary>An error about one input field. Returned with an "errors" map ({ field: [message] }), the same shape as model validation,
/// so a form can show the message next to the right field.</summary>
public sealed class FieldException(string field, string message, int statusCode = StatusCodes.Status400BadRequest)
    : AppException(message, statusCode)
{
    public string Field { get; } = field;
}

public sealed class ForbiddenException(string message = "You do not have access to this resource.")
    : AppException(message, StatusCodes.Status403Forbidden);

/// <summary>Raised when SAP Service Layer cannot be reached or rejects a call (used from the SAP phase).</summary>
public sealed class SapIntegrationException(string message, Exception? inner = null)
    : AppException(message, StatusCodes.Status502BadGateway, inner);
