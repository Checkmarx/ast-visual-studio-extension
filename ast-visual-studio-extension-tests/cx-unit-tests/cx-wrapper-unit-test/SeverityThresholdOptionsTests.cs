using ast_visual_studio_extension.CxWrapper.Models;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_wrapper_unit_test
{
    public class SeverityThresholdOptionsTests
    {
        [Theory]
        [InlineData("Info", "info")]
        [InlineData("Critical", "critical")]
        [InlineData("High", "high")]
        [InlineData("Medium", "medium")]
        [InlineData("Low", "low")]
        [InlineData("  hIgH ", "high")]
        public void ToCliValue_KnownLevel_ReturnsLowercaseCliValue(string input, string expected)
        {
            Assert.Equal(expected, SeverityThresholdOptions.ToCliValue(input));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("All")]
        [InlineData("unknown")]
        [InlineData("high --apikey x")]
        public void ToCliValue_NoThresholdOrInvalid_ReturnsNull(string input)
        {
            Assert.Null(SeverityThresholdOptions.ToCliValue(input));
        }

        [Theory]
        [InlineData("critical", "Critical")]
        [InlineData("LOW", "Low")]
        [InlineData("info", "Info")]
        [InlineData(null, "High")]
        [InlineData("", "High")]
        [InlineData("All", "High")]
        [InlineData("garbage", "High")]
        public void Normalize_ReturnsValidDropdownEntry(string input, string expected)
        {
            Assert.Equal(expected, SeverityThresholdOptions.Normalize(input));
        }

        [Theory]
        [InlineData("Critical", "High", true)]
        [InlineData("High", "High", true)]
        [InlineData("Medium", "High", false)]
        [InlineData("Low", "High", false)]
        [InlineData("Info", "Low", false)]
        [InlineData("Info", "Info", true)]
        [InlineData("Low", "Info", true)]
        [InlineData("Low", "Low", true)]
        [InlineData("Medium", "Critical", false)]
        [InlineData("critical", "HIGH", true)]
        public void MeetsThreshold_ComparesSeverityToThreshold(string severity, string threshold, bool expected)
        {
            Assert.Equal(expected, SeverityThresholdOptions.MeetsThreshold(severity, threshold));
        }

        [Theory]
        [InlineData("Low", null)]
        [InlineData("Low", "")]
        [InlineData("Info", "garbage")]
        [InlineData("Low", "garbage")]
        public void MeetsThreshold_NoThreshold_ShowsEverything(string severity, string threshold)
        {
            Assert.True(SeverityThresholdOptions.MeetsThreshold(severity, threshold));
        }

        [Theory]
        [InlineData("Malicious")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("SomethingNew")]
        public void MeetsThreshold_MaliciousOrUnclassified_IsNeverHidden(string severity)
        {
            Assert.True(SeverityThresholdOptions.MeetsThreshold(severity, "Critical"));
        }

        [Fact]
        public void Options_AreLowestToHighest_WithoutAll()
        {
            Assert.Equal(new[] { "Info", "Low", "Medium", "High", "Critical" }, SeverityThresholdOptions.Options);
        }

        [Theory]
        [InlineData("Info", "You will see all vulnerabilities: Info, Low, Medium, High and Critical.")]
        [InlineData("Low", "You will see Low, Medium, High and Critical vulnerabilities.")]
        [InlineData("Medium", "You will see Medium, High and Critical vulnerabilities.")]
        [InlineData("High", "You will see High and Critical vulnerabilities.")]
        [InlineData("Critical", "You will see only Critical vulnerabilities.")]
        [InlineData("high", "You will see High and Critical vulnerabilities.")]
        [InlineData(null, "You will see High and Critical vulnerabilities.")]
        public void Describe_ListsWhatTheUserWillSee(string level, string expected)
        {
            Assert.Equal(expected, SeverityThresholdOptions.Describe(level));
        }

        [Fact]
        public void Options_ReturnsACopy_SoCallersCannotChangeTheSharedList()
        {
            string[] options = SeverityThresholdOptions.Options;
            options[0] = "changed";

            Assert.Equal("Info", SeverityThresholdOptions.Options[0]);
            Assert.Equal("High", SeverityThresholdOptions.Normalize("High"));
        }

        [Fact]
        public void Default_IsHigh()
        {
            Assert.Equal("High", SeverityThresholdOptions.DEFAULT_LEVEL);
            Assert.Contains(SeverityThresholdOptions.DEFAULT_LEVEL, SeverityThresholdOptions.Options);
        }

        [Fact]
        public void CxConfig_SeverityThreshold_DefaultsToNull()
        {
            Assert.Null(new CxConfig().SeverityThreshold);
        }
    }
}
