using Microsoft.Extensions.Configuration;

namespace EDI837.Common.Extensions;

public static class ConfigurationExtensions
{
    /// <summary>
    /// Attempt to retrieve a configured value from one or more keys
    /// </summary>
    /// <param name="parseFunc">
    /// Determine how the found value should be returned
    /// </param>
    /// <param name="keyNames">
    /// A collection of potential related configuration key names
    /// to try to read from
    /// <para>
    /// NOTE: The order specified is important as the first not null
    /// value is the one used
    /// </para>
    /// </param>
    /// <param name="fallbackFunc">
    /// Which value to use as a "default" if none of the specified keys
    /// found a value
    /// </param>
    public static T? ParseValue<T>(
        this IConfiguration configuration,
        Func<string, T> parseFunc,
        IEnumerable<string> keyNames,
        Func<T>? fallbackFunc = default
    )
    {
        foreach (var keyName in keyNames ?? [])
        {
            var value = configuration[keyName];
            if (!string.IsNullOrWhiteSpace(value))
            {
                var parsedValued = parseFunc(value);
                if (parsedValued != null)
                {
                    return parsedValued;
                }
            }
        }

        return fallbackFunc is not null
            ? fallbackFunc()
            : default;
    }
}
