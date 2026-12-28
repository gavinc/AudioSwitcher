using System;
using System.Collections.Generic;

namespace FortyOne.AudioSwitcher
{
    // Tracks successful applications only. Failed commands remain eligible for retry.
    internal sealed class RoutingTransitionTracker
    {
        private readonly Dictionary<string, string> applied = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal bool NeedsApply(string key, string signature, bool enforce)
        {
            string previous;
            return enforce || !applied.TryGetValue(key, out previous) || previous != signature;
        }
        internal void Applied(string key, string signature) { applied[key] = signature; }
        internal void Forget(string key) { applied.Remove(key); }
        internal void Retain(IEnumerable<string> keys)
        {
            var keep = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
            foreach (var key in new List<string>(applied.Keys)) if (!keep.Contains(key)) applied.Remove(key);
        }
        internal void Clear() { applied.Clear(); }
    }
}
