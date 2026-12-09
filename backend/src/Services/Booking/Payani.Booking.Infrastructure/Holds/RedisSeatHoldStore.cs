using System.Text.Json;
using Payani.Booking.Application.Abstractions;
using Payani.BuildingBlocks.Infrastructure.Caching;
using StackExchange.Redis;

namespace Payani.Booking.Infrastructure.Holds;

/// <summary>
/// Seat holds in Redis. Each held seat is one key holding the hold id, with the hold time as its TTL, so a hold
/// disappears by itself. A Lua script takes all seats or none in one atomic step, which is what stops two
/// customers holding the same seat. A second key keeps the hold's details for the booking step.
/// </summary>
public sealed class RedisSeatHoldStore(IConnectionMultiplexer redis, TimeProvider time) : ISeatHoldStore
{
    // KEYS[1..n-1] = seat keys, KEYS[n] = hold details key. ARGV = hold id, ttl ms, details json.
    // Returns the 1-based positions of seats another hold already has (empty when everything was taken).
    private const string HoldScript = """
        local n = #KEYS - 1
        local taken = {}
        for i = 1, n do
          local owner = redis.call('GET', KEYS[i])
          if owner and owner ~= ARGV[1] then
            table.insert(taken, i)
          end
        end
        if #taken > 0 then
          return taken
        end
        for i = 1, n do
          redis.call('SET', KEYS[i], ARGV[1], 'PX', ARGV[2])
        end
        redis.call('SET', KEYS[#KEYS], ARGV[3], 'PX', ARGV[2])
        return taken
        """;

    // KEYS[1..n-1] = seat keys, KEYS[n] = hold details key. ARGV[1] = hold id. Deletes only seats still ours.
    private const string ReleaseScript = """
        local n = #KEYS - 1
        for i = 1, n do
          if redis.call('GET', KEYS[i]) == ARGV[1] then
            redis.call('DEL', KEYS[i])
          end
        end
        redis.call('DEL', KEYS[#KEYS])
        return n
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<string>> TryHoldAsync(SeatHold hold, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hold);
        var ttl = hold.ExpiresAtUtc - time.GetUtcNow().UtcDateTime;
        if (ttl <= TimeSpan.Zero || hold.SeatNumbers.Count == 0)
        {
            return hold.SeatNumbers;
        }

        var keys = hold.SeatNumbers.Select(seat => (RedisKey)RedisKeys.SeatHold(hold.TripId, seat)).Append(RedisKeys.HoldSet(hold.HoldId)).ToArray();
        var result = await redis.GetDatabase().ScriptEvaluateAsync(
            HoldScript,
            keys,
            [hold.HoldId.ToString("N"), (long)Math.Ceiling(ttl.TotalMilliseconds), JsonSerializer.Serialize(hold, Json)]);
        var positions = (long[]?)result ?? [];
        return positions.Select(position => hold.SeatNumbers[(int)position - 1]).ToList();
    }

    public async Task<SeatHold?> GetAsync(Guid holdId, CancellationToken cancellationToken)
    {
        var value = await redis.GetDatabase().StringGetAsync(RedisKeys.HoldSet(holdId));
        return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<SeatHold>(value.ToString(), Json);
    }

    public async Task<IReadOnlySet<string>> HeldSeatsAsync(Guid tripId, IReadOnlyCollection<string> seatNumbers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(seatNumbers);
        if (seatNumbers.Count == 0)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var seats = seatNumbers.ToList();
        var values = await redis.GetDatabase().StringGetAsync(seats.Select(seat => (RedisKey)RedisKeys.SeatHold(tripId, seat)).ToArray());
        var held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < seats.Count; i++)
        {
            if (!values[i].IsNullOrEmpty)
            {
                held.Add(seats[i]);
            }
        }

        return held;
    }

    public async Task ReleaseAsync(Guid holdId, CancellationToken cancellationToken)
    {
        if (holdId == Guid.Empty)
        {
            return;
        }

        var hold = await GetAsync(holdId, cancellationToken);
        if (hold is null)
        {
            return;
        }

        var keys = hold.SeatNumbers.Select(seat => (RedisKey)RedisKeys.SeatHold(hold.TripId, seat)).Append(RedisKeys.HoldSet(holdId)).ToArray();
        await redis.GetDatabase().ScriptEvaluateAsync(ReleaseScript, keys, [holdId.ToString("N")]);
    }
}
