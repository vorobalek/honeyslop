namespace Honeyslop.Trap.Responses;

internal static class Trickle
{
    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(1);

    public static async Task WriteAsync(
        HttpResponse response,
        long length,
        Action writeHead,
        Func<long, long, Task> writePart,
        TimeSpan remaining,
        TimeProvider timeProvider,
        CancellationToken cancellationToken
    )
    {
        var pauses = (long)Math.Min(length, Math.Ceiling(remaining / LongestPause));
        if (pauses <= 0)
        {
            if (remaining > TimeSpan.Zero)
                await Task.Delay(remaining, timeProvider, cancellationToken);
            writeHead();
            if (length > 0)
                await writePart(0, length);
            return;
        }

        var pause = remaining / pauses;
        if (pause > LongestPause)
        {
            await Task.Delay(remaining - LongestPause * pauses, timeProvider, cancellationToken);
            pause = LongestPause;
        }

        writeHead();
        await response.StartAsync(cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
        var started = timeProvider.GetTimestamp();
        for (var part = 0L; part < pauses; part++)
        {
            var wait = pause * (part + 1) - timeProvider.GetElapsedTime(started);
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, timeProvider, cancellationToken);
            var from = length * part / pauses;
            var to = length * (part + 1) / pauses;
            await writePart(from, to - from);
            await response.Body.FlushAsync(cancellationToken);
        }
    }
}
