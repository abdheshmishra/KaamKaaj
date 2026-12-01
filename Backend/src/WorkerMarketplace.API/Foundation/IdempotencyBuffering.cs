namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Keeps the request body re-readable when an Idempotency-Key is sent, so it can be hashed after model binding.
/// </summary>
internal sealed class IdempotencyBuffering(RequestDelegate next)
{
    private const int BufferThreshold = 64 * 1024;
    private const long BufferLimit = 12 * 1024 * 1024;

    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Headers.ContainsKey(RequireIdempotencyKeyAttribute.HeaderName))
        {
            context.Request.EnableBuffering(bufferThreshold: BufferThreshold, bufferLimit: BufferLimit);
        }

        return next(context);
    }
}
