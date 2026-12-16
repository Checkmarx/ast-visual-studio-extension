using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Core
{
    /// <summary>
    /// Failed sign-ins waiting to be reported. A failed sign-in has no valid credential, so the CLI cannot send it;
    /// it is kept (newest 10, at most 30 days) and sent after the next successful sign-in.
    /// </summary>
    internal sealed class PendingLoginFailures
    {
        internal const int MAX_ENTRIES = 10;
        internal const int MAX_AGE_DAYS = 30;
        private const string STORE_NAME = "PendingLoginFailures";
        private const char ENTRY_SEPARATOR = '\n';
        private const char FIELD_SEPARATOR = '\t';

        private readonly ITelemetryStore _store;
        private readonly object _lock = new object();

        internal static PendingLoginFailures Default { get; } = new PendingLoginFailures(new RegistryTelemetryStore());

        internal PendingLoginFailures(ITelemetryStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>Keeps one failed sign-in (attempt time as UTC ISO 8601, and the already sanitized status text).</summary>
        internal void Add(string attemptTime, string statusResult)
        {
            lock (_lock)
            {
                var entries = Read();
                entries.Add(new KeyValuePair<string, string>(attemptTime, Clean(statusResult)));
                while (entries.Count > MAX_ENTRIES) entries.RemoveAt(0);
                Write(entries);
            }
        }

        /// <summary>Entries not older than 30 days, oldest first (time → status text).</summary>
        internal IReadOnlyList<KeyValuePair<string, string>> GetAll(DateTime utcNow)
        {
            lock (_lock)
            {
                var entries = Read().Where(entry => IsRecent(entry.Key, utcNow)).ToList();
                Write(entries);
                return entries;
            }
        }

        internal void RemoveOldest()
        {
            lock (_lock)
            {
                var entries = Read();
                if (entries.Count == 0) return;
                entries.RemoveAt(0);
                Write(entries);
            }
        }

        private static bool IsRecent(string attemptTime, DateTime utcNow)
        {
            return DateTime.TryParse(attemptTime, CultureInfo.InvariantCulture,
                       DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
                   && utcNow - parsed <= TimeSpan.FromDays(MAX_AGE_DAYS);
        }

        private static string Clean(string text) =>
            (text ?? string.Empty).Replace(FIELD_SEPARATOR, ' ').Replace(ENTRY_SEPARATOR, ' ').Replace('\r', ' ');

        private List<KeyValuePair<string, string>> Read()
        {
            var entries = new List<KeyValuePair<string, string>>();
            string raw = _store.Get(STORE_NAME);
            if (string.IsNullOrEmpty(raw)) return entries;

            foreach (string line in raw.Split(ENTRY_SEPARATOR))
            {
                string[] parts = line.Split(new[] { FIELD_SEPARATOR }, 2);
                if (parts.Length == 2 && parts[0].Length > 0)
                    entries.Add(new KeyValuePair<string, string>(parts[0], parts[1]));
            }
            return entries;
        }

        private void Write(List<KeyValuePair<string, string>> entries) =>
            _store.Set(STORE_NAME, string.Join(ENTRY_SEPARATOR.ToString(),
                entries.Select(entry => entry.Key + FIELD_SEPARATOR + entry.Value)));
    }
}
