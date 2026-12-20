using StoreFlow.Application.Common;

namespace StoreFlow.Application.Authorization;

/// <summary>
/// Thrown when a read that answers with figures, and not with a <see cref="Result"/>, is refused.
/// </summary>
public sealed class PermissionDeniedException : Exception
{
    /// <summary>Creates the exception from the refusal the authorisation service gave.</summary>
    /// <param name="error">The refusal.</param>
    public PermissionDeniedException(Error error)
        : base(error?.Message)
    {
        ArgumentNullException.ThrowIfNull(error);

        Code = error.Code;
    }

    /// <summary>The error code of the refusal.</summary>
    public string Code { get; }
}
