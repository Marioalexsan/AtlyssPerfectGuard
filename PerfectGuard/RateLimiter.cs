using Mirror;

namespace Marioalexsan.PerfectGuard;

internal class RateLimiter
{
    public static List<RateLimiter> AllLimiters { get; } = [];

    public struct TrackedData
    {
        public ulong TotalCalls;
        public ulong RateLimitedCalls;
        public DateTime LastEventTime;
        public double Tokens;
    }

    public RateLimiter(double refillRate) : this(refillRate, refillRate) { }

    public RateLimiter(double refillRate, double capacity)
    {
        RefillRate = Math.Max(refillRate, 0);
        Capacity = Math.Max(capacity, 0);

        AllLimiters.Add(this);
    }

    public double RefillRate { get; }
    public double Capacity { get; }

    public readonly Dictionary<uint, TrackedData> IdentityData = [];

    /// <summary>
    /// Tracks event and returns true if the rate limit hasn't been reached yet.
    /// </summary>
    /// <param name="netId">The object to track events for</param>
    /// <returns>True if request should be allowed, false otherwise (i.e. request is rate limited).</returns>
    public bool CheckRateLimit(uint netId)
    {
        const double TokenCost = 1.0;

        var currentTime = DateTime.Now;

        // TODO: Might be a good idea to enforce rejecting *all* requests for netIds we don't recognize
        // TODO: However, this might be disruptive; need to check if we properly track all netIds
        if (!IdentityData.TryGetValue(netId, out var identityData))
        {
            IdentityData[netId] = identityData = new TrackedData()
            {
                LastEventTime = currentTime,
                Tokens = Capacity
            };
        }

        if (identityData.TotalCalls != ulong.MaxValue)
            identityData.TotalCalls++;

        // Refill tokens based on time elapsed
        var secondsSinceLastEvent = Math.Max((currentTime - identityData.LastEventTime).TotalSeconds, 0);
        identityData.LastEventTime = currentTime;
        identityData.Tokens = Math.Clamp(identityData.Tokens + RefillRate * secondsSinceLastEvent, 0, Capacity);

        bool canMakeRequest = identityData.Tokens >= TokenCost;

        if (canMakeRequest)
        {
            identityData.Tokens -= TokenCost;
        }
        else
        {
            if (identityData.RateLimitedCalls != ulong.MaxValue)
                identityData.RateLimitedCalls++;
        }

        IdentityData[netId] = identityData;
        return canMakeRequest;
    }
}
