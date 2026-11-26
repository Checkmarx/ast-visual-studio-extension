using ast_visual_studio_extension.CxWrapper.Models;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_wrapper_unit_test
{
    public class SeverityThresholdOptionsTests
    {
        [Theory]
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
        [InlineData("all")]
        [InlineData("unknown")]
        [InlineData("high --apikey x")]
        public void ToCliValue_NoThresholdOrInvalid_ReturnsNull(string input)
        {
            Assert.Null(SeverityThresholdOptions.ToCliValue(input));
        }

        [Theory]
        [InlineData("critical", "Critical")]
        [InlineData("LOW", "Low")]
        [InlineData(null, "All")]
        [InlineData("garbage", "All")]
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
        [InlineData("Info", "All")]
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
        public void Options_StartWithAllAndContainEveryLevel()
        {
            Assert.Equal(new[] { "All", "Critical", "High", "Medium", "Low" }, SeverityThresholdOptions.Options);
        }

        [Fact]
        public void CxConfig_SeverityThreshold_DefaultsToNull()
        {
            Assert.Null(new CxConfig().SeverityThreshold);
        }
    }
}
