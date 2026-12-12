using System;
using System.Threading;
using Volo.Abp.Timing;

namespace WellheadDynamics.WellStrap;

/// <summary>The tests' clock: the real time in UTC, unless a test has stopped it at a moment.</summary>
public class TestClock : IClock
{
    private static readonly AsyncLocal<DateTime?> Fixed = new();

    /// <summary>Stops the clock at a moment for the calling test until the result is disposed.</summary>
    public static IDisposable At(DateTime utc)
    {
        var before = Fixed.Value;
        Fixed.Value = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return new Restore(before);
    }

    public DateTime Now => Fixed.Value ?? DateTime.UtcNow;

    public DateTimeKind Kind => DateTimeKind.Utc;

    public bool SupportsMultipleTimezone => true;

    public DateTime Normalize(DateTime dateTime) => dateTime.Kind switch
    {
        DateTimeKind.Utc => dateTime,
        DateTimeKind.Local => dateTime.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
    };

    public DateTime ConvertToUserTime(DateTime utcDateTime) => utcDateTime;

    public DateTimeOffset ConvertToUserTime(DateTimeOffset dateTimeOffset) => dateTimeOffset;

    public DateTime ConvertToUtc(DateTime dateTime) => Normalize(dateTime);

    private sealed class Restore : IDisposable
    {
        private readonly DateTime? _before;

        public Restore(DateTime? before) => _before = before;

        public void Dispose() => Fixed.Value = _before;
    }
}
