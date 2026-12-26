// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace RunHistoryEditor.Core;

/// <summary>Raw contents of the RunMRU key.</summary>
/// <param name="Order">The MRUList value: slot letters, most recent first.</param>
/// <param name="Values">The single-letter values, keyed by slot.</param>
public sealed record RunMruData(string Order, IReadOnlyDictionary<char, string> Values)
{
    public static RunMruData Empty { get; } = new(string.Empty, new Dictionary<char, string>());

    public bool ContentEquals(RunMruData other)
    {
        return Order == other.Order
            && Values.Count == other.Values.Count
            && Values.All(pair => other.Values.TryGetValue(pair.Key, out var value) && value == pair.Value);
    }
}
