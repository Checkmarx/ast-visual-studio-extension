using Microsoft.Win32;
using System;
using System.Globalization;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Core
{
    /// <summary>Simple string storage used to remember telemetry state between Visual Studio sessions.</summary>
    internal interface ITelemetryStore
    {
        string Get(string name);
        void Set(string name, string value);
    }

    /// <summary>Stores telemetry state under HKCU\Software\Checkmarx\AST\Telemetry.</summary>
    internal sealed class RegistryTelemetryStore : ITelemetryStore
    {
        private const string KEY_PATH = @"Software\Checkmarx\AST\Telemetry";

        public string Get(string name)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(KEY_PATH))
                {
                    return key?.GetValue(name) as string;
                }
            }
            catch
            {
                return null;
            }
        }

        public void Set(string name, string value)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(KEY_PATH))
                {
                    key?.SetValue(name, value ?? string.Empty);
                }
            }
            catch
            {
                // Telemetry state is best effort; the worst case is that an event is sent again.
            }
        }
    }

    /// <summary>
    /// Remembers this installation's id and whether its Installation event has been delivered.
    /// Visual Studio gives extensions no "installed" callback, so the id is created on first use.
    /// </summary>
    internal sealed class InstallationTracker
    {
        internal const string ID_PREFIX = "visual-studio-";
        private const string ID_NAME = "InstallationId";
        private const string TIMESTAMP_NAME = "InstallationTimestamp";
        private const string SENT_NAME = "InstallationEventSent";
        private const string SENT_VALUE = "1";

        private readonly ITelemetryStore _store;
        private readonly object _lock = new object();

        internal static InstallationTracker Default { get; } = new InstallationTracker(new RegistryTelemetryStore());

        internal InstallationTracker(ITelemetryStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>True once the Installation event was accepted by the CLI.</summary>
        internal bool IsInstallationEventSent => _store.Get(SENT_NAME) == SENT_VALUE;

        /// <summary>The installation id (<c>visual-studio-&lt;uuid&gt;</c>), created on first call.</summary>
        internal string GetInstallationId()
        {
            EnsureIdentity();
            return _store.Get(ID_NAME);
        }

        /// <summary>When the installation id was created, as UTC ISO 8601.</summary>
        internal string GetInstallationTimestamp()
        {
            EnsureIdentity();
            return _store.Get(TIMESTAMP_NAME);
        }

        internal void MarkInstallationEventSent() => _store.Set(SENT_NAME, SENT_VALUE);

        private void EnsureIdentity()
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(_store.Get(ID_NAME)))
                    _store.Set(ID_NAME, ID_PREFIX + Guid.NewGuid().ToString("D"));

                if (string.IsNullOrWhiteSpace(_store.Get(TIMESTAMP_NAME)))
                    _store.Set(TIMESTAMP_NAME, UtcNowIso());
            }
        }

        internal static string UtcNowIso() =>
            DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
    }
}
