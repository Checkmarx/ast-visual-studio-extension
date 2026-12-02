using ast_visual_studio_extension.CxExtension.CxAssist.Core.Models;
using ast_visual_studio_extension.CxExtension.CxAssist.Realtime.Ignore;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_extension_tests
{
    /// <summary>
    /// With a Severity Threshold the CLI no longer returns findings below it, so their ignore entries are missing
    /// from the scan results. The stale-entry cleanup must leave those entries in the ignore file.
    /// </summary>
    [Collection("Static State Collection")]
    public class IgnoreSeverityThresholdTests : IDisposable
    {
        private const string OSS_KEY = "npm:lodash:4.17.15";
        private const string ASCA_LINE = "var password = \"abc\";";

        private readonly string _root;

        public IgnoreSeverityThresholdTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "cx-ignore-threshold-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            IgnoreFileManager.Shutdown();
            IgnoreFileManager.Initialize(_root);
        }

        public void Dispose()
        {
            IgnoreFileManager.Shutdown();
            try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); } catch { }
        }

        private void AddOssEntry(string severity)
        {
            IgnoreFileManager.UpsertEntry(OSS_KEY, new IgnoreEntry
            {
                Type = ScannerType.OSS,
                PackageManager = "npm",
                PackageName = "lodash",
                PackageVersion = "4.17.15",
                Severity = severity,
                Files = new List<IgnoreEntry.FileReference>
                {
                    new IgnoreEntry.FileReference { Path = "package.json", Active = true, Line = 3 }
                }
            });
        }

        private void AddAscaEntry(string severity)
        {
            IgnoreFileManager.UpsertEntry("rule:4004:src/a.cs", new IgnoreEntry
            {
                Type = ScannerType.ASCA,
                Title = "rule",
                RuleId = 4004,
                Severity = severity,
                Files = new List<IgnoreEntry.FileReference>
                {
                    new IgnoreEntry.FileReference { Path = "src/a.cs", Active = true, Line = 7, ProblematicLine = ASCA_LINE }
                }
            });
        }

        private Dictionary<string, IgnoreEntry> ReadIgnoreFile()
        {
            string json = File.ReadAllText(Path.Combine(_root, ".vs", ".checkmarxIgnored"));
            return JsonConvert.DeserializeObject<Dictionary<string, IgnoreEntry>>(json);
        }

        private void ScanOssFileWithNoResults(string threshold)
        {
            IgnoreManager.UpdateLineNumbersForIgnoredEntries(
                Path.Combine(_root, "package.json"), ScannerType.OSS, new List<Vulnerability>(), threshold);
        }

        // ── OSS / Secrets / IaC / Containers ───────────────────────────────────

        [Fact]
        public void EntryBelowThreshold_MissingFromScan_StaysInIgnoreFile()
        {
            AddOssEntry("Medium");

            ScanOssFileWithNoResults("High");

            Assert.True(ReadIgnoreFile().ContainsKey(OSS_KEY));
            Assert.True(IgnoreFileManager.GetAllEntries().ContainsKey(OSS_KEY));
        }

        [Fact]
        public void EntryBelowThreshold_StaysActiveAndUnchanged()
        {
            AddOssEntry("Low");

            ScanOssFileWithNoResults("Critical");

            var entry = ReadIgnoreFile()[OSS_KEY];
            var fileRef = Assert.Single(entry.Files);
            Assert.True(fileRef.Active);
            Assert.Equal(3, fileRef.Line);
        }

        [Fact]
        public void EntryAtOrAboveThreshold_MissingFromScan_IsStillRemoved()
        {
            // Not filtered out by the threshold, so a missing finding really is stale.
            AddOssEntry("High");

            ScanOssFileWithNoResults("High");

            Assert.False(ReadIgnoreFile().ContainsKey(OSS_KEY));
        }

        [Fact]
        public void NoThreshold_MissingFromScan_IsRemoved_AsBefore()
        {
            AddOssEntry("Medium");

            ScanOssFileWithNoResults(null);

            Assert.False(ReadIgnoreFile().ContainsKey(OSS_KEY));
        }

        [Fact]
        public void EntryWithoutSeverity_IsStillCleanedUp()
        {
            AddOssEntry(null);

            ScanOssFileWithNoResults("High");

            Assert.False(ReadIgnoreFile().ContainsKey(OSS_KEY));
        }

        [Fact]
        public void MaliciousEntry_MissingFromScan_IsStillRemoved()
        {
            // Malicious findings are never filtered by the threshold, so a missing one is stale.
            AddOssEntry("Malicious");

            ScanOssFileWithNoResults("Critical");

            Assert.False(ReadIgnoreFile().ContainsKey(OSS_KEY));
        }

        [Fact]
        public void LoweringTheThreshold_BringsTheEntryBackWithoutIgnoringAgain()
        {
            AddOssEntry("Medium");
            ScanOssFileWithNoResults("High");

            // Threshold lowered: the entry is still in the store and still active.
            var active = IgnoreManager.GetActiveEntries();
            Assert.Contains(active, e => e.PackageName == "lodash" && e.Severity == "Medium");
        }

        // ── ASCA ───────────────────────────────────────────────────────────────

        [Fact]
        public void AscaEntryBelowThreshold_MissingFromScan_StaysInIgnoreFile()
        {
            AddAscaEntry("Low");

            IgnoreManager.RemoveIgnoreEntriesForFileIfEmpty(
                Path.Combine(_root, "src", "a.cs"), new List<Vulnerability>(), "High");

            var entry = ReadIgnoreFile().Single().Value;
            Assert.True(entry.Files.Single().Active);
        }

        [Fact]
        public void AscaEntryAtOrAboveThreshold_MissingFromScan_IsRemoved()
        {
            AddAscaEntry("High");

            IgnoreManager.RemoveIgnoreEntriesForFileIfEmpty(
                Path.Combine(_root, "src", "a.cs"), new List<Vulnerability>(), "High");

            Assert.Empty(ReadIgnoreFile());
        }

        [Fact]
        public void AscaNoThreshold_MissingFromScan_IsRemoved_AsBefore()
        {
            AddAscaEntry("Low");

            IgnoreManager.RemoveIgnoreEntriesForFileIfEmpty(
                Path.Combine(_root, "src", "a.cs"), new List<Vulnerability>());

            Assert.Empty(ReadIgnoreFile());
        }
    }
}
