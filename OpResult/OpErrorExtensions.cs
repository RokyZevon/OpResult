namespace OpResult;

/// <summary>
/// Provides extension methods for composing OpError values.
/// </summary>
public static class OpErrorExtensions
{
    /// <summary>
    /// Checks whether the source or any of its inner errors is the target instance.
    /// </summary>
    /// <param name="source">The error at the start of the chain.</param>
    /// <param name="target">The error instance to find by reference.</param>
    /// <returns><see langword="true"/> if the instance is found or both arguments are
    /// <see langword="null"/>. Otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// Reuse the same sentinel instance. Avoid blank messages because unwrapped errors
    /// with blank messages share an instance.
    /// </remarks>
    public static bool Is(this OpError? source, OpError? target)
    {
        if (source is null || target is null)
        {
            return ReferenceEquals(source, target);
        }

        for (var current = source; current is not null; current = current.InnerError)
        {
            if (ReferenceEquals(current, target))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Wraps this error as the direct inner error of a new outer error.
    /// </summary>
    /// <param name="innerError">The direct inner error that caused the new error.</param>
    /// <param name="message">The outer error message.</param>
    /// <returns>A new outer error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="innerError"/> is <see langword="null"/>.</exception>
    public static OpError ToErr(this OpError innerError, string? message)
    {
        ArgumentNullException.ThrowIfNull(innerError);

        return OpResults.Err(message, innerError);
    }
}