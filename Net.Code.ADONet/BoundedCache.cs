namespace Net.Code.ADONet;

internal static class BoundedCache
{
    /// <summary>
    /// The most entries a cache keyed by <see cref="MappingConvention"/> keeps. Conventions are compared by
    /// their delegates, so a convention built from capturing lambdas (e.g. a new DbConfig per Db) is a new key
    /// every time; without a limit, such caches would grow for as long as the application runs.
    /// </summary>
    internal const int MaxEntries = 32;

    /// <summary>Like GetOrAdd, but clears the cache first when it is full.</summary>
    internal static TValue GetOrAddBounded<TKey, TValue>(this ConcurrentDictionary<TKey, TValue> cache, TKey key, Func<TKey, TValue> factory)
        where TKey : notnull
    {
        if (cache.TryGetValue(key, out var value))
            return value;
        if (cache.Count >= MaxEntries)
            cache.Clear();
        return cache.GetOrAdd(key, factory);
    }
}
